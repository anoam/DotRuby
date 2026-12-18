using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalHashKeyTests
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
        ("entries", """
            n = (1 << 100) + 1
            a = Rational(n, -3)
            b = Rational(-2*n, 6)
            h = {a => 7, :end => 9}
            puts [h[b], h.key?(b), h.fetch(b) { :absent }].inspect
            h[b] = 8
            puts [h.length, h.keys.first.equal?(a), h.values].inspect
            copy = h.merge({})
            puts [copy.rehash { raise }.equal?(copy), copy.keys.first.equal?(a), copy[b]].inspect
            puts [copy.delete(b) { :absent }, copy.key?(a), h[a]].inspect
            begin
              h.fetch
            rescue ArgumentError => error
              puts error.class
            end
            """, """
            [7, true, 7]
            [2, true, [8, 9]]
            [true, true, 8]
            [8, false, 8]
            ArgumentError
            """ + "\n"),
        ("modes", """
            a = Rational(4, 2)
            b = Rational(2)
            f = 2.0
            h = {a => :fraction, 2 => :integer, f => :float}
            puts [h.length, h[b], h[2], h[f]].inspect
            h.compare_by_identity
            puts [h.key?(a), h.key?(b)].inspect
            h[b] = :other
            puts [h.rehash.length, h[a], h[b], h[Rational(2)]].inspect
            class Rational
              def numerator
                raise
              end
              def denominator
                raise
              end
            end
            t = {}
            9.times { |i| t[i] = i }
            t[a] = :first
            t[b] = :last
            puts [t.length, t.rehash[a], t.delete(b), t.key?(a)].inspect
            """, """
            [3, :fraction, :integer, :float]
            [true, false]
            [4, :fraction, :other, nil]
            [10, :last, :last, false]
            """ + "\n"),
        ("representation", """
            n = (1 << 40) + 1
            heap = Integer.sqrt(n*n)
            [[Rational(n), Rational(heap)], [Rational(1, n), Rational(1, heap)],
             [Rational(-1, n), Rational(-1, heap)]].each do |a, b|
              h = {a => 7}
              puts [a.eql?(b), a.hash == b.hash, h[b]].inspect
              h[b] = 8
              puts [h.length, h[a], h[b], h.rehash.length].inspect
            end
            """, """
            [true, false, nil]
            [2, 7, 8, 2]
            [true, false, nil]
            [2, 7, 8, 2]
            [true, true, 7]
            [1, 8, 8, 1]
            """ + "\n")
    ];
}
