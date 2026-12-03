using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableDropWhileTests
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
    public void PredicateReceivesZeroArgumentsOrOnePackedEntry(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class RawSuffix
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
            $false = false
            $mutation = 79
            $receiver = RawSuffix.new
            """);

        var globals = Globals(runtime);
        var recorder = new PackedYieldRecorder(globals["$true"]!, globals["$false"]!, globals["$mutation"]!, output);
        var value = globals["$true"]!.GetType();
        var rubyBlock = typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyBlock")!;
        var block = typeof(PackedYieldRecorder).GetMethod(nameof(PackedYieldRecorder.Capture))!
            .MakeGenericMethod(value).CreateDelegate(rubyBlock, recorder);
        var array = value.MakeArrayType();
        var empty = Expression.New(typeof(ReadOnlySpan<>).MakeGenericType(value).GetConstructor([array])!,
            Expression.Constant(Array.CreateInstance(value, 0), array));
        var receiver = Expression.Parameter(typeof(object));
        var call = Expression.Call(Expression.Constant(runtime),
            typeof(RubyInterpreter).GetMethod("InvokeEnumerableProtocol", Members)!,
            Expression.Convert(receiver, value), Expression.Constant("drop_while"), empty,
            Expression.Constant(block, rubyBlock));
        var invoke = Expression.Lambda<Func<object, object>>(Expression.Convert(call, typeof(object)), receiver).Compile();

        var result = Reference(invoke(globals["$receiver"]!));
        var positional = Reference(globals["$empty"]!);
        var payload = Reference(globals["$payload"]!);
        Assert.Equal(new[] { 0, 1, 0, 1, 1, 1, 1 }, recorder.Values.Select(args => args.Length));
        Assert.Same(positional, Reference(recorder.Values[3][0]));
        Assert.Same(payload, Reference(recorder.Values[5][0]));
        var tuple = Reference(Slot(result, 0));
        Assert.Equal(3, Count(tuple));

        output.WriteLine(Count(result));
        output.WriteLine(ReferenceEquals(Reference(recorder.Values[6][0]), tuple) ? "true" : "false");
        output.WriteLine(ReferenceEquals(payload, Reference(Slot(tuple, 0))) ? "true" : "false");
        output.WriteLine(ReferenceEquals(positional, Reference(Slot(Reference(Slot(result, 1)), 1))) ? "true" : "false");
        AssertNativeOutput("raw", "4fa2ef98a888a471179038a69fdde0e0c8ca6f4cdbfe07856d00dd9cf7bd3297",
            output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GrowsTheLiveDefaultSlotAndAllocatesNormalizedTuples(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, json, """
            class GrowingSuffix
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
            source = GrowingSuffix.new
            $empty_result = source.drop_while { |value| true }
            $result = source.drop_while { |value| false }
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
        Assert.Equal(0, Count(empty));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenRetainedResultFailsAfterPredicateAndRemainsInCollectingPhase(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class FrozenSuffix
              include Enumerable
              def each
                $late = ->(value) { yield value }
                yield 1
              end
            end
            $result = FrozenSuffix.new.drop_while { |value| puts 'predicate', value; value != 3 }
            """);
        var result = Reference(Globals(runtime)["$result"]!);
        result.GetType().GetProperty("IsFrozen", Members)!.SetValue(result, true);
        Run(runtime, json, """
            [2, 3, 4].each do |entry|
              begin
                puts $late.call(entry).nil?
              rescue FrozenError => error
                puts error.class
              end
            end
            puts $result.length
            """);
        AssertNativeOutput("frozen", "06d5783101ad59c5a8c9bd3d6a83e256551a7218cd04e0643c9b37ab864df00a",
            output.ToString());
        Assert.Equal(0, Count(result));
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

    private sealed class PackedYieldRecorder(object truthy, object falsey, object mutation, TextWriter output)
    {
        public List<object[]> Values { get; } = [];

        public TValue Capture<TValue>(ReadOnlySpan<TValue> arguments) where TValue : struct
        {
            Values.Add(arguments.ToArray().Cast<object>().ToArray());
            output.WriteLine(arguments.Length);
            if (Values.Count != 7)
                return (TValue)truthy;

            var entry = Reference(arguments[0]);
            entry.GetType().GetMethod("Append", Members)!.Invoke(entry, [mutation]);
            return (TValue)falsey;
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
            class SuffixEntries
              include Enumerable
              def each
                puts((yield).nil?)
                puts((yield **{}).nil?)
                puts((yield $single, **{}).nil?)
                puts((yield $single, 2, 3, 4).nil?)
                puts((yield $single, 2, 3, 4).nil?)
                puts((yield **$keywords).nil?)
                puts((yield $empty).nil?)
                puts((yield nil).nil?)
                :ignored
              end
              private :each
            end

            class MissingSuffixEach
              include Enumerable
              def method_missing(name, *args)
                puts 'missing each', name, args.length
                yield 11
                yield 12
                yield 13
              end
              private :method_missing
            end

            class NoSuffixEach
              include Enumerable
            end

            $single = [20]
            $keywords = {item: $single}
            $empty = {}
            result = SuffixEntries.new.drop_while do |entry|
              puts 'predicate', entry.nil?, entry.equal?($single)
              if entry.equal?($single)
                0
              elsif entry.nil?
                true
              else
                $first_tuple = entry
                entry << 19
                nil
              end
            end
            puts result.class, result.length, result[0].equal?($first_tuple), result[0][0].equal?($single)
            puts result[0].length, result[1].length, result[1].equal?(result[0])
            puts result[2].equal?($keywords), result[2][:item].equal?($single), result[3].equal?($empty), result[4].nil?
            puts MissingSuffixEach.new.drop_while { |value| value < 12 }
            begin
              NoSuffixEach.new.drop_while { true }
            rescue NoMethodError => error
              puts error.class
            end

            array = [19, $single, 21]
            class << array
              def each
                raise 'Array-owned drop_while called each'
              end
            end
            direct = array.drop_while do |value|
              array[1] = 85 if value.equal?($single)
              value == 19
            end
            puts direct.length, direct[0], direct[1]
            pairs = {alpha: 19, beta: $single, gamma: 31}.drop_while { |pair| pair[0] == :alpha }
            puts pairs.class, pairs.length, pairs[0][0], pairs[0][1].equal?($single), pairs[1][0]
            """, "a9937aca3731f5eb28160f516fded2f0dbf3441f10cfa38f4692245681ce23bb"),
        ("replay", """
            class ReplaySuffix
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

            source = ReplaySuffix.new
            begin
              source.drop_while(1) { raise 'block ran with invalid arity' }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.drop_while(item: 1)
            rescue ArgumentError => error
              puts error.message
            end
            saved = source.drop_while(**{})
            puts saved.class, saved.size.nil?, saved.each.equal?(saved)
            copy = saved.each(71)
            puts copy.size.nil?
            class << source
              def each
                puts 'replacement each'
                yield 41
                yield 42
                yield 43
              end
              private :each
            end
            puts saved.each { |value| value == 41 }
            puts saved.each { |value| true }.length
            begin
              copy.each { |value| true }
            rescue ArgumentError => error
              puts error.message
            end
            class << source
              def take_while
                raise 'wrong saved name'
              end
              def drop_while(entry = 88)
                puts 'replacement drop_while'
                yield entry
                :changed
              end
              private :drop_while
            end
            puts saved.each { |value| puts value }
            puts copy.each { |value| puts value }
            """, "3ceae3a0bdfa09ba29df64125e041ef1d3a7d9d85fa45299c6d684fbbfc57ebd"),
        ("control", """
            class SuffixControl
              include Enumerable
              def each
                begin
                  puts((yield 1).nil?)
                  puts((yield 2).nil?)
                rescue RuntimeError
                  puts 'rescued predicate'
                  puts((yield 3).nil?)
                ensure
                  puts 'each ensure'
                end
              end
            end

            source = SuffixControl.new
            puts(source.drop_while { break 17 })
            def return_from_suffix
              SuffixControl.new.drop_while { return 19 }
              21
            end
            puts return_from_suffix
            puts catch(:suffix) { source.drop_while { throw :suffix, 23 }; 25 }
            puts source.drop_while { |value| next value == 1 }
            tries = 0
            puts source.drop_while { |value| tries = tries + 1; redo if tries == 1; value == 1 }
            puts tries
            puts source.drop_while { |value| raise 'predicate failure' if value == 1; false }

            class ContinuingSuffix
              include Enumerable
              def each
                begin
                  puts((yield 5).nil?)
                  puts((yield 6).nil?)
                  puts 'source tail'
                ensure
                  puts 'tail ensure', (yield 7).nil?
                  return 99
                end
              end
            end
            puts ContinuingSuffix.new.drop_while { |entry| puts 'predicate', entry; false }
            """, "14a575358174fb370173c4893c6717849a146500696409e65233210c5378641f"),
        ("retained", """
            class RetainingSuffix
              include Enumerable
              def each
                $late = ->(value) { yield value }
                puts((yield :start).nil?)
                :ignored
              end
            end

            source = RetainingSuffix.new
            result = source.drop_while do |value|
              puts 'predicate', value
              if value == :outer
                puts 'nested true', $late.call(:skip).nil?
                puts 'nested false', $late.call(:stop).nil?
                puts 'nested after', $late.call(:inside).nil?
                true
              else
                value != :stop
              end
            end
            puts 'fresh result', result.class, result.length
            result << :caller
            puts 'outer returned nil', $late.call(:outer).nil?
            puts 'late returned nil', $late.call(:after).nil?
            puts result
            again = source.drop_while { |value| puts 'fresh predicate', value; false }
            puts again.equal?(result), again, result.length
            """, "3c1afd5f9beecbdb023256278f61e34fab1104cf9b5903ca6832e332d2fcd6a5"),
    ];
}
