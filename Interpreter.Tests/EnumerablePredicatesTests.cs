using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerablePredicatesTests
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
        var actual = output.ToString();
        Assert.True(expected == Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(actual))),
            $"Unexpected output for {name}:\n{actual}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WarningHookRespectsNativeVerbosity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            $quiet = nil
            $normal = false
            $verbose = true
            class << Warning
              def warn(message)
                puts 'warning'
              end
            end
            class Entries
              include Enumerable
              def each
                puts 'each'
                yield 1
              end
            end
            """);
        var globals = Globals(runtime);
        foreach (var state in new[] { "$quiet", "$normal", "$verbose" })
        {
            globals["$VERBOSE"] = globals[state];
            Run(runtime, json, """
                puts Entries.new.any?(1) { raise 'unused' }
                puts({a: 1}.any?(Array) { raise 'unused' })
                puts({}.any?(Array) { raise 'unused' })
                """);
        }

        Assert.Equal("each\ntrue\ntrue\nfalse\n" +
            string.Concat(Enumerable.Repeat("warning\neach\ntrue\nwarning\ntrue\nfalse\n", 2)), output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NormalizesRawArgcAndUsesPackedPairsForUnknownBlockArity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class RawEntries
              include Enumerable
              def each
                puts((yield).nil?)
                puts((yield nil).nil?)
                puts((yield **{}).nil?)
                puts((yield $empty).nil?)
                puts((yield k: 7).nil?)
                puts((yield $payload, **{}).nil?)
                puts((yield $payload, k: 8).nil?)
                puts((yield $payload, $empty).nil?)
              end
            end
            $empty = {}
            $payload = []
            $receiver = RawEntries.new
            $hash = {a: $payload, b: $payload}
            $false = false
            """);

        var globals = Globals(runtime);
        var recorder = new RawYieldRecorder(globals["$false"]!);
        var value = globals["$false"]!.GetType();
        var rubyBlock = typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyBlock")!;
        var block = typeof(RawYieldRecorder).GetMethod(nameof(RawYieldRecorder.Capture))!
            .MakeGenericMethod(value).CreateDelegate(rubyBlock, recorder);
        var array = value.MakeArrayType();
        var empty = Expression.New(typeof(ReadOnlySpan<>).MakeGenericType(value).GetConstructor([array])!,
            Expression.Constant(Array.CreateInstance(value, 0), array));
        var receiver = Expression.Parameter(typeof(object));
        var call = Expression.Call(Expression.Constant(runtime),
            typeof(RubyInterpreter).GetMethod("InvokeEnumerableProtocol", Members)!,
            Expression.Convert(receiver, value), Expression.Constant("any?"), empty, Expression.Constant(block, rubyBlock));
        var invoke = Expression.Lambda<Func<object, object>>(Expression.Convert(call, typeof(object)), receiver).Compile();

        Assert.Equal(globals["$false"], invoke(globals["$receiver"]!));
        Assert.Equal(string.Concat(Enumerable.Repeat("true\n", 8)), output.ToString());
        Assert.Equal(new[] { 0, 1, 0, 1, 1, 1, 2, 2 }, recorder.Values.Select(args => args.Length));
        Assert.Same(Reference(globals["$empty"]!), Reference(recorder.Values[3][0]));
        Assert.Same(Reference(globals["$payload"]!), Reference(recorder.Values[5][0]));
        Assert.Same(Reference(globals["$empty"]!), Reference(recorder.Values[7][1]));

        recorder.Values.Clear();
        Assert.Equal(globals["$false"], invoke(globals["$hash"]!));
        var pairs = recorder.Values.Select(args => Reference(Assert.Single(args))).ToArray();
        Assert.Equal(2, pairs.Length);
        Assert.NotSame(pairs[0], pairs[1]);
        foreach (var pair in pairs)
        {
            var type = pair.GetType();
            Assert.Equal(3, type.GetField("nativeCapacity", Members)!.GetValue(pair));
            var buffer = (Array)type.GetField("buffer", Members)!.GetValue(pair)!;
            Assert.Same(Reference(globals["$payload"]!), Reference(buffer.GetValue(1)!));
        }
    }

    private static void Run(RubyInterpreter runtime, bool json, string source)
    {
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
    }

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", Members)!.GetValue(runtime)!;

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class RawYieldRecorder(object returnValue)
    {
        public List<object[]> Values { get; } = [];

        public TValue Capture<TValue>(ReadOnlySpan<TValue> arguments) where TValue : struct
        {
            Values.Add(arguments.ToArray().Cast<object>().ToArray());
            return (TValue)returnValue;
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("quantifiers", """
            class Sequence
              include Enumerable
              def initialize(entries)
                @entries = entries
              end
              def each
                @entries.each { |entry| puts((yield *entry).nil?) }
                :ignored
              end
              private :each
            end

            empty = Sequence.new([])
            puts empty.all?, empty.any?, empty.one?, empty.none?
            values = Sequence.new([[], [false], [nil], [[]], [nil, false], [0]])
            puts values.all?, values.any?, values.one?, values.none?
            puts Sequence.new([[], [false], [0]]).one?
            puts Sequence.new([[nil], [false]]).none?
            puts Sequence.new([[[]], [0]]).all?
            puts Sequence.new([[], [5]]).all?(Integer)
            puts Sequence.new([[], [5]]).one?(nil)
            begin
              empty.all?(1, 2) { raise 'unused' }
            rescue ArgumentError => error
              puts error.message
            end

            class MissingEntries
              include Enumerable
              def method_missing(name, *arguments)
                puts name, arguments.length
                yield 11
              end
              private :method_missing
            end
            class ChildEntries < MissingEntries
              def any?(pattern)
                puts 'super'
                super
              end
            end
            puts ChildEntries.new.any?(Integer)

            array = [false]
            class << array
              def each
                puts 'array each'
                yield 11
              end
            end
            puts array.all?, array.any?, array.one?, array.none?
            """, "e8cf4222b03850a85f2bbe40e777569a4cf7b8f65e9a05a7896af3c666256691"),

        ("yields", """
            class YieldEntries
              include Enumerable
              def each
                yield **{}
                yield $empty
                yield k: 7
                yield $marker, **{}
                yield $marker, k: 8
                yield $marker, 2, 3, 4
                yield $marker, 2, 3, 4
              end
            end
            class KeywordProbe
              def probe(value = nil, k: 0)
                puts value.class, k
              end
            end
            class Pattern
              def ===(value)
                puts value.class
                puts value.equal?($empty) if value.is_a?(Hash) && value.empty?
                KeywordProbe.new.probe(value) if value.is_a?(Hash)
                if value.is_a?(Array) && value.length == 4
                  puts value[0].equal?($marker), value.equal?($previous)
                  $previous = value
                  value << :mutated
                end
                class << self
                  private :===
                end
                false
              end
              private :===
            end
            $empty = {}
            $marker = []
            entries = YieldEntries.new
            puts entries.any?(Pattern.new), $previous.length
            puts entries.none? { |first, second|
              puts first.class, second.class
              puts first.equal?($empty) if first.is_a?(Hash) && first.empty?
              KeywordProbe.new.probe(first) if first.is_a?(Hash)
              KeywordProbe.new.probe(second) if second.is_a?(Hash)
              false
            }

            class DynamicPattern
              def ===(value)
                puts 'original case equality', value.nil?
                class << self
                  def ===(value)
                    puts 'current case equality', value.class
                    0
                  end
                  private :===
                end
                false
              end
              private :===
            end
            puts entries.any?(DynamicPattern.new)
            """, "cb46000f7a63c05608805e7286aed5feb04e4da51c9dd2e31fc4af3941f09df7"),

        ("control", """
            class EnsuringEntries
              include Enumerable
              def each
                $late = ->(x) { yield x }
                begin
                  begin
                    puts((yield 1).nil?)
                    yield 2
                  ensure
                    puts((yield 3).nil?)
                  end
                rescue Exception
                  puts 'unexpected rescue'
                ensure
                  puts((yield 4).nil?)
                end
              end
            end

            entries = EnsuringEntries.new
            puts entries.one? { |x| puts x; true }
            puts $late.call(5).nil?
            puts entries.any? { |x| puts x; x % 2 == 1 }
            puts $late.call(8).nil?
            begin
              $late.call(9)
            rescue LocalJumpError => error
              puts error.message
            end
            puts entries.none? { |x| puts x; x == 1 }

            class OneEntry
              include Enumerable
              def each
                $late = ->(x) { yield x }
                yield 1
              end
            end
            puts OneEntry.new.one? { |x| puts x; true }
            begin
              $late.call(6)
            rescue LocalJumpError => error
              puts error.message
            end
            puts $late.call(7).nil?
            puts OneEntry.new.all? { |x| puts x; x == 1 }
            begin
              $late.call(8)
            rescue LocalJumpError => error
              puts error.message
            end

            class ControlEntry
              include Enumerable
              def each
                begin
                  yield 1
                  yield 2
                ensure
                  puts 'ensure'
                end
              end
            end
            puts(ControlEntry.new.any? { break 17 })
            def return_from_predicate
              ControlEntry.new.none? { return 19 }
            end
            puts return_from_predicate
            puts catch(:predicate) { ControlEntry.new.all? { throw :predicate, 23 } }
            puts ControlEntry.new.one? { |x| next x == 2 }
            tries = 0
            puts ControlEntry.new.any? { tries += 1; redo if tries == 1; true }
            puts tries
            """, "06ab8f23ecb17ebda4f6c4b477718c4b19e92bc239d51ffe9819a72283c2a209"),

        ("hash", """
            class HashChild < Hash
              def any?(*arguments)
                puts 'hash super'
                super
              end
              def each
                puts 'custom each'
                yield false
              end
              private :each
            end
            hash = HashChild.new
            puts hash.any?
            hash[:a] = $payload = []
            hash[:b] = 2
            puts hash.any?, hash.all?
            puts hash.any? { |pair| puts pair.class, pair[0], pair[1].equal?($payload); true }
            puts hash.any? { |key, value, extra| puts key, value.class, extra.nil?; key == :b }

            class PairPattern
              def ===(pair)
                puts pair.class, pair[0], pair[1].equal?($payload), pair.equal?($previous)
                $previous = pair
                pair << :mutation
                false
              end
              private :===
            end
            puts hash.any?(PairPattern.new), $previous.length
            hash[:c] = 3
            puts hash.any? { |key, value|
              puts key, value.class
              if key == :a
                hash.delete(:b)
                hash[:c] = 4
              end
              value == 4
            }
            begin
              hash.any? { hash[:new] = 1 }
            rescue RuntimeError => error
              puts error.message
            end
            hash[:new] = 2
            puts hash[:new]
            puts(hash.any? { break 17 })

            changing = {1=>1, 2=>2, 3=>3, 4=>4, 5=>5, 6=>6, 7=>7, 8=>8}
            class ExtraKey
              include Enumerable
              def each
                yield 9
              end
            end
            begin
              changing.any? { ExtraKey.new.tally(changing); true }
            rescue RuntimeError => error
              puts error.message
            end
            puts changing[9]
            """, "cd44665eebdc7826fd8492e98165de36412f7b1fa489be14d413a940c0d00ac8"),

        ("warning", """
            class EmptyEntries
              include Enumerable
              def each
                puts 'empty each'
              end
            end
            class WarningEntries
              include Enumerable
              def each
                raise 'should have been replaced'
              end
            end
            $entries = WarningEntries.new
            $hash = {a: 1}
            class << Warning
              def warn(message)
                puts(message.class, message.end_with?("warning: given block not used\n"))
                class << $entries
                  def each
                    puts 'current each'
                    yield 9
                  end
                  private :each
                end
                $hash.clear
              end
              private :warn
            end

            empty = EmptyEntries.new
            puts empty.all?(9) { raise 'unused' }
            puts empty.any?(9) { raise 'unused' }
            puts empty.one?(9) { raise 'unused' }
            puts empty.none?(9) { raise 'unused' }
            puts $entries.any?(9) { raise 'unused' }
            $hash[:a] = 1
            puts $hash.any?(Array) { raise 'unused' }
            puts $hash.any?(Array) { raise 'unused' }
            begin
              {}.any?(1, 2) { raise 'unused' }
            rescue ArgumentError => error
              puts error.message
            end
            class << Warning
              def warn(message)
                raise 'warning failed first'
              end
            end
            begin
              EmptyEntries.new.all?(9) { true }
            rescue RuntimeError => error
              puts error.message
            end
            begin
              {a: 1}.any?(9) { true }
            rescue RuntimeError => error
              puts error.message
            end
            """, "88f72e7d03e029a3febb90a813b798b8ba9588b693caf753b201c3f5c2f69e2d"),
    ];
}
