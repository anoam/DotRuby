using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalAddTests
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
            x = Rational(1, 4)
            tiny = Rational(-1, 2 ** 1500)
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def to_f; raise; end
            end
            puts (x + 0.5).class, (x + 0.5) == 0.75, (0.5 + x) == 0.75
            puts (1.0 / (tiny + -0.0)).infinite?, (x + Float::NAN).nan?
            class Rational
              def coerce(x); [x, 6]; end
            end
            puts (x + x).inspect, 2 + x, (2.0 + x) == 8.0
            class Rational
              def +(y); yield y; end
            end
            puts x.+(:custom) { |y| y }
            """, """
            Float
            true
            true
            -1
            true
            (1/2)
            8
            true
            custom
            """ + "\n"),
        ("exact", """
            x = Rational(5, 12)
            puts (x + Rational(7, 12)).inspect, (x + Rational(-5, 12)).inspect
            puts (x + Rational(-7, 18)).inspect, (x + Rational(2, 5)).inspect
            puts (x + 2).inspect, (-2 + x).inspect
            n = 2 ** 120
            r = Rational(1, n)
            puts (r + Rational(3, 5 * n)).inspect
            puts (n + Rational(1 - 3 * n, 3)).inspect
            [r.+(0) { raise }, r + 3, r + Rational(0)].each do |sum|
              puts [sum.class, sum.frozen?, sum.equal?(r), sum.denominator.equal?(n)].inspect
            end
            """, """
            (1/1)
            (0/1)
            (1/36)
            (49/60)
            (29/12)
            (-19/12)
            (1/830767497365572420564879412675215360)
            (1/3)
            [Rational, true, false, true]
            [Rational, true, false, true]
            [Rational, true, false, false]
            """ + "\n"),
        ("protocol", """
            class Operand
              def coerce(x)
                puts x.inspect
                [self, :marker]
              end
              def +(y)
                yield
              rescue LocalJumpError
                y
              end
              private :coerce
              private :+
            end
            class BadPair
              def coerce(x); [x, x, x]; end
            end
            class Failed
              def coerce(x); raise "failed"; end
            end
            r = Rational(-2, 5)
            puts r.+(Operand.new) { :unexpected }
            [nil, "2", BadPair.new, Failed.new].each do |other|
              begin
                r + other
              rescue => e
                puts e.class, e.message
              end
            end
            begin
              r.+()
            rescue ArgumentError => e
              puts e.message
            end
            begin
              r.+(1, 2)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            (-2/5)
            marker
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
