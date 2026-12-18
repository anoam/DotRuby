using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalKeyDispatchTests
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
        ("conversion", """
            class Code
              def to_int
                throw :leave, :stopped if $stop
                $number
              end
              private :to_int
            end
            class Rational
              def hash
                Code.new
              end
              private :hash
            end
            key = Rational(2, 5)
            h = {}
            9.times { |i| h[i] = i }
            $number = (1 << 105) + 7
            h[key] = :positive
            $number = 7
            puts h[key].inspect
            $number = -(1 << 105) - 7
            h[key] = :negative
            $number = -(1 << 62) + 7
            puts [h[key], h.length].inspect
            $stop = true
            puts catch(:leave) { h.delete(key) }
            $stop = false
            $number = nil
            begin
              h[key] = 3
            rescue TypeError => e
              puts e.message
            end
            class Rational
              def hash(arg)
                arg
              end
            end
            begin
              h.key?(key)
            rescue ArgumentError => e
              puts e.class
            end
            puts h.length
            """, """
            :positive
            [:negative, 11]
            stopped
            can't convert Code to Integer (Code#to_int gives NilClass)
            ArgumentError
            11
            """ + "\n"),
        ("direction", """
            class Rational
              def hash
                $code
              end
              def eql?(stored)
                puts [equal?($query), stored.equal?($original)].inspect
                :match
              end
              private :hash
              private :eql?
            end
            $code = 12
            $original = Rational(1, 3)
            $query = Rational(4, 5)
            h = {$original => 6}
            puts h.fetch($query) { :miss }
            h[$query] = 8
            puts [h.length, h.keys.first.equal?($original), h[$original]].inspect
            $code = 13
            puts [h[$query], h.merge({})[$original]].inspect
            puts h.rehash.delete($query) { :miss }
            h.compare_by_identity
            h[$original] = 9
            $code = nil
            puts [h[$query], h[$original], h.rehash.length].inspect
            """, """
            [true, true]
            6
            [true, true]
            [1, true, 8]
            [nil, nil]
            [true, true]
            8
            [nil, 9, 1]
            """ + "\n"),
        ("promotion", """
            class Rational
              def hash
                if $armed
                  $armed = false
                  $table.delete(3)
                end
                37
              end
            end
            key = Rational(3, 5)
            $table = {key => :first}
            7.times { |i| $table[i] = i }
            $armed = true
            $table[7] = :last
            puts [$table.length, $table[3], $table[key], $table[7]].inspect
            $table.clear
            class Rational
              def hash
                raise "lookup"
              end
            end
            puts ({}[key]).inspect
            begin
              puts $table[key].inspect
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            [8, nil, :first, :last]
            nil
            lookup
            """ + "\n"),
        ("recursive", """
            class Rational
              def hash
                begin
                  $table[self]
                  puts :unexpected
                ensure
                  puts :ensure
                end
                5
              end
            end
            $table = {:seed => 1}
            key = Rational(1, 2)
            $table[key] = :stored
            puts $table[key].inspect
            class Rational
              def hash
                0
              end
            end
            puts $table[key].inspect
            """, """
            ensure
            ensure
            :stored
            :stored
            """ + "\n"),
        ("reentry", """
            class Rational
              def hash
                if $source
                  $source.clear
                  $source = nil
                end
                if $change
                  $change = false
                  $table.compare_by_identity
                end
                29
              end
              def eql?(stored)
                raise "comparison"
              end
            end
            a = Rational(1, 4)
            b = Rational(1, 4)
            input = {a => :old, :tail => 2}
            $table = {}
            9.times { |i| $table[i] = i }
            $source = input
            $table.replace(input)
            puts [input.length, $table.length, $table[a], $table[:tail]].inspect
            begin
              $table[b] = :ignored
            rescue RuntimeError => e
              puts e.message
            end
            puts $table[a]
            $table = {a => :old}
            $change = true
            $table[a] = :new
            puts [$table.length, $table[a], $table[b]].inspect
            """, """
            [0, 2, :old, 2]
            comparison
            old
            [1, :new, nil]
            """ + "\n")
    ];
}
