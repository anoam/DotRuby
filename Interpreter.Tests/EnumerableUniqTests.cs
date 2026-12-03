using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableUniqTests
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
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllocatesForTheUniqueCountAndPacksMultiValueEntries(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, json, """
            class UniqSizes
              include Enumerable
              def each
                $count.times do |index|
                  yield index, 2, 3, 4
                  yield index, 5
                end
              end
            end
            source = UniqSizes.new
            $source = source
            """);

        var sizes = new (int Count, int Embed, int Capacity)[]
        {
            (0, 3, 3), (3, 3, 3), (4, 8, 8), (8, 8, 8), (9, 18, 18), (18, 18, 18),
            (19, 38, 38), (38, 38, 38), (39, 78, 78), (78, 78, 78), (79, 3, 79)
        };
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Members)!.GetValue(runtime)!;
        foreach (var (count, embed, capacity) in sizes)
        {
            Run(runtime, json, $"$count = {count}; $result = $source.uniq {{ |index| index }}; $first = $result[0]");
            CheckSize(globals["$result"]!, count, embed, capacity);
            if (count > 0)
                CheckSize(globals["$first"]!, 4, 8, 8);
        }
    }

    private static void CheckSize(object value, int count, int embed, int capacity)
    {
        var array = value.GetType().GetProperty("Reference")!.GetValue(value)!;
        var type = array.GetType();
        Assert.Equal(count, type.GetProperty("Count", Members)!.GetValue(array));
        Assert.Equal(embed, type.GetField("nativeEmbedCapacity", Members)!.GetValue(array));
        Assert.Equal(capacity, type.GetField("nativeCapacity", Members)!.GetValue(array));
    }

    private static void Run(RubyInterpreter runtime, bool json, string source)
    {
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("packing", """
            class UniqPacking
              include Enumerable
              def each
                puts((yield).nil?)
                puts((yield nil).nil?)
                puts((yield **{}).nil?)
                puts((yield :empty_tail, **{}).nil?)
                puts((yield :head, $payload, 8, 9).nil?)
                puts((yield :head, :discarded).nil?)
                puts((yield $payload).nil?)
                puts((yield **$keywords).nil?)
                puts((yield $empty).nil?)
                :ignored
              end
              private :each
            end

            def observe_uniq_argument(value = :absent, k: :default)
              puts value.class, k
            end

            $payload = [:original]
            $keywords = {k: $payload}
            $empty = {}
            result = UniqPacking.new.uniq do |head|
              puts head.class
              observe_uniq_argument(head)
              head
            end
            puts result.class, result.length
            puts result[0].nil?, result[1]
            puts result[2].length, result[2][0], result[2][1].equal?($payload), result[2][2], result[2][3]
            puts result[3].equal?($payload)
            puts result[4].equal?($keywords), result[4][:k].equal?($payload), result[5].equal?($empty)
            """, """
            NilClass
            NilClass
            default
            true
            NilClass
            NilClass
            default
            true
            NilClass
            NilClass
            default
            true
            Symbol
            Symbol
            default
            true
            Symbol
            Symbol
            default
            true
            Symbol
            Symbol
            default
            true
            Array
            Array
            default
            true
            Hash
            Hash
            default
            true
            Hash
            Hash
            default
            true
            Array
            6
            true
            empty_tail
            4
            head
            true
            8
            9
            true
            false
            true
            true
            """ + "\n"),
        ("first", """
            class UniqFirst
              include Enumerable
              def each
                yield
                yield nil
                yield **{}
                yield false
                yield $first
                yield $second
                yield $object
                yield $object
                yield 4611686018427387904
                yield(4611686018427387903 + 1)
                yield :last
                yield :last
                :ignored
              end
            end

            $first = 'same'
            $second = 'same'.b
            $object = [:item]
            result = UniqFirst.new.uniq
            puts result.class, result.length, result[0].nil?, result[1].equal?(false)
            puts result[2].equal?($first), result[2].equal?($second), result[3].equal?($object)
            puts result[4], result[5]
            result[2] << '!'
            puts $first, $second
            """, """
            Array
            6
            true
            true
            true
            false
            true
            4611686018427387904
            last
            same!
            same
            """ + "\n"),
        ("string_keys", """
            class UniqStringKeys
              include Enumerable
              def each
                yield :first, $key
                $key << '!'
                yield :duplicate, $query
                8.times do |index|
                  yield index, index
                end
                yield :after_rehash, $grown_query
                :ignored
              end
            end

            $key = 'match'
            $query = 'match'
            $grown_query = 'match!'
            class << $query
              def eql?(stored)
                puts 'old hash lookup', stored, stored.equal?($key)
                true
              end
              private :eql?
            end
            class << $grown_query
              def eql?(stored)
                puts 'live hash lookup', stored, stored.equal?($key)
                true
              end
              private :eql?
            end

            result = UniqStringKeys.new.uniq do |value, key|
              puts 'block', value
              key
            end
            puts result.length, result[0][0], result[0][1].equal?($key)
            puts result[1][0], result[8][0], result[9].nil?
            """, """
            block
            first
            block
            duplicate
            old hash lookup
            match!
            true
            block
            0
            block
            1
            block
            2
            block
            3
            block
            4
            block
            5
            block
            6
            block
            7
            block
            after_rehash
            live hash lookup
            match!
            true
            9
            first
            true
            0
            7
            true
            """ + "\n"),
        ("retained", """
            class UniqRetained
              include Enumerable
              def each
                $late_uniq = ->(label, key) { yield label, key }
                puts 'initial callback', (yield :initial, $anchor).nil?
                if $fail_uniq
                  raise 'each failed'
                end
                :ignored
              end
            end

            $anchor = 'lookup'
            $replacement = 'lookup'
            $query = 'lookup'
            class << $query
              def eql?(stored)
                puts 'comparison', stored.equal?($anchor), stored.equal?($replacement)
                true
              end
              private :eql?
            end

            source = UniqRetained.new
            result = source.uniq do |label, key|
              puts 'key block', label
              key
            end
            successful = $late_uniq
            puts 'after success', successful.call(:insert_later, $replacement).nil?
            puts 'late duplicate', successful.call(:duplicate_later, $query).nil?
            puts result.length, result[0][0], result[0][1].equal?($anchor)

            $fail_uniq = true
            begin
              source.uniq do |label, key|
                puts 'failed block', label
                key
              end
            rescue RuntimeError => error
              puts error.message
            end
            puts 'after failure', $late_uniq.call(:after_failure, $query).nil?
            puts result.length, result[0][0]
            """, """
            key block
            initial
            initial callback
            true
            key block
            insert_later
            after success
            true
            key block
            duplicate_later
            comparison
            false
            true
            late duplicate
            true
            1
            initial
            true
            failed block
            initial
            initial callback
            true
            each failed
            failed block
            after_failure
            comparison
            true
            false
            after failure
            true
            1
            initial
            """ + "\n"),
        ("dispatch", """
            class UniqDispatch
              include Enumerable
              def each
                puts 'original each'
                begin
                  yield :first
                  yield :second
                ensure
                  puts 'each ensure'
                end
                :ignored
              end
              private :each
              def to_a
                raise 'uniq called to_a'
              end
              def size
                raise 'uniq called size'
              end
            end

            class UniqMissingEach
              include Enumerable
              def method_missing(name, *arguments)
                puts 'missing each', name, arguments.length
                yield :fallback
                yield :fallback
              end
              private :method_missing
            end

            class UniqEmpty
              include Enumerable
              def each
                :ignored
              end
            end

            source = UniqDispatch.new
            begin
              source.uniq(nil) { raise 'unexpected block' }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.uniq(extra: true)
            rescue ArgumentError => error
              puts error.message
            end
            puts source.uniq(**{}) { |item| break item }
            puts source.uniq { |item| next :same }

            class << source
              def each
                puts 'current each'
                yield :replacement
              end
              private :each
            end
            puts source.uniq
            puts UniqMissingEach.new.uniq
            empty = UniqEmpty.new
            result = empty.uniq { raise 'empty invoked the block' }
            puts result.class, result.size, result.equal?(empty.uniq)
            """, """
            wrong number of arguments (given 1, expected 0)
            wrong number of arguments (given 1, expected 0)
            original each
            each ensure
            first
            original each
            each ensure
            first
            current each
            replacement
            missing each
            each
            0
            fallback
            Array
            0
            false
            """ + "\n"),
        ("reentrant", """
            class UniqRepresentationSource
              include Enumerable

              def callback
                @callback
              end

              def each
                @callback = ->(value) { yield value }
                yield :first_value
                yield :query_value
                puts :unexpected_each_exit
              ensure
                puts :each_ensure
              end
              private :each
            end

            source = UniqRepresentationSource.new
            stored = "memo"
            probe = "memo"
            class << probe
              def configure(source)
                @source = source
              end

              def eql?(stored)
                puts :before_nested_insertions
                @source.callback.call(:a)
                @source.callback.call(:b)
                @source.callback.call(:c)
                @source.callback.call(:d)
                @source.callback.call(:e)
                @source.callback.call(:f)
                @source.callback.call(:g)
                @source.callback.call(:h)
                puts :after_nested_insertions
                true
              end
              private :eql?
            end
            probe.configure(source)
            begin
              values = source.uniq do |entry|
                if entry == :first_value
                  stored
                elsif entry == :query_value
                  probe
                else
                  entry
                end
              end
              puts :result, values
            rescue RuntimeError => error
              puts :comparison_error, error.message
            rescue NoMethodError => error
              puts error.class.name
            end
            """, """
            before_nested_insertions
            after_nested_insertions
            each_ensure
            comparison_error
            hash representation was changed during iteration
            """ + "\n"),
    ];
}
