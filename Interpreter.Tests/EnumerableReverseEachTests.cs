using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableReverseEachTests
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
        ("packing", """
            class ReverseEntries
              include Enumerable

              def to_a(*args)
                raise 'dispatched to_a'
              end

              def entries(*args)
                raise 'dispatched entries'
              end

              def each
                puts 'each start'
                puts((yield).nil?)
                puts((yield **$empty).nil?)
                puts((yield $single, **$empty).nil?)
                puts((yield $empty).nil?)
                puts((yield **$keyword).nil?)
                puts((yield 7, **$keyword).nil?)
                puts((yield $single, 9).nil?)
                puts((yield $single, 9).nil?)
                puts 'each end'
                :source_return
              end

              private :each
            end

            $empty = {}
            $single = [11, 12]
            $keyword = {k: $single}
            source = ReverseEntries.new
            seen = []
            puts source.reverse_each { |entry| seen << entry; :block_return }.equal?(source)
            puts seen.length, seen[0].length, seen[0][0].equal?($single), seen[0][1]
            puts seen[1][0].equal?($single), seen[0].equal?(seen[1])
            puts seen[2][0], seen[2][1][:k].equal?($single), seen[2][1].equal?($keyword)
            puts seen[3][:k].equal?($single), seen[3].equal?($keyword), seen[4].equal?($empty)
            puts seen[5].equal?($single), seen[6].nil?, seen[7].nil?

            def reverse_positional(value=:missing, k: :default)
              puts value.class, k
            end
            reverse_positional(seen[3])

            class ReverseEmpty
              include Enumerable
              def each
                :empty
              end
            end
            empty = ReverseEmpty.new
            puts empty.reverse_each { raise 'unexpected empty yield' }.equal?(empty)

            class ReverseSingleNil
              include Enumerable
              def each
                yield
                yield **{}
              end
            end
            ReverseSingleNil.new.reverse_each { |entry| puts entry.nil? }
            """, """
            each start
            true
            true
            true
            true
            true
            true
            true
            true
            each end
            true
            8
            2
            true
            9
            true
            false
            7
            true
            false
            true
            false
            true
            true
            true
            true
            Hash
            default
            true
            true
            true

            """),
        ("input_keywords", """
            class ReverseKeywordInput
              include Enumerable

              def each(token, *pos, k: :default, **kw)
                puts token, pos.length, pos[0].equal?($positional), pos[0].equal?($empty)
                puts k, kw.length, kw[:payload].equal?($payload)
                yield token
                yield k
              end

              private :each
            end

            $positional = {k: :positional}
            $empty = {}
            $payload = [27]
            $keyword = {k: :keyword, payload: $payload}
            source = ReverseKeywordInput.new
            puts source.reverse_each(:ordinary, $positional) { |entry| puts entry }.equal?(source)
            puts source.reverse_each(:empty_splat, **$empty) { |entry| puts entry }.equal?(source)
            puts source.reverse_each(:explicit_empty, $empty) { |entry| puts entry }.equal?(source)
            puts source.reverse_each(:nonempty_splat, $positional, **$keyword) { |entry| puts entry }.equal?(source)

            class ReversePositionalInput
              include Enumerable

              def each(*args)
                puts args.length, args[0].equal?($keyword), args[0].equal?($empty)
                if args[0]
                  puts args[0][:payload].equal?($payload)
                  args[0][:k] = :changed
                end
                yield :from_positional_each
              end
            end
            source = ReversePositionalInput.new
            source.reverse_each(**$empty) { |entry| puts entry }
            source.reverse_each(**$keyword) { |entry| puts entry }
            puts $keyword[:k]
            source.reverse_each($empty) { |entry| puts entry }
            puts $empty[:k]

            class ReverseMissingEach
              include Enumerable

              def method_missing(name, *args, k: :default)
                puts name, args.length, k
                yield 31
                yield 37
              end

              private :method_missing
            end
            puts ReverseMissingEach.new.reverse_each(29, k: 23) { |entry| puts entry }.class
            """, """
            ordinary
            1
            true
            false
            default
            0
            false
            default
            ordinary
            true
            empty_splat
            0
            false
            false
            default
            0
            false
            default
            empty_splat
            true
            explicit_empty
            1
            false
            true
            default
            0
            false
            default
            explicit_empty
            true
            nonempty_splat
            1
            true
            false
            keyword
            1
            true
            keyword
            nonempty_splat
            true
            0
            false
            false
            from_positional_each
            1
            false
            false
            true
            from_positional_each
            keyword
            1
            false
            true
            false
            from_positional_each
            changed
            each
            1
            23
            37
            31
            ReverseMissingEach

            """),
        ("replay", """
            class ReverseReplay
              include Enumerable

              def each(*args, k: :default)
                puts 'original each', args.length, k
                yield 12
                yield 19
              end
            end

            source = ReverseReplay.new
            $memo = {memo: 31}
            $empty = {}
            ordinary = source.reverse_each($memo)
            empty_splat = source.reverse_each($memo, **$empty)
            explicit_empty = source.reverse_each($empty)
            nonempty_splat = source.reverse_each(k: 37)
            only_empty_splat = source.reverse_each(**$empty)
            puts ordinary.class, ordinary.each.equal?(ordinary), ordinary.size.nil?
            puts nonempty_splat.each { |value| puts value }.equal?(source)
            puts ordinary.to_a

            class ReverseReplay
              def size
                puts 'size without arguments'
                41
              end

              private :size

              def reverse_each(*pos, k: :default, **kw)
                puts 'replacement', pos.length, pos[0].equal?($memo), pos[0].equal?($empty), pos[1]
                puts k, kw.length
                yield 43
                :replacement_return
              end

              private :reverse_each
            end

            puts ordinary.size, empty_splat.size, nonempty_splat.size
            [ordinary, empty_splat, explicit_empty, nonempty_splat, only_empty_splat].each do |enumerator|
              puts enumerator.each { |value| puts value }
            end
            copy = empty_splat.each(:extra)
            puts copy.size.nil?, copy.each.equal?(copy), copy.each { |value| puts value }
            copy = only_empty_splat.each(:extra)
            puts copy.size.nil?, copy.each { |value| puts value }
            puts empty_splat.size

            class ReverseReplay
              def size
                47
              end

              private :size
            end
            puts nonempty_splat.size
            """, """
            Enumerator
            true
            true
            original each
            0
            37
            19
            12
            true
            original each
            1
            default
            19
            12
            size without arguments
            size without arguments
            size without arguments
            41
            41
            41
            replacement
            1
            true
            false

            default
            0
            43
            replacement_return
            replacement
            1
            true
            false

            default
            0
            43
            replacement_return
            replacement
            1
            false
            true

            default
            0
            43
            replacement_return
            replacement
            0
            false
            false

            37
            0
            43
            replacement_return
            replacement
            0
            false
            false

            default
            0
            43
            replacement_return
            replacement
            2
            true
            false
            extra
            default
            0
            43
            true
            true
            replacement_return
            replacement
            1
            false
            false

            default
            0
            43
            true
            replacement_return
            size without arguments
            41
            47

            """),
        ("control_owners", """
            class ReverseRetained
              include Enumerable

              def each
                $retained = Hash.new { |hash, key| yield key }
                begin
                  yield 1
                  yield 2
                  yield 3
                ensure
                  puts 'each ensure'
                end
              end
            end

            source = ReverseRetained.new
            seen = []
            puts source.reverse_each { |entry|
              seen << entry
              puts $retained[99].nil? if entry == 3
              :ignored
            }.equal?(source)
            puts seen.length, seen
            puts $retained[101].nil?
            puts source.reverse_each { |entry|
              begin
                break :stopped if entry == 2
                puts entry
              ensure
                puts 'block ensure'
              end
            }
            def reverse_return(source)
              source.reverse_each { |entry| return :returned if entry == 2 }
            end
            puts reverse_return(source)
            class ReverseFailedCollection
              include Enumerable
              def each
                yield 1
                raise 'each failure'
              end
            end
            begin
              ReverseFailedCollection.new.reverse_each { raise 'unexpected block' }
            rescue RuntimeError => failure
              puts failure.message
            end

            array = [1, 2]
            class << array
              def each
                raise 'Array should use direct indexing'
              end
            end
            puts array.reverse_each { |entry| puts entry }.equal?(array)
            puts array.reverse_each.size
            begin
              array.reverse_each(k: 1) { raise 'unexpected Array block' }
            rescue ArgumentError
              puts 'Array arity'
            end

            hash = {left: 5, right: 7}
            class << hash
              def each
                yield :replacement, 11
                yield :last, 13
              end
            end
            puts hash.reverse_each { |key, value| puts key, value }.equal?(hash)

            class Array
              def reverse_each
                raise 'dispatched Array reverse_each'
              end
            end
            puts source.reverse_each { |entry| puts entry }.equal?(source)
            """, """
            each ensure
            true
            true
            3
            3
            2
            1
            true
            each ensure
            3
            block ensure
            block ensure
            stopped
            each ensure
            returned
            each failure
            2
            1
            true
            2
            Array arity
            last
            13
            replacement
            11
            true
            each ensure
            3
            2
            1
            true

            """),
    ];
}
