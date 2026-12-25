using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ObjectHashKeyTests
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
        ("Directed keys and mixed signed native hash", """
            class MemberKey
              def initialize(name, matches)
                @name = name
                @matches = matches
              end
              def hash
                $trace << [:hash, @name]
                81
              end
              def eql?(stored)
                $trace << [:eql, @name, stored.equal?($stored)]
                @matches
              end
              private :hash
              private :eql?
            end

            $trace = []
            $stored = MemberKey.new(:stored, false)
            query = MemberKey.new(:query, :truthy)
            miss = MemberKey.new(:miss, nil)
            puts [({}[query]), $trace].inspect
            h = {$stored => :initial}
            puts [h.fetch(query), h.key?(miss), h[$stored], $trace].inspect
            $trace.clear
            h[query] = :changed
            puts [h.keys.first.equal?($stored), h.values, h.delete(query), h.size, $trace].inspect

            n = 417
            n += 1 while n.hash >= 0
            class MixedNativeKey
              def hash
                $negative_native_hash
              end
              def eql?(stored)
                stored.equal?($native_key)
              end
              private :hash
              private :eql?
            end
            mixed = MixedNativeKey.new
            $native_key = n
            $negative_native_hash = n.hash
            h = {n => :found}
            puts [h[mixed], h.size].inspect
            h[mixed] = :mixed_update
            puts [h[n], h.keys.first.equal?(n), h.size].inspect

            plain = Object.new
            before = {plain => :plain}
            puts [before[plain], before[Object.new], before.rehash[plain]].inspect
            """, """
            [nil, []]
            [:initial, false, :initial, [[:hash, :stored], [:hash, :query], [:eql, :query, true], [:hash, :miss], [:eql, :miss, true], [:hash, :stored]]]
            [true, [:changed], :changed, 0, [[:hash, :query], [:eql, :query, true], [:hash, :query], [:eql, :query, true]]]
            [:found, 1]
            [:mixed_update, true, 1]
            [:plain, nil, :plain]
            """ + "\n"),
        ("Strict hash conversion and retained empty lookup", """
            class HashIndex
              def to_int
                $trace << :to_int
                raise 'conversion failed' if $hash_code == :raise
                throw :hash_done, :out if $hash_code == :throw
                $hash_code
              end
              private :to_int
            end
            class IndexedKey
              def hash
                $trace << :hash
                HashIndex.new
              end
              private :hash
            end

            $trace = []
            key = IndexedKey.new
            h = {}
            9.times { |i| h[i] = i }
            h.clear
            $hash_code = (1 << 105) + 211
            h[key] = :positive
            $hash_code = 211
            puts h[key]
            $hash_code = -(1 << 105) - 211
            h[key] = :negative
            $hash_code = -(1 << 62) + 211
            puts [h[key], h.size].inspect
            $hash_code = 0
            h[key] = :zero
            $hash_code = -(1 << 62)
            puts [h[key], h.size].inspect
            $hash_code = nil
            begin
              h[key] = :bad
            rescue TypeError => e
              puts e.message
            end
            $hash_code = :raise
            begin
              h.delete(key)
            rescue RuntimeError => e
              puts e.message
            end
            $hash_code = :throw
            puts catch(:hash_done) { h.key?(key) }
            puts [h.values, $trace].inspect
            h.clear
            begin
              $hash_code = :raise
              h[key]
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            positive
            [:negative, 2]
            [:zero, 3]
            can't convert HashIndex to Integer (HashIndex#to_int gives NilClass)
            conversion failed
            out
            [[:positive, :negative, :zero], [:hash, :to_int, :hash, :to_int, :hash, :to_int, :hash, :to_int, :hash, :to_int, :hash, :to_int, :hash, :to_int, :hash, :to_int, :hash, :to_int]]
            conversion failed
            """ + "\n"),
        ("Rehash callbacks and identity", """
            class MutableKey
              def initialize(name, code)
                @name = name
                @code = code
              end
              def code=(code)
                @code = code
              end
              def hash
                $trace << [:hash, @name]
                @code
              end
              def eql?(other)
                $trace << [:eql, @name, other.equal?($first)]
                raise 'rehash comparison' if $fail
                return false if $separate
                true
              end
              private :hash
              private :eql?
            end

            [false, true].each do |grown|
              h = {}
              9.times { |i| h[i] = i } if grown
              h.clear
              $trace = []
              $first = MutableKey.new(:first, 45)
              second = MutableKey.new(:second, 52)
              h[$first] = :old
              h[second] = :new
              second.code = 45
              $trace.clear
              $fail = true
              begin
                h.rehash
              rescue RuntimeError => e
                puts [e.message, h.values, $trace].inspect
              end
              $fail = false
              $trace.clear
              puts [h.rehash.equal?(h), h.keys.first.equal?($first), h.values, $trace].inspect
              $trace.clear
              h.compare_by_identity
              h[second] = :identity
              puts [h.rehash.values, h[$first], h[second], $trace].inspect
            end

            $trace.clear
            $first = MutableKey.new(:first, 57)
            second = MutableKey.new(:second, 57)
            $separate = true
            h = {$first => :old, second => :new}
            $trace.clear
            $separate = false
            puts [h.rehash.values, $trace].inspect
            """, """
            ["rehash comparison", [:old, :new], [[:hash, :first], [:hash, :second], [:eql, :second, true]]]
            [true, true, [:new], [[:hash, :first], [:hash, :second], [:eql, :second, true]]]
            [[:new, :identity], :new, :identity, []]
            ["rehash comparison", [:old, :new], [[:hash, :first], [:hash, :second], [:eql, :second, true]]]
            [true, true, [:new], [[:hash, :first], [:hash, :second], [:eql, :second, true]]]
            [[:new, :identity], :new, :identity, []]
            [[:new], [[:hash, :first], [:hash, :second], [:eql, :second, true], [:eql, :second, true]]]
            """ + "\n"),
        ("Recursive hash, live comparison and promotion", """
            class ReentrantKey
              def initialize(name)
                @name = name
              end
              def hash
                if $recurse && equal?($first)
                  begin
                    $events << :enter
                    $table[self]
                    $events << :unexpected
                  ensure
                    $events << :ensure
                  end
                end
                $recurse ? 70 : 0
              end
              def eql?(stored)
                return false unless stored.equal?($first)
                $events << [@name, stored.equal?($first)]
                $table[$first] = :nested
                :yes
              end
              private :hash
              private :eql?
            end

            $events = []
            $table = {seed: :seed}
            $first = ReentrantKey.new(:first)
            query = ReentrantKey.new(:query)
            $recurse = true
            $table[$first] = :initial
            puts [$table[$first], $events].inspect
            $recurse = false
            $events.clear
            puts [$table[query], $table[$first], $events].inspect

            class PromotingKey
              def hash
                $events << :hash
                if $grow
                  $grow = false
                  9.times { |i| $table[i] = i }
                end
                87
              end
            end
            $table = {seed: :seed}
            $events.clear
            promoter = PromotingKey.new
            $grow = true
            $table[promoter] = :grown
            puts [$table.length, $events].inspect
            """, """
            [:initial, [:enter, :ensure, :enter, :ensure]]
            [:nested, :nested, [[:query, true]]]
            [11, [:hash, :hash]]
            """ + "\n"),
    ];
}
