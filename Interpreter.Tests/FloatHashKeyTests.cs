using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatHashKeyTests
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
        ("Value hashes across table phases", """
            small = {}
            grown = {a: 1, b: 2, c: 3, d: 4, e: 5, f: 6, g: 7, h: 8, i: 9}
            grown.clear

            zero = 0.0
            negative = -zero
            nan = Float::NAN
            nan_peer = -(-nan)
            boxed = 1.0e300
            boxed_peer = boxed * 1.0
            tagged = 1.5
            tagged_peer = 3.0 / 2.0

            class Float
              def hash
                raise 'Float hash callback'
              end
              private :hash
            end

            [small, grown].each do |hash|
              hash[zero] = :zero
              hash[boxed] = :boxed
              hash[tagged] = :tagged
              hash[nan] = :nan
              hash[1] = :integer
              hash[1.0] = :float
              puts [hash[negative], hash[boxed_peer], hash[tagged_peer], hash[nan], hash[nan_peer]].inspect
              hash[negative] = :updated_zero
              hash[boxed_peer] = :updated_boxed
              puts [hash.rehash.equal?(hash), hash.keys.first.equal?(zero), hash.keys[1].equal?(boxed), hash.values].inspect
              puts [hash.assoc(negative).first.equal?(negative), hash.fetch(1), hash.fetch(1.0), hash.delete(tagged_peer)].inspect
              hash.compare_by_identity
              hash[negative] = :negative
              hash[nan_peer] = :nan_peer
              puts [hash.rehash.length, hash[zero], hash[negative], hash[boxed_peer], hash[nan], hash[nan_peer]].inspect
            end
            """, """
            [:zero, :boxed, :tagged, :nan, nil]
            [true, true, true, [:updated_zero, :updated_boxed, :tagged, :nan, :integer, :float]]
            [false, :integer, :float, :tagged]
            [7, :updated_zero, :negative, nil, :nan, :nan_peer]
            [:zero, :boxed, :tagged, :nan, nil]
            [true, true, true, [:updated_zero, :updated_boxed, :tagged, :nan, :integer, :float]]
            [true, :integer, :float, :tagged]
            [7, :updated_zero, :negative, nil, :nan, :nan_peer]
            """ + "\n"),
        ("Query-directed rehash", """
            $stored = -0.0
            $query = 0.0
            $events = []

            class Float
              def eql?(other)
                if equal?($query) && other.equal?($stored)
                  $events << :query
                  raise "float comparison" if $match == :error
                  $match
                else
                  $events << :stored
                  super
                end
              end
              private :eql?
            end

            def build(grown)
              source = {}
              9.times { |index| source[index] = :filler } if grown
              source.clear
              source[$stored] = :original
              source[$query] = :second
              source
            end

            [false, true].each do |grown|
              $match = false
              h = build(grown)
              puts [h.length, h.values, $events].inspect
              $events.clear
              $match = :error
              begin
                h.rehash
              rescue RuntimeError => error
                puts [error.message, h.values, $events].inspect
              end
              $events.clear
              $match = :yes
              puts [h.rehash.equal?(h), h.keys.first.equal?($stored), h.values, $events].inspect
              $events.clear
              h.compare_by_identity
              h[$query] = :identity
              puts [h.rehash.values, h[$query], h[$stored], $events].inspect
              $events.clear
            end
            """, """
            [2, [:original, :second], [:query]]
            ["float comparison", [:original, :second], [:query]]
            [true, true, [:second], [:query, :query]]
            [[:second, :identity], :identity, :second, []]
            [2, [:original, :second], [:query]]
            ["float comparison", [:original, :second], [:query]]
            [true, true, [:second], [:query]]
            [[:second, :identity], :identity, :second, []]
            """ + "\n"),
        ("Reentrant writes", """
            $stored = 1.0e300
            $query = $stored * 1.0
            $events = []
            class Float
              def ==(other)
                equal?(other)
              end

              def eql?(other)
                if equal?($query) && other.equal?($stored)
                  $events << $table.delete($stored)
                  $table[$query] = 31
                  true
                else
                  super
                end
              end
              private :eql?
            end

            $table = {$stored => 4, tail: 2}
            puts [[$query].tally($table).equal?($table), $table.values, $events].inspect
            $events.clear
            [false, true].each do |grown|
              $table = {}
              9.times { |index| $table[index] = :filler } if grown
              $table[$stored] = :original
              $table[:tail] = :tail
              $table[$query] = :outer
              puts [$table.keys.last.equal?($query), $table.values.last(2), $events].inspect
              $events.clear
            end
            """, """
            [true, [2, 31], [4]]
            [true, [:tail, 31], [:original]]
            [true, [:tail, 31], [:original]]
            """ + "\n"),
        ("Native equality fast paths", """
            nan = Float::NAN
            peer = -(-nan)
            h = {nan => :original, peer => :peer}
            puts [h.rehash.size, h.fetch(nan), h.fetch(peer), h[-(-peer)]].inspect

            $positive = 0.0
            $negative = -$positive
            $calls = []
            class Float
              def eql?(stored)
                $calls << [equal?($positive), stored.equal?($negative)]
                false
              end
              private :eql?
            end
            a = {$positive => :immediate}
            b = {$negative => :boxed}
            puts [a.key?($negative), b.fetch($positive) { :absent }, $calls].inspect

            class Float
              def ==(other)
                raise "unexpected Float#== call"
              end
            end
            puts [a.fetch($negative) { :absent }, b.key?($positive), $calls].inspect
            """, """
            [2, :original, :peer, nil]
            [true, :absent, [[true, true]]]
            [:absent, false, [[true, true], [false, false], [true, true]]]
            """ + "\n"),
    ];
}
