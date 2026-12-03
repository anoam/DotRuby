using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableDropTests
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
    public void GrowsDefaultNativeSlotAndAllocatesRetainedTupleCapacity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class GrowingDrop
              include Enumerable
              def each
                $late = ->(entry) { yield entry }
                yield :skipped, $payload, 1, 2
                yield $payload, 2, 3, 4
                3.times do |index|
                  yield index
                end
              end
            end
            $payload = ['kept']
            source = GrowingDrop.new
            $empty_result = source.drop(9223372036854775807)
            $result = source.drop(1)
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
    public void FrozenRetainedResultAllowsSkippingAndRejectsPush(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, """
            class FrozenDrop
              include Enumerable
              def each
                $late = ->(entry) { yield entry }
                yield 1
              end
            end
            $result = FrozenDrop.new.drop(3)
            """);
        var result = Reference(Globals(runtime)["$result"]!);
        result.GetType().GetProperty("IsFrozen", Members)!.SetValue(result, true);
        Run(runtime, json, """
            puts $late.call(2).nil?, $late.call(3).nil?
            [4, 5].each do |entry|
              begin
                $late.call(entry)
              rescue FrozenError => e
                puts e.class
              end
            end
            puts $result.length
            """);
        AssertNativeOutput("frozen", "9346fc222443b18cacf904be5d843b84fd0c73e67430412adea2b7a65cabd81b",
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

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("count", """
            class DropSource
              include Enumerable
              def each
                puts 'each'
                puts((yield 10).nil?)
                puts((yield 20).nil?)
                :ignored
              end
              private :each
            end

            class PrivateCount
              def to_int
                puts 'private to_int'
                1
              end
              private :to_int
            end

            class MissingCount
              def respond_to_missing?(name, all)
                puts name, all
                name == :to_int
              end
              private :respond_to_missing?
              def method_missing(name)
                puts 'missing to_int', name
                1152921504606846976
              end
              private :method_missing
            end

            class LiveCount
              def respond_to?(name, all)
                puts 'install conversion', name, all
                class << self
                  def to_int
                    class << $drop_receiver
                      def each
                        puts 'replacement each'
                        yield 41
                        yield 42
                      end
                      private :each
                    end
                    1
                  end
                end
                true
              end
            end

            $drop_receiver = DropSource.new
            def show_drop(count)
              result = $drop_receiver.drop(count) { raise 'ignored block ran' }
              puts result.class, result.length, result
            rescue ArgumentError, TypeError, RangeError => e
              puts e.class, e.message
            end

            begin
              $drop_receiver.drop(**{})
            rescue ArgumentError => e
              puts e.message
            end
            begin
              $drop_receiver.drop(PrivateCount.new, 2)
            rescue ArgumentError => e
              puts e.message
            end
            [0, -0.75, -1.5, 1.99, 2, nil, PrivateCount.new, MissingCount.new,
             1152921504606846976, 9223372036854775807, 9223372036854775808,
             -9223372036854775808, -9223372036854775809, LiveCount.new].each do |count|
              show_drop(count)
            end
            """, "d2b1e1c9ae11f6c805bce21ef3fa73400b7ce2af82e4ec95016b17b8c66b6446"),
        ("entries", """
            class DropEntries
              include Enumerable
              def each
                puts((yield :skipped, $single, **$keywords).nil?)
                puts((yield).nil?)
                puts((yield **{}).nil?)
                puts((yield $single, **{}).nil?)
                puts((yield $single, 2, 3, 4).nil?)
                puts((yield $single, 2, 3, 4).nil?)
                puts((yield **$keywords).nil?)
                puts((yield $keywords).nil?)
                puts((yield $empty).nil?)
                :ignored
              end
              private :each
            end

            class WrappedDrop < DropEntries
              def drop(count)
                super
              end
            end

            class MissingDropEach
              include Enumerable
              def method_missing(name, *args)
                puts 'missing each', name, args.length
                yield 11
                yield 12
              end
              private :method_missing
            end

            class NoDropEach
              include Enumerable
            end

            def observe_drop(entry = nil, item: :default)
              puts entry.class, item
            end

            $single = [20]
            $empty = {}
            $keywords = {item: $single}
            result = WrappedDrop.new.drop(1)
            puts result.class, result.length, result[0].nil?, result[1].nil?, result[2].equal?($single)
            puts result[3].class, result[3].length, result[3][0].equal?($single), result[3].equal?(result[4])
            result[3] << 19
            puts result[3].length, result[4].length
            puts result[5].equal?($keywords), result[5][:item].equal?($single)
            puts result[6].equal?($keywords), result[7].equal?($empty)
            observe_drop(result[5])
            puts MissingDropEach.new.drop(1)
            begin
              NoDropEach.new.drop(0)
            rescue NoMethodError => e
              puts e.class
            end

            array = [19, $single]
            class << array
              def each
                raise 'Array-owned drop called each'
              end
            end
            puts array.drop(1)[0].equal?($single), array.drop(9223372036854775807).length
            pairs = {alpha: 19, beta: $single}.drop(1)
            puts pairs.class, pairs.length, pairs[0][0], pairs[0][1].equal?($single)
            """, "e2cbb1fedabbf133d468567e0229a93a78c089e39a90137d6ed88c9d0fa6291f"),
        ("retained", """
            class RetainingDrop
              include Enumerable
              def each
                $later = ->(entry) { yield entry }
                entries = [1, 2]
                begin
                  entries.each do |entry|
                    puts((yield entry).nil?)
                    entries << 3 if entry == 2
                  end
                ensure
                  puts 'ensure', (yield 4).nil?
                end
                :ignored
              end
            end

            class FailingDrop
              include Enumerable
              def each
                begin
                  yield 7
                  raise 'source failure'
                ensure
                  puts 'failure ensure', (yield 8).nil?
                end
              end
            end

            source = RetainingDrop.new
            all = source.drop(0)
            puts all
            result = source.drop(6)
            puts result.equal?(all), result.length
            puts $later.call(5).nil?, result.length
            puts $later.call(6).nil?, result.length
            result << 40
            puts $later.call(7).nil?, $later.call(8).nil?, result, all
            begin
              FailingDrop.new.drop(9223372036854775807)
            rescue RuntimeError => e
              puts e.message
            end
            """, "af302dfc2509ab1c7b7a618790c59b4f05b2abc471be2b44a26f1f91c9c6fd37"),
    ];
}
