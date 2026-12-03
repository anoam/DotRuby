using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableCompactTests
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var (name, source, expected) in Fixtures)
            yield return [name, source, expected, json, optimize];
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, json, source);
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AppendsInNativeSlotsAndKeepsTheReturnedArrayLive(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, json, """
            class CompactGrowing
              include Enumerable
              def each
                $late = ->(entry) { yield entry }
                yield nil
                if $keep
                  yield nil, $payload, 3, 4
                  3.times do |index|
                    yield index
                  end
                end
              end
            end

            $payload = ['kept']
            receiver = CompactGrowing.new
            $empty_result = receiver.compact
            $keep = true
            $result = receiver.compact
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
        Assert.Same(Reference(globals["$payload"]!), Reference(Slot(tuple, 1)));

        Run(runtime, json, """
            $late.call(nil)
            17.times do |index|
              $late.call(index)
            end
            """);

        Assert.Same(result, Reference(globals["$result"]!));
        Assert.Same(tuple, Reference(Slot(result, 0)));
        Assert.Equal(21, Count(result));
        Assert.Equal(37, NativeSize(result, "nativeCapacity"));
        Assert.Equal(0, Count(empty));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenRetainedResultChecksMutabilityOnlyForKeptEntries(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, json, FrozenSetup);
        var result = Reference(Globals(runtime)["$result"]!);
        result.GetType().GetProperty("IsFrozen", Members)!.SetValue(result, true);

        Run(runtime, json, FrozenProbe);

        Assert.Equal("true\ntrue\nFrozenError\n1\n1\n", output.ToString());
        Assert.Equal(1, Count(result));
        Assert.Equal(3, NativeSize(result, "nativeCapacity"));
    }

    private static void Run(RubyInterpreter runtime, bool json, string source)
    {
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
    }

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

    private const string FrozenSetup = """
        class CompactFrozen
          include Enumerable
          def each
            $late = ->(value) { yield value }
            $late_empty = -> { yield **{} }
            yield 1
          end
        end

        $result = CompactFrozen.new.compact
        """;

    private const string FrozenProbe = """
        puts $late.call(nil).nil?
        puts $late_empty.call.nil?
        begin
          $late.call(false)
        rescue FrozenError => error
          puts error.class
        end
        puts $result.length, $result[0]
        """;

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("entries", """
            class CompactPretender
              def nil?
                raise 'compact sent nil?'
              end
              def ==(other)
                raise 'compact sent =='
              end
              def eql?(other)
                raise 'compact sent eql?'
              end
            end

            class CompactEntries
              include Enumerable
              def each
                puts((yield).nil?)
                puts((yield nil).nil?)
                puts((yield **{}).nil?)
                puts((yield $single, **{}).nil?)
                puts((yield false).nil?)
                puts((yield nil, $single, 3, 4).nil?)
                puts((yield nil, $single, 3, 4).nil?)
                puts((yield **$keywords).nil?)
                puts((yield $empty).nil?)
                puts((yield $pretender).nil?)
                puts((yield $single, $empty).nil?)
                puts((yield 0).nil?)
                :ignored
              end
              private :each
              def to_a
                raise 'compact sent to_a'
              end
              def entries
                raise 'compact sent entries'
              end
            end

            $single = [20]
            $keywords = {item: $single}
            $empty = {}
            $pretender = CompactPretender.new
            result = CompactEntries.new.compact { raise 'compact called the supplied block' }
            puts result.class, result.length
            puts result[0].equal?($single), result[1].equal?(false)
            puts result[2].length, result[2][0].nil?, result[2][1].equal?($single)
            puts result[2].equal?(result[3])
            puts result[4].equal?($keywords), result[4][:item].equal?($single)
            puts result[5].equal?($empty), result[6].equal?($pretender)
            puts result[7][0].equal?($single), result[7][1].equal?($empty), result[8]
            """, """
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            Array
            9
            true
            true
            4
            true
            true
            false
            false
            true
            true
            true
            true
            true
            0

            """),
        ("dispatch", """
            class CompactDispatch
              include Enumerable
              def each
                puts 'original each'
                begin
                  yield 12
                ensure
                  puts 'each ensure', (yield 13).nil?
                end
                :ignored
              end
              private :each
            end

            class CompactMissingEach
              include Enumerable
              def method_missing(name, *args)
                puts 'method missing', name, args.length
                yield nil
                yield :fallback
              end
              private :method_missing
            end

            class CompactWithoutEach
              include Enumerable
            end

            source = CompactDispatch.new
            begin
              source.compact(nil) { raise 'unexpected block' }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.compact(unused: 9)
            rescue ArgumentError => error
              puts error.message
            end
            puts source.compact(**{})

            class << source
              def each
                puts 'replacement each'
                yield 15
              end
              private :each
            end
            puts source.compact { raise 'unexpected block' }
            puts CompactMissingEach.new.compact
            begin
              CompactWithoutEach.new.compact
            rescue NoMethodError => error
              puts error.class
            end
            """, """
            wrong number of arguments (given 1, expected 0)
            wrong number of arguments (given 1, expected 0)
            original each
            each ensure
            true
            12
            13
            replacement each
            15
            method missing
            each
            0
            fallback
            NoMethodError

            """),
        ("retained", """
            class CompactRetaining
              include Enumerable
              def each
                $late = ->(value) { yield value }
                $late_empty = -> { yield }
                $late_tuple = ->(value) { yield nil, value }
                puts 'initial callback nil', (yield :start).nil?
                :ignored
              end
            end

            source = CompactRetaining.new
            result = source.compact
            saved = $late
            puts 'fresh result', result.class, result.length
            result << :caller
            puts 'late nil callback', $late.call(nil).nil?
            puts 'late empty callback', $late_empty.call.nil?
            puts 'late kept callback', $late.call(false).nil?
            puts 'late tuple callback', $late_tuple.call(:entry).nil?
            puts result.length, result[0], result[1], result[2]
            puts result[3].class, result[3][0].nil?, result[3][1]
            result.pop
            puts 'after pop', result.length
            another = source.compact
            puts another.equal?(result), another.length
            puts 'saved callback', saved.call(:old).nil?
            puts result.length, result[3], another.length
            """, """
            initial callback nil
            true
            fresh result
            Array
            1
            late nil callback
            true
            late empty callback
            true
            late kept callback
            true
            late tuple callback
            true
            4
            start
            caller
            false
            Array
            true
            entry
            after pop
            3
            initial callback nil
            true
            false
            1
            saved callback
            true
            4
            old
            1

            """),
        ("owners", """
            payload = [10]
            array = [nil, false, payload]
            class << array
              def each
                raise 'Array-owned compact called each'
              end
            end
            array_result = array.compact { raise 'Array-owned compact called the supplied block' }
            puts array_result.class, array_result.equal?(array), array_result.length, array_result[0].equal?(false)
            puts array_result[1].equal?(payload), array.length

            hash = {empty: nil, falsey: false, value: payload}
            class << hash
              def each
                raise 'Hash-owned compact called each'
              end
            end
            hash_result = hash.compact { raise 'Hash-owned compact called the supplied block' }
            puts hash_result.class, hash_result.equal?(hash), hash_result.size, hash_result[:falsey].equal?(false)
            puts hash_result[:value].equal?(payload), hash.size
            """, """
            Array
            false
            2
            true
            true
            3
            Hash
            false
            2
            true
            true
            3

            """),
        ("exception", """
            class CompactExceptional
              include Enumerable
              def each
                $after_exception = ->(value) { yield value }
                begin
                  puts 'before failure', (yield :entry).nil?
                  raise 'each failed'
                ensure
                  puts 'ensure', (yield nil).nil?
                end
              end
            end

            begin
              CompactExceptional.new.compact
            rescue RuntimeError => error
              puts error.message
            end
            puts 'after failure', $after_exception.call(nil).nil?, $after_exception.call(false).nil?
            """, """
            before failure
            true
            ensure
            true
            each failed
            after failure
            true
            true

            """),
    ];
}
