using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalHashTests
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
        ("components", """
            n = (1 << 1200) + 1
            d = 1 << 1100
            x = Rational(n, -d)
            y = Rational(-3*n, 3*d)
            puts [x.hash.class, x.hash == x.hash, x.eql?(y), x.hash == y.hash].inspect
            puts Rational(0, -n).hash == 0r.hash
            puts Rational(2, 4).hash != Rational(2, 3).hash
            puts Rational(2, 3).hash != Rational(3, 2).hash
            puts Rational(n, d).hash != Rational(n + 2, d).hash
            puts Rational(1, d).hash != Rational(1, d + 2).hash
            """, """
            [Integer, true, true, true]
            true
            true
            true
            true
            true
            """ + "\n"),
        ("dispatch", """
            x = Rational(3, (1 << 150) + 1)
            before = x.hash
            class Integer
              def hash
                raise "component hash"
              end
            end
            class Rational
              def numerator
                raise "reader"
              end
              def denominator
                raise "reader"
              end
            end
            puts x.hash { raise "block" } == before
            begin
              x.hash(:arg)
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            class Rational
              def hash
                :changed
              end
            end
            puts x.hash
            """, """
            true
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            changed
            """ + "\n"),
        ("representation", """
            n = (1 << 40) + 1
            heap = Integer.sqrt(n*n)
            a = Rational(n)
            b = Rational(heap)
            puts [n.equal?(heap), a.eql?(b), a.hash == b.hash].inspect
            puts Rational(1, n).hash == Rational(1, heap).hash
            puts Rational(-1, n).hash == Rational(-1, heap).hash
            puts b.hash == Rational(Integer.sqrt(n*n)).hash
            """, """
            [false, true, false]
            false
            true
            true
            """ + "\n")
    ];
}
