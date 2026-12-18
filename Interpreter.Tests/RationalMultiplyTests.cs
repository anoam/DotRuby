using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalMultiplyTests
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
        ("exact", """
            x = Rational(14, -15)
            puts (x * Rational(-25, 21)).inspect, (x * 0).inspect, (x * Rational(0)).inspect
            puts (x * -6).inspect, (3 * x).inspect
            n = 2 ** 2048
            y = Rational(n + 1, n)
            puts (y * Rational(-n, n + 1)).inspect, (n * Rational(3, n)).inspect
            z = y.*(1) { raise }
            puts [z.class, z.frozen?, z.equal?(y), z.numerator.equal?(y.numerator), z.denominator.equal?(y.denominator)].inspect
            """, """
            (10/9)
            (0/1)
            (0/1)
            (28/5)
            (-14/5)
            (-1/1)
            (3/1)
            [Rational, true, false, false, false]
            """ + "\n"),
        ("mixed", """
            puts Float::MAX == (1 + (1 - (2 ** -52))) * (2.0 ** 1023)
            x = Rational(-3, 4)
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def to_f; raise; end
            end
            puts (x * 0.25).class, (x * 0.25) == -0.1875, (0.25 * x) == -0.1875
            puts (1.0 / (x * 0.0)).infinite?, (1.0 / (x * -0.0)).infinite?
            puts (x * Float::NAN).nan?, (x * Float::INFINITY).infinite?
            class Rational
              def coerce(other); [other, 7]; end
            end
            puts (x * x).inspect, (x * 4).inspect, 4 * x, (0.25 * x) == 1.75
            class Rational
              def *(other); yield other; end
            end
            puts x.*(:override) { |arg| arg }
            """, """
            true
            Float
            true
            true
            -1
            1
            true
            -1
            (9/16)
            (-3/1)
            28
            true
            override
            """ + "\n"),
        ("protocol", """
            class Other
              def coerce(x)
                puts x.inspect
                [self, :coerced]
              end
              def *(arg)
                yield
              rescue LocalJumpError
                arg
              end
              private :coerce
              private :*
            end
            class Bad
              def coerce(x); [x]; end
            end
            class Failed
              def coerce(x); raise "failed"; end
            end
            r = Rational(1, 2)
            puts r.*(Other.new) { :unexpected }
            [nil, "2", Bad.new, Failed.new].each do |other|
              begin
                r * other
              rescue => e
                puts e.class, e.message
              end
            end
            begin
              r.*()
            rescue ArgumentError => e
              puts e.message
            end
            begin
              r.*(1, 2)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            (1/2)
            coerced
            TypeError
            nil can't be coerced into Rational
            TypeError
            String can't be coerced into Rational
            TypeError
            coerce must return [x, y]
            RuntimeError
            failed
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            """ + "\n")
    ];
}
