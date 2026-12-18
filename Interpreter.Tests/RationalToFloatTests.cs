using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalToFloatTests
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
        ("dispatch", """
            r = Rational(3, -4)
            puts r.to_f.class, r.to_f { raise "unexpected yield" } == -0.75
            begin
              r.to_f(1)
            rescue StandardError => e
              puts e.class, e.message
            end
            class Rational
              def numerator; raise "numerator"; end
              def denominator; raise "denominator"; end
            end
            class Integer
              def to_f; raise "to_f"; end
              def fdiv(other); raise "fdiv"; end
              def /(other); raise "divide"; end
            end
            puts r.to_f == -0.75
            class Rational
              def to_f; yield; end
            end
            puts r.to_f { :replaced }
            """, """
            Float
            true
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            true
            replaced
            """ + "\n"),
        ("limits", """
            small = Float::MIN * Float::EPSILON
            puts Rational(1, 2 ** 1074).to_f == small
            puts Rational(-3, 2 ** 1075).to_f == -2.0 * small
            puts (1.0 / Rational(0).to_f).infinite?
            puts (1.0 / Rational(-1, 2 ** 1075).to_f).infinite?
            puts (1.0 / Rational(-1, 2 ** 1500).to_f).infinite?
            huge = 2 ** 1024
            puts Rational(huge, 3).to_f == 5.992310449541053e+307
            puts Rational(huge - 2 ** 970 - 1).to_f == Float::MAX
            puts Rational(huge).to_f.infinite?, Rational(-huge).to_f.infinite?
            """, """
            true
            true
            1
            -1
            -1
            true
            true
            1
            -1
            """ + "\n"),
        ("rounding", """
            m = 2 ** 53
            puts Rational(m + 1, 5).to_f == 1801439850948198.5
            puts Rational(1, m + 1).to_f == 1.1102230246251564e-16
            puts Rational(3, m + 2).to_f == 3.3306690738754686e-16
            puts Rational(2 ** 62 - 2, m + 1).to_f == 511.99999999999994
            puts Rational(2 ** 62, m + 1).to_f == 512.0
            big = 2 ** 1500
            puts Rational(big + 1, 2 * big + 3).to_f == 0.5
            puts Rational(-big - 1, 2 * big + 3).to_f == -0.5
            """, """
            true
            true
            true
            true
            true
            true
            true
            """ + "\n")
    ];
}
