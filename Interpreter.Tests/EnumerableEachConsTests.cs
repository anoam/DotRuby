using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableEachConsTests
{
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
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("windows", """
            class ConsEntries
              include Enumerable
              def each
                puts 'each'
                puts (yield).nil?
                puts yield $entry, 9
                puts yield **{}
                puts yield **$keywords
                puts yield $entry
                :ignored
              end
              private :each
            end

            $entry = [11, 12]
            $keywords = {k: $entry}
            source = ConsEntries.new
            seen = []
            returned = source.each_cons(2) do |window|
              seen << window
              :window
            end
            puts returned.equal?(source), seen.length
            puts seen[0][0].nil?, seen[0][1][0].equal?($entry), seen[0][1][1]
            puts seen[1][0].equal?(seen[0][1]), seen[1][1].nil?, seen[2][0].nil?
            puts seen[2][1][:k].equal?($entry), seen[2][1].equal?($keywords)
            puts seen[3][0].equal?(seen[2][1]), seen[3][1].equal?($entry)

            array = [1, 2, 3, 4]
            seen = []
            puts array.each_cons(3) { |a, b| seen << [a, b] }.equal?(array)
            puts seen == [[1, 2], [2, 3]]
            seen = []
            array.each_cons(1) { |window| seen << window }
            puts seen == [[1], [2], [3], [4]]
            hash = {a: 1, b: 2, c: 3}
            seen = []
            puts hash.each_cons(2) { |window| seen << window }.equal?(hash)
            puts seen == [[[:a, 1], [:b, 2]], [[:b, 2], [:c, 3]]]
            """, """
            each
            true
            window
            window
            window
            window
            true
            4
            true
            true
            9
            true
            true
            true
            true
            false
            true
            true
            true
            true
            true
            true
            true
            """ + "\n"),
        ("size_hint", """
            class ConsHint
              include Enumerable
              def size
                puts 'size'
                $hint
              end
              def each
                puts 'each'
                yield 1
                yield 2
                yield 3
              end
              private :size
              private :each
            end

            source = ConsHint.new
            [0, 2, 3, -1, 2.0, 4611686018427387904, nil].each do |hint|
              $hint = hint
              seen = []
              puts source.each_cons(3) { |window| seen << window }.equal?(source)
              puts seen.length
            end

            $hint = 0
            puts source.each_cons(1152921504606846976) { |window| raise 'unexpected window' }.equal?(source)
            $hint = -1
            deferred = source.each_cons(1152921504606846976)
            puts deferred.size
            begin
              deferred.each { |window| raise 'unexpected window' }
            rescue ArgumentError => error
              puts error.message
            end

            class ConsHintHook
              include Enumerable
              def respond_to?(name, priv)
                puts name, priv
                if $install_size
                  $install_size = false
                  class << self
                    def size
                      puts 'late size'
                      1
                    end
                    private :size
                  end
                  true
                else
                  false
                end
              end
              def each
                puts 'hook each'
                yield 4
                yield 5
              end
              private :each
            end

            source = ConsHintHook.new
            $install_size = true
            puts source.each_cons(2) { |window| puts window }.equal?(source)
            puts source.each_cons(2).size.nil?
            source.each_cons(2) { |window| puts window }
            """, """
            size
            true
            0
            size
            true
            0
            size
            each
            true
            1
            size
            each
            true
            1
            size
            each
            true
            1
            size
            each
            true
            1
            size
            each
            true
            1
            size
            true
            size
            0
            size
            array size too big
            size
            true
            late size
            true
            size
            true
            true
            size
            true
            hook each
            4
            5
            """ + "\n"),
        ("numeric", """
            class ConsCount
              def to_int
                puts 'count'
                $count
              end
              private :to_int
            end

            class ConsNumeric
              include Enumerable
              def size
                puts 'size'
                $size
              end
              def each
                puts 'each'
                yield 10
                yield 11
                yield 12
              end
              private :size
              private :each
            end

            source = ConsNumeric.new
            count = ConsCount.new
            $count = 0
            begin
              source.each_cons(count)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.each_cons
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.each_cons(9223372036854775808)
            rescue RangeError => error
              puts error.message
            end

            $count = 3
            deferred = source.each_cons(count)
            puts deferred.class, deferred.each.equal?(deferred)
            copy = deferred.each(4)
            puts copy.size.nil?
            begin
              copy.each { |window| raise 'unexpected window' }
            rescue ArgumentError => error
              puts error.message
            end
            class Float
              def infinite?
                raise 'unexpected infinite?'
              end
            end
            [nil, -7, 9223372036854775811, 2.5, 1.5, 1.0 / 0.0, -1.0 / 0.0].each do |size|
              $size = size
              value = deferred.size
              puts(value.nil? ? 'nil' : value)
            end
            $size = 0.0 / 0.0
            begin
              deferred.size
            rescue ArgumentError => error
              puts error.message
            end
            $count = -1
            begin
              deferred.size
            rescue ArgumentError => error
              puts error.message
            end

            class ConsAdjustment
              def +(offset)
                puts 'plus', offset
                self
              end
              def <=>(zero)
                puts 'compare', zero
                ConsComparison.new
              end
              private :+
              private :<=>
            end
            class ConsComparison
              def >(zero)
                puts 'positive', zero
                $positive
              end
              def <(zero)
                puts 'negative', zero
                true
              end
              private :>
              private :<
            end

            $count = 4
            $size = ConsAdjustment.new
            $positive = true
            puts deferred.size.equal?($size)
            $positive = false
            puts deferred.size

            class Integer
              def +(offset)
                raise 'Integer addition must be native'
              end
              def <=>(zero)
                puts 'integer compare', self, zero
                -1
              end
            end
            $size = 12
            puts deferred.size
            $size = 9223372036854775811
            puts deferred.size

            $original_count = count
            class << source
              def each_cons(value)
                puts 'replacement', value.equal?($original_count)
                yield 88
                :replacement_return
              end
              private :each_cons
            end
            puts deferred.each { |window| puts window }
            puts source.respond_to?(:each_cons)
            """, """
            count
            invalid size
            wrong number of arguments (given 0, expected 1)
            bignum too big to convert into `long'
            count
            Enumerator
            true
            true
            wrong number of arguments (given 2, expected 1)
            count
            size
            nil
            count
            size
            0
            count
            size
            9223372036854775809
            count
            size
            0.5
            count
            size
            0
            count
            size
            Infinity
            count
            size
            0
            count
            size
            comparison of Float with 0 failed
            count
            invalid size
            count
            size
            plus
            -3
            compare
            0
            positive
            0
            true
            count
            size
            plus
            -3
            compare
            0
            positive
            0
            negative
            0
            0
            count
            size
            integer compare
            9
            0
            0
            count
            size
            integer compare
            9223372036854775808
            0
            0
            replacement
            true
            88
            replacement_return
            false
            """ + "\n"),
        ("control", """
            class ConsRetained
              include Enumerable
              def each
                $continue_cons = ->(entry) { yield entry }
                puts 'each start'
                puts (yield 1).nil?
                puts 'each end'
              ensure
                puts 'each ensure'
              end
              private :each
            end

            source = ConsRetained.new
            kept = []
            puts source.each_cons(2) { |window| kept << window; :window }.equal?(source)
            puts kept.length
            puts $continue_cons.call(2), $continue_cons.call(3)
            puts kept == [[1, 2], [2, 3]], kept[0].equal?(kept[1])
            kept[0].clear
            puts $continue_cons.call(4)
            puts kept == [[], [2, 3], [3, 4]]

            source.each_cons(2) do |a, b|
              puts a, b
              :destructured
            end
            puts $continue_cons.call(2), $continue_cons.call(3)

            class ConsControl
              include Enumerable
              def each
                puts 'control start'
                puts(yield 1)
                puts(yield 2)
                puts(yield 3)
                puts 'control end'
              ensure
                puts 'control ensure'
              end
            end

            source = ConsControl.new
            puts source.each_cons(2) { break :broke }
            def cons_return(source)
              source.each_cons(2) { return :returned }
              :unexpected
            end
            puts cons_return(source)
            begin
              source.each_cons(2) { raise 'window error' }
            rescue RuntimeError => error
              puts error.message
            end

            again = false
            source.each_cons(2) do |a, b|
              puts a, b
              unless again
                again = true
                redo
              end
              next :next_result
            end
            """, """
            each start
            true
            each end
            each ensure
            true
            0
            window
            window
            true
            false
            window
            true
            each start
            true
            each end
            each ensure
            1
            2
            2
            3
            destructured
            destructured
            control start

            control ensure
            broke
            control start

            control ensure
            returned
            control start

            control ensure
            window error
            control start

            1
            2
            1
            2
            next_result
            2
            3
            next_result
            control end
            control ensure
            """ + "\n"),
        ("storage", """
            class ConsLarge
              include Enumerable
              def each
                86.times do |index|
                  yield index
                end
              end
            end

            seen = []
            kept = []
            source = ConsLarge.new
            returned = source.each_cons(80) do |window|
              seen << [window[0], window[79], window.length]
              kept << window
              window[0] = :changed
              window << :appended
            end
            puts returned.equal?(source)
            puts seen == [[0, 79, 80], [1, 80, 80], [2, 81, 80], [3, 82, 80], [4, 83, 80], [5, 84, 80], [6, 85, 80]]
            puts kept[0].equal?(kept[1]), kept[0][0], kept[0][1], kept[0][80], kept[1][1]
            kept[1].clear
            puts kept[0].length, kept[1].length, kept[6][79]

            seen = []
            source.each_cons(80) { |a, b| seen << [a, b] }
            puts seen == [[0, 1], [1, 2], [2, 3], [3, 4], [4, 5], [5, 6], [6, 7]]
            """, """
            true
            true
            false
            changed
            1
            appended
            2
            81
            0
            85
            true
            """ + "\n"),
        ("keyword_replay", """
            class Hash
              def to_int
                puts 'hash conversion', self[:k]
                self[:k]
              end
              private :to_int
            end

            class ConsKeywordSource
              include Enumerable
              def size
                4
              end
            end

            source = ConsKeywordSource.new
            keyword = source.each_cons(k: 2)
            positional = source.each_cons({k: 2})
            puts keyword.size, positional.size
            begin
              source.each_cons(**{})
            rescue ArgumentError => error
              puts error.message
            end

            class << source
              def each_cons(k:)
                yield k
                :replayed
              end
              private :each_cons
            end
            puts keyword.each { |value| puts value }
            begin
              positional.each { |value| raise 'unexpected window' }
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            hash conversion
            2
            hash conversion
            2
            hash conversion
            2
            hash conversion
            2
            3
            3
            wrong number of arguments (given 0, expected 1)
            2
            replayed
            wrong number of arguments (given 1, expected 0; required keyword: k)
            """ + "\n"),
    ];
}
