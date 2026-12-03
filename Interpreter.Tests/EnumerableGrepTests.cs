using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableGrepTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var optimizeExits in new[] { false, true })
        foreach (var (name, source, expected) in Fixtures)
            yield return [name, source, expected, json, optimize, optimizeExits];
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        Run(runtime, json, source);
        AssertNativeOutput(name, expected, output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesNativeArgcTupleIdentityAndStorage(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class Entries
              include Enumerable
              def each
                puts((yield).nil?)
                puts((yield nil).nil?)
                puts((yield **{}).nil?)
                puts((yield $empty).nil?)
                puts((yield 1, 2, 3, 4).nil?)
              end
            end
            class Pattern
              def ===(entry)
                $packed = entry if entry.class == Array
                true
              end
            end
            $empty = {}
            $receiver = Entries.new
            $pattern = Pattern.new
            $nil = nil
            """);

        var globals = Globals(runtime);
        var recorder = new RawYieldRecorder(globals["$nil"]!);
        var value = globals["$nil"]!.GetType();
        var rubyBlock = typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyBlock")!;
        var block = typeof(RawYieldRecorder).GetMethod(nameof(RawYieldRecorder.Capture))!
            .MakeGenericMethod(value).CreateDelegate(rubyBlock, recorder);
        var array = value.MakeArrayType();
        var pattern = Expression.Constant(globals["$pattern"], value);
        var arguments = Expression.New(typeof(ReadOnlySpan<>).MakeGenericType(value).GetConstructor([array])!,
            Expression.NewArrayInit(value, pattern));
        var receiver = Expression.Constant(globals["$receiver"], value);
        var call = Expression.Call(Expression.Constant(runtime),
            typeof(RubyInterpreter).GetMethod("InvokeEnumerableProtocol", Members)!, receiver,
            Expression.Constant("grep"), arguments, Expression.Constant(block, rubyBlock));
        var result = Expression.Lambda<Func<object>>(Expression.Convert(call, typeof(object))).Compile()();

        Assert.Equal("true\ntrue\ntrue\ntrue\ntrue\n", output.ToString());
        Assert.Equal(new[] { 0, 1, 0, 1, 1 }, recorder.Values.Select(args => args.Length));
        Assert.Equal(globals["$nil"], recorder.Values[1][0]);
        Assert.Same(Reference(globals["$empty"]!), Reference(recorder.Values[3][0]));
        var tuple = Reference(recorder.Values[4][0]);
        Assert.Same(Reference(globals["$packed"]!), tuple);
        Assert.Equal(8, NativeSize(tuple, "nativeCapacity"));
        Assert.Equal(8, NativeSize(tuple, "nativeEmbedCapacity"));
        var resultArray = Reference(result);
        var buffer = (Array)resultArray.GetType().GetField("buffer", Members)!.GetValue(resultArray)!;
        Assert.Same(tuple, Reference(buffer.GetValue(4)!));
        Assert.Equal(20, NativeSize(resultArray, "nativeCapacity"));
        Assert.Equal(3, NativeSize(resultArray, "nativeEmbedCapacity"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenRetainedResultChecksAfterPatternAndBlock(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class Retaining
              include Enumerable
              def each
                $late = ->(entry) { yield entry }
              end
            end
            class Matcher
              def ===(entry)
                puts 'pattern', entry
                entry != 3
              end
            end
            $receiver = Retaining.new
            $r = $receiver.grep(Matcher.new) { |entry| puts 'block', entry; entry }
            """);
        var globals = Globals(runtime);
        var result = Reference(globals["$r"]!);
        Assert.Equal(3, NativeSize(result, "nativeCapacity"));
        Freeze(result);
        Run(runtime, json, """
            puts $late.call(3).nil?
            begin
              $late.call(2)
            rescue FrozenError => error
              puts error.class
            end
            puts $r.length
            $r = $receiver.grep_v(Matcher.new)
            """);
        Freeze(Reference(globals["$r"]!));
        Run(runtime, json, """
            puts $late.call(2).nil?
            begin
              $late.call(3)
            rescue FrozenError => error
              puts error.class
            end
            puts $r.length
            """);
        AssertNativeOutput("frozen", "53d5ce36b68362f727678cc4f16b9ec42e3e97e789a2cc50b299c89b9275138c", output.ToString());
    }

    private static void Run(RubyInterpreter runtime, bool json, string source)
    {
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
    }

    private static void AssertNativeOutput(string name, string expected, string actual) =>
        Assert.True(expected == Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(actual))),
            $"Unexpected output for {name}:\n{actual}");

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", Members)!.GetValue(runtime)!;

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private static object? NativeSize(object array, string name) =>
        array.GetType().GetField(name, Members)!.GetValue(array);

    private static void Freeze(object array) =>
        array.GetType().GetProperty("IsFrozen", Members)!.SetValue(array, true);

    private sealed class RawYieldRecorder(object nil)
    {
        public List<object[]> Values { get; } = [];

        public TValue Capture<TValue>(ReadOnlySpan<TValue> arguments) where TValue : struct
        {
            Values.Add(arguments.ToArray().Cast<object>().ToArray());
            return arguments.IsEmpty ? (TValue)nil : arguments[0];
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("entries", """
            class Entries
              include Enumerable
              def each(*args)
                puts 'each', args.length
                puts((yield).nil?)
                puts((yield **{}).nil?)
                puts((yield $single).nil?)
                puts((yield 3, 5, 7, 9).nil?)
                puts((yield **$keywords).nil?)
                puts((yield $empty).nil?)
                :each_result
              end
              private :each
            end

            class Matcher
              def ===(entry)
                if entry.nil?
                  puts 'nil pattern'
                  0
                elsif entry.equal?($single)
                  puts 'single pattern'
                  false
                elsif entry.class == Hash
                  puts 'hash pattern', entry.equal?($empty), entry[:item].equal?($single)
                  nil
                else
                  puts 'tuple pattern'
                  entry << 11
                  $seen = entry
                  :matched
                end
              end
              private :===
            end

            $single = [2, 4]
            $empty = {}
            $keywords = {item: $single}
            e = Entries.new
            pattern = Matcher.new
            r = e.grep(pattern)
            puts r.class, r.length, r[0].nil?, r[1].nil?, r[2].equal?($seen), r[2].length
            r = e.grep(pattern) do |entry|
              puts 'match block', entry.nil?, entry.equal?($seen)
              entry.nil? ? false : entry
            end
            puts r.length, r[0] == false, r[1] == false, r[2].equal?($seen), r[2].length
            r = e.grep_v(pattern)
            puts r.length, r[0].equal?($single), r[1][:item].equal?($single), r[2].equal?($empty)
            r = e.grep_v(pattern) do |entry, second|
              puts 'inverse block', entry.class, second.nil?
              nil
            end
            puts r.length, r[0].nil?, r[1].nil?, r[2].nil?
            """,
            "136d26212d4f7cd17edc2b296574d5085cac5b4dafaa4124558881cad2d1aa12"),
        ("dispatch", """
            class MissingEach
              include Enumerable
              def method_missing(name, *args)
                puts name, args.length
                puts((yield 1).nil?)
                puts((yield 2).nil?)
                puts((yield 3).nil?)
              end
              private :method_missing
            end

            class Pattern
              def ===(entry)
                puts 'old pattern', entry
                class << self
                  def ===(entry)
                    puts 'new pattern', entry
                    false
                  end
                  private :===
                end
                true
              end
              private :===
            end

            class WrappedEach < MissingEach
              def grep(pattern)
                puts 'super'
                super
              end
            end

            puts WrappedEach.new.grep(Pattern.new) { |entry| entry + 10 }
            begin
              MissingEach.new.grep
            rescue ArgumentError => error
              puts error.message
            end
            begin
              MissingEach.new.grep_v(1, 2) { raise 'eager block' }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              MissingEach.new.grep(**{})
            rescue ArgumentError => error
              puts error.message
            end
            class Hash
              def ===(entry)
                puts self[:limit], entry
                entry == self[:limit]
              end
              private :===
            end
            puts [1, 2].grep(limit: 2)
            puts [1, 2, 3].grep(2..3)
            puts ['a', 1, 2].grep_v(Integer)
            puts [0.0, 1, 2].grep(1.0)
            a = [1]
            class << a
              def each
                yield 13
              end
              private :each
            end
            puts a.grep(13)
            h = {17 => 19}
            puts h.grep(Array) { |key, value| key + value }
            class << h
              def each
                yield 23
              end
              private :each
            end
            puts h.grep(23)
            """,
            "c65d1f4bf7d89b75af3cdfe2bd1301b388c5a1c41da7b941f524a1d380f8fc54"),
        ("control", """
            class Retaining
              include Enumerable
              def each
                $late = ->(entry) { yield entry }
                begin
                  puts((yield 2).nil?)
                  puts((yield 3).nil?)
                ensure
                  puts 'each ensure'
                end
                :each_result
              end
            end
            class Pattern
              def ===(entry)
                puts 'pattern', entry
                raise 'pattern failure' if entry == 11
                entry != 3
              end
              private :===
            end
            r = Retaining.new.grep(Pattern.new) do |entry|
              puts 'block', entry
              raise 'block failure' if entry == 13
              next entry + 10
            end
            puts r
            r << 30
            puts $late.call(5).nil?, $late.call(3).nil?
            puts r
            begin
              $late.call(11)
            rescue RuntimeError => error
              puts error.message
            end
            begin
              $late.call(13)
            rescue RuntimeError => error
              puts error.message
            end
            puts r.length
            puts Retaining.new.grep(Pattern.new) { |entry| break entry + 50 }
            begin
              $late.call(2)
            rescue LocalJumpError => error
              puts error.message
            end
            puts catch(:grep_done) {
              Retaining.new.grep(Pattern.new) { |entry| throw :grep_done, entry }
            }
            def return_from_grep
              Retaining.new.grep(Pattern.new) { |entry| return entry + 70 }
              :unexpected
            end
            puts return_from_grep
            r = Retaining.new.grep_v(Pattern.new)
            puts r, $late.call(3).nil?, r
            """,
            "7ecad55f905568dfeda6b87d46d1165e593adba03ac8b23c21946aaba9a0c99f"),
    ];
}
