using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerHashKeyTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("Private equality and identity", """
            $stored_key = (1 << 100) + 11
            $query_key = (1 << 100) + 11
            $key_calls = []
            $match_key = false

            class Integer
              def hash
                raise "called Integer#hash"
              end

              def eql?(other)
                if equal?($query_key) && other.equal?($stored_key)
                  $key_calls << :query
                  raise "comparison failed" if $match_key == :error
                  $match_key
                elsif equal?($stored_key) && other.equal?($query_key)
                  $key_calls << :stored
                  false
                else
                  super
                end
              end
              private :eql?
            end

            h = {$stored_key => :first, :tail => :tail}
            h.default = :missing
            puts [h[$stored_key], h[$query_key], h.key?($query_key), h.fetch($query_key) { :absent }, $key_calls].inspect
            $key_calls.clear
            $match_key = :error
            begin
              h[$query_key] = :unexpected
            rescue RuntimeError => e
              puts [e.message, h.values, $key_calls].inspect
            end
            $key_calls.clear
            $match_key = :truthy
            h[$query_key] = :updated
            puts [h.keys.first.equal?($stored_key), h.values, h.delete($query_key), h[$stored_key], $key_calls].inspect

            s = {a: 1, b: 2, c: 3, d: 4, e: 5, f: 6, g: 7, h: 8, i: 9}
            s[$stored_key] = :old
            $key_calls.clear
            $match_key = false
            pair = s.assoc($query_key)
            puts [pair.first.equal?($query_key), pair.last, $key_calls].inspect
            s[$query_key] = :new
            puts [s.length, s[$query_key], $key_calls].inspect
            $key_calls.clear
            $match_key = :truthy
            puts [s.rehash.equal?(s), s.length, s.keys.last.equal?($stored_key), s[$stored_key], $key_calls].inspect

            $key_calls.clear
            s.compare_by_identity
            puts [s[$query_key], s[$stored_key], $key_calls].inspect
            s[$query_key] = :identity
            s[5] = :tagged
            puts [s.rehash.length, s[$query_key], s[$stored_key], s[2 + 3], $key_calls].inspect

            $match_key = false
            a = {$stored_key => :first, $query_key => :last}
            $key_calls.clear
            $match_key = :truthy
            puts [a.rehash.equal?(a), a.length, a.keys.first.equal?($stored_key), a[$query_key], $key_calls].inspect
            """, """
            [:first, :missing, false, :absent, [:query, :query, :query]]
            ["comparison failed", [:first, :tail], [:query]]
            [true, [:updated, :tail], :updated, :missing, [:query, :query]]
            [true, :old, []]
            [11, :new, [:query, :query]]
            [true, 10, true, :new, [:query]]
            [nil, :new, []]
            [12, :identity, :new, :tagged, []]
            [true, 1, true, :last, [:query, :query, :query]]
            """ + "\n"),
        ("Tagged and heap Integer keys", """
            tagged = (1 << 40) + 1
            heap = Integer.sqrt(tagged * tagged)
            heap_peer = Integer.sqrt(tagged * tagged)
            puts [tagged == heap, tagged.eql?(heap), heap.equal?(heap_peer), heap.eql?(heap_peer)].inspect
            h = {tagged => :tagged, heap => :heap}
            puts [h.length, h[tagged], h[heap_peer]].inspect
            h[heap_peer] = :updated
            puts [h.rehash.length, h.keys.last.equal?(heap), h.values, h.delete(heap_peer), h.values].inspect

            high = (1 << 62) - 1
            low = -(1 << 62)
            positive = high + 1
            negative = low - 1
            same_positive = (1 << 61) * 2
            same_negative = -((1 << 62) + 1)
            h = {high => :high, positive => :positive, low => :low, negative => :negative}
            puts [h[high], h[same_positive], h[low], h[same_negative], h.keys[1].equal?(positive), h.keys.last.equal?(negative)].inspect
            h[same_negative] = :changed
            puts [h.rehash.length, h.values, h.delete(same_positive), h.key?(positive)].inspect
            """, """
            [true, false, false, true]
            [2, :tagged, :heap]
            [2, true, [:tagged, :updated], :updated, [:tagged]]
            [:high, :positive, :low, :negative, true, true]
            [4, [:high, :positive, :low, :changed], :positive, false]
            """ + "\n"),
        ("A comparison removes its slot and inserts the query", """
            $old_integer = (1 << 180) + 13
            $new_integer = (1 << 180) + 13

            class Integer
              def eql?(other)
                if equal?($new_integer) && other.equal?($old_integer)
                  $integer_mutations << $integer_table.delete($old_integer)
                  $integer_table[$new_integer] = :nested
                  true
                else
                  super
                end
              end
            end

            $integer_mutations = []
            $integer_table = {$old_integer => 1, :tail => :tail}
            puts [[$new_integer].tally($integer_table).equal?($integer_table), $integer_table.length, $integer_table[$new_integer], $integer_mutations].inspect

            [false, true].each do |grown|
              $integer_mutations = []
              $integer_table = {}
              9.times { |index| $integer_table[index] = :filler } if grown
              $integer_table[$old_integer] = :removed
              $integer_table[:tail] = :tail
              $integer_table[$new_integer] = :outer
              matches = $integer_table.keys.count { |key| key.equal?($new_integer) }
              puts [grown, matches, $integer_table[$new_integer], $integer_table.values.last(2), $integer_mutations].inspect
            end
            """, """
            [true, 2, :nested, [1]]
            [false, 1, :nested, [:tail, :nested], [:removed]]
            [true, 1, :nested, [:tail, :nested], [:removed]]
            """ + "\n")
    ];
}
