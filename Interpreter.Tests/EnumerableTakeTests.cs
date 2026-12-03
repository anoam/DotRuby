using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableTakeTests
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
    public void AllocatesRequestedNativeCapacityBeforeAnyYield(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class OneTuple
              include Enumerable
              def each
                yield $payload, 2, 3, 4
              end
            end
            $payload = ['kept']
            $receiver = OneTuple.new
            """);

        (int Requested, int Embed, int Capacity)[] cases =
        [
            (0, 3, 3), (1, 3, 3), (2, 3, 3), (3, 3, 3), (4, 8, 8), (8, 8, 8),
            (9, 18, 18), (18, 18, 18), (19, 38, 38), (38, 38, 38), (39, 78, 78),
            (78, 78, 78), (79, 3, 79), (120, 3, 120)
        ];
        var globals = Globals(runtime);
        foreach (var (requested, embed, capacity) in cases)
        {
            Run(runtime, json, $"$result = $receiver.take({requested})");
            var result = Reference(globals["$result"]!);
            Assert.Equal(embed, NativeSize(result, "nativeEmbedCapacity"));
            Assert.Equal(capacity, NativeSize(result, "nativeCapacity"));
            Assert.Equal(requested == 0 ? 0 : 1, (int)result.GetType().GetProperty("Count", Members)!.GetValue(result)!);
            if (requested == 0)
                continue;
            var tuple = Reference(Buffer(result).GetValue(0)!);
            Assert.Equal(8, NativeSize(tuple, "nativeEmbedCapacity"));
            Assert.Same(Reference(globals["$payload"]!), Reference(Buffer(tuple).GetValue(0)!));
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenRetainedCallbackChecksPushBeforeItsStop(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class FrozenTake
              include Enumerable
              def each
                $late = ->(entry) { yield entry }
                yield 1
              end
            end
            $source = FrozenTake.new
            $result = $source.take(2)
            """);
        var globals = Globals(runtime);
        var result = Reference(globals["$result"]!);
        SetFrozen(result, true);
        Run(runtime, json, """
            begin
              $late.call(2)
            rescue FrozenError => e
              puts e.class
            end
            puts $result.length
            begin
              $late.call(3)
            rescue FrozenError => e
              puts e.class
            end
            puts $result.length
            $completed = $source.take(1)
            """);
        SetFrozen(Reference(globals["$completed"]!), true);
        Run(runtime, json, """
            begin
              $late.call(4)
            rescue FrozenError => e
              puts e.class
            end
            puts $completed.length
            """);
        AssertNativeOutput("frozen", "ba737a066baa3516269f721c9a812aee0783bfe9ac1e2239b5cce8889a30c0d7",
            output.ToString());

        // Clear only the host's test flag to observe whether a failed push decremented.
        Run(runtime, json, """
            $result = $source.take(2)
            """);
        var freshResult = Reference(globals["$result"]!);
        var position = output.GetStringBuilder().Length;
        SetFrozen(freshResult, true);
        Run(runtime, json, """
            begin
              $late.call(5)
            rescue FrozenError => e
              puts e.class
            end
            """);
        SetFrozen(freshResult, false);
        Run(runtime, json, """
            begin
              $late.call(6)
            rescue LocalJumpError => e
              puts e.message
            end
            puts $result
            """);
        Assert.Equal("FrozenError\nunexpected break\n1\n6\n", output.ToString()[position..]);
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

    private static Array Buffer(object array) => (Array)array.GetType().GetField("buffer", Members)!.GetValue(array)!;

    private static int NativeSize(object array, string name) =>
        (int)array.GetType().GetField(name, Members)!.GetValue(array)!;

    private static void SetFrozen(object array, bool value) =>
        array.GetType().GetProperty("IsFrozen", Members)!.SetValue(array, value);

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("count", """
            class CountsReceiver
              include Enumerable
              def each(*args)
                puts 'each', args.length
                yield 11
                yield 12
              end
              private :each
            end
            class DirectCount
              def to_int
                puts 'direct to_int'
                1
              end
              private :to_int
            end
            class DeniedCount < DirectCount
              def respond_to?(name, private_too)
                puts 'denied respond', name, private_too
                false
              end
            end
            class ReportedCount
              def respond_to_missing?(name, private_too)
                puts 'missing respond', name, private_too
                name == :to_int
              end
              private :respond_to_missing?
              def method_missing(name, *args)
                puts 'missing to_int', name, args.length
                1
              end
              private :method_missing
            end
            class QuietMissingCount
              def method_missing(name)
                puts 'quiet missing', name
                1
              end
              private :method_missing
            end
            class BadCount
              def initialize(value)
                @value = value
              end
              def to_int
                puts 'bad to_int'
                @value
              end
            end
            class RaisingCount
              def to_int
                raise 'conversion failed'
              end
            end
            class RedirectingCount
              def to_int
                puts 'redirect each'
                class << $count_receiver
                  def each
                    puts 'replacement each'
                    yield 54
                  end
                end
                1
              end
            end

            $count_receiver = CountsReceiver.new
            def show_take(count)
              begin
                puts 'count starts'
                result = $count_receiver.take(count) { raise 'ignored block ran' }
                puts result.length, result
              rescue ArgumentError, TypeError, RangeError, RuntimeError => e
                puts e.class, e.message
              end
            end

            begin
              $count_receiver.take
            rescue ArgumentError => e
              puts e.message
            end
            begin
              $count_receiver.take(DirectCount.new, DirectCount.new)
            rescue ArgumentError => e
              puts e.message
            end
            begin
              $count_receiver.take(**{})
            rescue ArgumentError => e
              puts e.message
            end
            begin
              $count_receiver.take(number: 1)
            rescue TypeError => e
              puts e.message
            end

            [0, -0.75, -1.5, 1.99, 2, 4, nil, true, false, 'x', :x, [],
             Object.new, DirectCount.new, DeniedCount.new, ReportedCount.new,
             QuietMissingCount.new, BadCount.new(nil), BadCount.new(0.5),
             RaisingCount.new, 1152921504606846976, 9223372036854775807,
             9223372036854775808, -9223372036854775808, -9223372036854775809,
             9.223372036854776e18, 1.0/0.0, -1.0/0.0, 0.0/0.0,
             BadCount.new(1152921504606846976), BadCount.new(9223372036854775808),
             RedirectingCount.new].each do |count|
              show_take(count)
            end
            """, "917289f953d346ae40c4742b45dcee4104310aca4cecd4952fd8fe5b6ecfc923"),
        ("entries", """
            class PackedEntries
              include Enumerable
              def each(*args)
                puts 'packed each', args.length
                puts((yield).nil?)
                puts((yield **{}).nil?)
                puts((yield nil).nil?)
                puts((yield $single).nil?)
                puts((yield $single, 2, 3, 4).nil?)
                puts((yield **$keywords).nil?)
                puts((yield $empty).nil?)
                puts((yield $single, 8, 9, 10).nil?)
                :each_return
              end
              private :each
            end
            class MissingEach
              include Enumerable
              def method_missing(name, *args)
                puts 'missing each', name, args.length
                puts((yield 7).nil?)
                yield 8
                raise 'past limit'
              end
              private :method_missing
            end
            class NoEach
              include Enumerable
            end
            class SuperTake < PackedEntries
              def take(n)
                super
              end
            end

            $single = [20]
            $empty = {}
            $keywords = {item: $single}
            source = PackedEntries.new
            zero_a = source.take(0)
            zero_b = source.take(0)
            puts zero_a.class, zero_a.length, zero_a.equal?(zero_b), NoEach.new.take(0).length
            result = source.take(79) { raise 'caller block should be ignored' }
            puts result.class, result.length, result[0].nil?, result[1].nil?, result[2].nil?
            puts result[3].equal?($single), result[4].class, result[4].length
            puts result[4][0].equal?($single), result[5][:item].equal?($single), result[6].equal?($empty)
            puts result[4].equal?(result[7]), result[7][0].equal?($single)
            result[4] << 19
            puts result[4].length, result[7].length
            puts MissingEach.new.take(2), SuperTake.new.take(1).length
            array = [$single, 80]
            class << array
              def each
                raise 'Array-owned take called each'
              end
            end
            direct = array.take(9223372036854775807)
            puts direct.class, direct.length, direct[0].equal?($single)
            pairs = {alpha: $single, beta: 7}.take(1)
            puts pairs.class, pairs.length, pairs[0][0], pairs[0][1].equal?($single)
            """, "9ccbb9686f2d3d9ec85e60988db3e0a08abe2fcbf3c1626ae7798ea1f40267ac"),
        ("control", """
            class RetainingTake
              include Enumerable
              def each
                $later = ->(entry) { yield entry }
                begin
                  puts 'each begin'
                  puts((yield 11).nil?)
                  puts 'after first'
                  puts((yield 12).nil?)
                  puts 'after second'
                ensure
                  puts 'ensure before'
                  puts((yield 13).nil?)
                  puts 'ensure after'
                end
                :each_return
              end
            end
            class PartialTake
              include Enumerable
              def each
                $later = ->(entry) { yield entry }
                puts((yield 21).nil?)
                :each_return
              end
            end
            class ExceptionalTake
              include Enumerable
              def each
                begin
                  yield 51
                  raise 'source failure'
                ensure
                  puts 'source ensure'
                end
              end
            end

            result = RetainingTake.new.take(2)
            puts 'stopped', result
            puts $later.call(14).nil?, result
            result = PartialTake.new.take(3)
            puts 'partial', result
            puts $later.call(22).nil?, result
            begin
              $later.call(23)
            rescue LocalJumpError => e
              puts e.message
            end
            puts 'after expired abort', result
            puts $later.call(24).nil?, result
            begin
              ExceptionalTake.new.take(2)
            rescue RuntimeError => e
              puts e.message
            end
            """, "da4df372e979658c3789b961e3fb889e725a8821f22134212b3a70a939201bc5"),
        ("live-conversion", """
            class LiveConversionSource
              include Enumerable
              def each
                puts 'each'
                yield 76
                yield 77
              end
            end
            class LiveConversionCount
              def respond_to?(name, all)
                puts 'install singleton hook', name, all
                class << self
                  def to_int
                    puts 'live to_int'
                    1
                  end
                end
                true
              end
            end
            class MissingConversionCount
              def respond_to?(name, all)
                puts 'install singleton missing', name, all
                class << self
                  def respond_to_missing?(name, all)
                    raise 'wrong singleton respond_to_missing?'
                  end
                  def method_missing(name)
                    raise 'wrong singleton method_missing'
                  end
                end
                true
              end
              def respond_to_missing?(name, all)
                puts 'original respond_to_missing', name, all
                true
              end
              private :respond_to_missing?
              def method_missing(name)
                puts 'original method_missing', name
                2
              end
              private :method_missing
            end
            source = LiveConversionSource.new
            puts source.take(LiveConversionCount.new)
            puts source.take(MissingConversionCount.new)
            """, "f4e4b61178627eaa7d0872822eb3fac65f280f6fac98f1423a181a0bf8705408"),
    ];
}
