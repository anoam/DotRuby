using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableTakeWhileTests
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
    public void PredicateReceivesNormalizedRawArgumentsBeforePacking(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class RawPrefix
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
            $true = true
            $receiver = RawPrefix.new
            """);

        var globals = Globals(runtime);
        var recorder = new RawYieldRecorder(globals["$true"]!, output);
        var value = globals["$true"]!.GetType();
        var rubyBlock = typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyBlock")!;
        var block = typeof(RawYieldRecorder).GetMethod(nameof(RawYieldRecorder.Capture))!
            .MakeGenericMethod(value).CreateDelegate(rubyBlock, recorder);
        var array = value.MakeArrayType();
        var empty = Expression.New(typeof(ReadOnlySpan<>).MakeGenericType(value).GetConstructor([array])!,
            Expression.Constant(Array.CreateInstance(value, 0), array));
        var receiver = Expression.Parameter(typeof(object));
        var call = Expression.Call(Expression.Constant(runtime),
            typeof(RubyInterpreter).GetMethod("InvokeEnumerableProtocol", Members)!,
            Expression.Convert(receiver, value), Expression.Constant("take_while"), empty,
            Expression.Constant(block, rubyBlock));
        var invoke = Expression.Lambda<Func<object, object>>(Expression.Convert(call, typeof(object)), receiver).Compile();

        var result = Reference(invoke(globals["$receiver"]!));
        var positional = Reference(globals["$empty"]!);
        var payload = Reference(globals["$payload"]!);
        Assert.Equal(new[] { 0, 1, 0, 1, 1, 1, 2, 2 }, recorder.Values.Select(args => args.Length));
        Assert.Same(positional, Reference(recorder.Values[3][0]));
        Assert.Same(payload, Reference(recorder.Values[5][0]));
        Assert.Same(positional, Reference(recorder.Values[7][1]));
        Assert.Same(Reference(recorder.Values[1][0]), Reference(Slot(result, 0)));
        Assert.Same(Reference(recorder.Values[1][0]), Reference(Slot(result, 2)));

        output.WriteLine(Count(result));
        output.WriteLine(ReferenceEquals(positional, Reference(Slot(result, 3))) ? "true" : "false");
        output.WriteLine(ReferenceEquals(payload, Reference(Slot(result, 5))) ? "true" : "false");
        output.WriteLine(ReferenceEquals(positional, Reference(Slot(Reference(Slot(result, 7)), 1))) ? "true" : "false");
        AssertNativeOutput("raw", "f50c6b22a7b1327289d93226cdc61c4968714a982c363141bce3123162240d1c",
            output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GrowsDefaultNativeSlotAndAllocatesRetainedTupleCapacity(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class GrowingPrefix
              include Enumerable
              def each
                $late = ->(entry) { yield entry }
                yield $payload, 2, 3, 4
                3.times do |index|
                  yield index
                end
              end
            end
            $payload = ['kept']
            source = GrowingPrefix.new
            $empty_result = source.take_while { |value| false }
            $result = source.take_while { |value| true }
            """);
        var globals = Globals(runtime);
        var empty = Reference(globals["$empty_result"]!);
        Assert.Equal(0, Count(empty));
        Assert.Equal(3, NativeSize(empty, "nativeEmbedCapacity"));
        Assert.Equal(3, NativeSize(empty, "nativeCapacity"));

        var result = Reference(globals["$result"]!);
        Assert.Equal(4, Count(result));
        Assert.Equal(3, NativeSize(result, "nativeEmbedCapacity"));
        Assert.Equal(20, NativeSize(result, "nativeCapacity"));
        var tuple = Reference(Slot(result, 0));
        Assert.Equal(4, Count(tuple));
        Assert.Equal(8, NativeSize(tuple, "nativeEmbedCapacity"));
        Assert.Equal(8, NativeSize(tuple, "nativeCapacity"));
        Assert.Same(Reference(globals["$payload"]!), Reference(Slot(tuple, 0)));

        Run(runtime, json, """
            17.times do |index|
              $late.call(index)
            end
            """);
        Assert.Equal(21, Count(result));
        Assert.Equal(37, NativeSize(result, "nativeCapacity"));
        Assert.Same(tuple, Reference(Slot(result, 0)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenRetainedResultChecksMutabilityOnlyAfterTruthyPredicate(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class FrozenPrefix
              include Enumerable
              def each
                $late = ->(entry) { yield entry }
                yield 1
              end
            end
            $result = FrozenPrefix.new.take_while { |value| puts 'predicate', value; value != 2 }
            """);
        var result = Reference(Globals(runtime)["$result"]!);
        result.GetType().GetProperty("IsFrozen", Members)!.SetValue(result, true);
        Run(runtime, json, """
            begin
              $late.call(2)
            rescue LocalJumpError => error
              puts error.class, error.message
            end
            [3, 4].each do |entry|
              begin
                $late.call(entry)
              rescue FrozenError => error
                puts error.class
              end
            end
            puts $result.length
            """);
        AssertNativeOutput("frozen", "6c18afb7bac274131d2ddc232d22c798f77d64cfecd4cfeedccc946c4d38ccf7",
            output.ToString());
        Assert.Equal(1, Count(result));
        Assert.Equal(3, NativeSize(result, "nativeCapacity"));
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

    private static int Count(object array) => (int)array.GetType().GetProperty("Count", Members)!.GetValue(array)!;

    private static object Slot(object array, int index) =>
        ((Array)array.GetType().GetField("buffer", Members)!.GetValue(array)!).GetValue(index)!;

    private static int NativeSize(object array, string name) =>
        (int)array.GetType().GetField(name, Members)!.GetValue(array)!;

    private sealed class RawYieldRecorder(object returnValue, TextWriter output)
    {
        public List<object[]> Values { get; } = [];

        public TValue Capture<TValue>(ReadOnlySpan<TValue> arguments) where TValue : struct
        {
            Values.Add(arguments.ToArray().Cast<object>().ToArray());
            output.WriteLine(arguments.Length);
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
        ("entries", """
            class PrefixEntries
              include Enumerable
              def each
                puts((yield).nil?)
                puts((yield **{}).nil?)
                puts((yield $single, **{}).nil?)
                puts((yield $single, 2, 3, 4).nil?)
                puts((yield $single, 2, 3, 4).nil?)
                puts((yield **$keywords).nil?)
                puts((yield $empty).nil?)
                puts((yield :stop).nil?)
                raise 'unexpected tail'
              end
              private :each
            end

            class MissingPrefixEach
              include Enumerable
              def method_missing(name, *args)
                puts 'missing each', name, args.length
                yield 11
                yield 12
                yield 13
              end
              private :method_missing
            end

            class NoPrefixEach
              include Enumerable
            end

            $single = [20]
            $keywords = {item: $single}
            $empty = {}
            result = PrefixEntries.new.take_while do |first, second|
              puts first.nil?, second.nil?
              $single << second if second == 2
              first == :stop ? nil : 0
            end
            puts result.class, result.length, result[0].nil?, result[1].nil?, result[2].equal?($single)
            puts result[3].class, result[3].length, result[3][0].equal?($single), result[3].equal?(result[4])
            result[3] << 19
            puts result[3].length, result[4].length, $single.length
            puts result[5].equal?($keywords), result[5][:item].equal?($single), result[6].equal?($empty)
            puts MissingPrefixEach.new.take_while { |value| value < 12 }
            begin
              NoPrefixEach.new.take_while { true }
            rescue NoMethodError => error
              puts error.class
            end

            array = [19, $single, 21]
            class << array
              def each
                raise 'Array-owned take_while called each'
              end
            end
            direct = array.take_while do |value|
              array[0] = 85 if value == 21
              value != 21
            end
            puts direct.length, direct[0], direct[1].equal?($single)
            pairs = {alpha: 19, beta: $single, gamma: 31}.take_while do |pair|
              pair[0] != :gamma
            end
            puts pairs.class, pairs.length, pairs[0][0], pairs[1][1].equal?($single)
            """, "227f80e02e365c4ab2f6e9c85167271e023d5ae870f38d5c514a4e39a9b8941d"),
        ("replay", """
            class ReplayPrefix
              include Enumerable
              def each
                raise 'old each ran'
              end
              def size
                raise 'size ran'
              end
              private :each
              private :size
            end

            source = ReplayPrefix.new
            begin
              source.take_while(1) { raise 'block ran with invalid arity' }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.take_while(item: 1)
            rescue ArgumentError => error
              puts error.message
            end
            saved = source.take_while(**{})
            puts saved.class, saved.size.nil?, saved.each.equal?(saved)
            copy = saved.each(71)
            puts copy.size.nil?
            class << source
              def each
                puts 'replacement each'
                yield 41
                yield 42
              end
              private :each
            end
            puts saved.each { |value| value == 41 }
            puts saved.each { |value| true }
            begin
              copy.each { |value| true }
            rescue ArgumentError => error
              puts error.message
            end
            class << source
              def take_while(entry = 88)
                puts 'replacement take_while'
                yield entry
                :changed
              end
              private :take_while
            end
            puts saved.each { |value| puts value }
            puts copy.each { |value| puts value }
            """, "c1a8fde8a065a90792a5f11ebef3962921979e60b5cf0f9f21948b336ac79389"),
        ("control", """
            class PrefixControl
              include Enumerable
              def each
                begin
                  yield 1
                  yield 2
                rescue RuntimeError
                  puts 'rescued predicate'
                  yield 3
                ensure
                  puts 'each ensure'
                end
              end
            end

            source = PrefixControl.new
            puts(source.take_while { break 17 })
            def return_from_prefix
              PrefixControl.new.take_while { return 19 }
              21
            end
            puts return_from_prefix
            puts catch(:prefix) { source.take_while { throw :prefix, 23 }; 25 }
            puts source.take_while { |value| next value == 1 }
            tries = 0
            puts source.take_while { |value| tries = tries + 1; redo if tries == 1; value == 1 }
            puts tries
            puts source.take_while { |value| raise 'predicate failure' if value == 1; true }

            class EnsurePrefix
              include Enumerable
              def each
                begin
                  begin
                    yield :before
                    yield :stop
                    raise 'unreachable tail'
                  ensure
                    puts 'inner ensure', (yield :during).nil?
                  end
                rescue Exception
                  puts 'unexpected rescue'
                ensure
                  puts 'outer ensure'
                  yield :stop
                  raise 'unreachable outer tail'
                end
              end
            end
            puts EnsurePrefix.new.take_while { |value| puts value; value != :stop }

            class ReturningPrefix
              include Enumerable
              def each
                begin
                  yield 1
                ensure
                  puts((yield 2).nil?)
                  return 99
                end
              end
            end
            puts ReturningPrefix.new.take_while { |value| value == 2 }
            """, "abf2366316fa885d3e6a9a6ad918bd3b561ed39a7a9b4f9a12104bd1f147b6f6"),
        ("retained", """
            class RetainingPrefix
              include Enumerable
              def each
                $late = ->(value) { yield value }
                entries = [1, 2]
                begin
                  entries.each do |value|
                    puts((yield value).nil?)
                    entries << 3 if value == 2
                  end
                ensure
                  puts 'ensure', (yield 4).nil?
                end
                :ignored
              end
            end

            source = RetainingPrefix.new
            all = source.take_while { |value| true }
            puts all
            result = source.take_while do |value|
              puts 'predicate', value
              value != 2 && value != 5
            end
            puts result.equal?(all), result.length
            result << 40
            puts $late.call(6).nil?
            begin
              $late.call(5)
            rescue LocalJumpError => error
              puts error.class, error.message
            end
            puts $late.call(7).nil?, result, all
            """, "8f526f3409be3e0d47ba62d5e77ea709d5d07b66b8a681bc0df6503fcec1afae"),
    ];
}
