using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalDivideTests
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
            x = Rational(-14, 15)
            puts (x / Rational(-21, 10)).inspect, x.quo(-7).inspect, (2 / x).inspect
            puts x./(x) { raise }.inspect, Rational(0).quo(x) { raise }.inspect
            n = 2 ** 2048
            y = Rational(n + 1, n)
            puts (y / Rational(3 * (n + 1), n)).inspect, (n / Rational(-n, 3)).inspect
            z = Rational(1).quo(y)
            puts [z.class, z.frozen?, z.numerator.equal?(y.denominator), z.denominator.equal?(y.numerator)].inspect
            neg = Rational(-n-1, n)
            r = 1 / neg
            puts [r.numerator == -n, r.denominator == n + 1, r.numerator.equal?(neg.denominator)].inspect
            puts (Rational(1) / n).denominator.equal?(n), (y / 1).equal?(y)
            """, """
            (4/9)
            (2/15)
            (-15/7)
            (1/1)
            (0/1)
            (1/3)
            (-3/1)
            [Rational, true, true, true]
            [true, true, false]
            false
            false
            """ + "\n"),
        ("mixed", """
            x = Rational(-3, 4)
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def to_f; raise; end
            end
            puts (x / 0.25).class, (x / 0.25) == -3.0, x.quo(-0.5) == 1.5, (1.5 / x) == -2.0
            puts (x / 0.0).infinite?, x.quo(-0.0).infinite?, (1.0 / (x / Float::INFINITY)).infinite?
            puts (x / Float::NAN).nan?, (Rational(0) / 0.0).nan?
            class Rational
              def coerce(other); [other, 2]; end
            end
            puts (x / x).inspect, 8 / x, (5.0 / x) == 2.5
            class Rational
              def /(other); yield other; end
            end
            puts x./(:custom) { |arg| arg }, x.quo(2).inspect
            """, """
            Float
            true
            true
            true
            -1
            1
            -1
            true
            true
            (1/1)
            4
            true
            custom
            (-3/8)
            """ + "\n"),
        ("protocol", """
            class Other
              def coerce(left)
                puts left.inspect
                [self, :coerced]
              end
              def /(right)
                yield
              rescue LocalJumpError
                right
              end
              private :coerce
              private :/
            end
            class Bad
              def coerce(left); [left]; end
            end
            class Failed
              def coerce(left); raise "failed"; end
            end
            x = Rational(2, 5)
            puts x.quo(Other.new) { :unexpected }
            [0, Rational(0), nil, Bad.new, Failed.new].each do |arg|
              begin
                x / arg
              rescue => e
                puts e.class, e.message
              end
            end
            begin
              x.quo(0)
            rescue => e
              puts e.class, e.message
            end
            begin
              x.quo()
            rescue ArgumentError => e
              puts e.message
            end
            begin
              x./(1, 2)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            (2/5)
            coerced
            ZeroDivisionError
            divided by 0
            ZeroDivisionError
            divided by 0
            TypeError
            nil can't be coerced into Rational
            TypeError
            coerce must return [x, y]
            RuntimeError
            failed
            ZeroDivisionError
            divided by 0
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("reciprocal", """
            n = 2 ** 100
            r = Rational(n + 5, n)
            q = 1 / r
            puts [q.numerator.equal?(r.denominator), q.denominator.equal?(r.numerator)].inspect
            puts (1 / Rational(n)).denominator.equal?(n)
            class Rational
              def coerce(x); [x, 2]; end
              def /(x); raise; end
            end
            puts (1 / Rational(-2, 3)).inspect, 2 / r
            class ZeroDivisionError
              def initialize(message)
                puts message, message.encoding.name
                yield
              rescue LocalJumpError
                puts :no_block
              end
            end
            begin
              1./(Rational(0)) { puts :block }
            rescue ZeroDivisionError
              puts :rescued
            end
            """, """
            [false, false]
            true
            (-3/2)
            1
            divided by 0
            ASCII-8BIT
            block
            rescued
            """ + "\n")
    ];
}
