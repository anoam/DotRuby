using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalIntegralExponentTests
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
            base = Rational(-2)
            n = 2 ** 40 + 1
            tagged = Rational(n)
            heap = Rational(Integer.sqrt(n * n))
            large = Rational(-(2 ** 80))
            small = Rational(-3)
            module Warning
              class << self
                def warn(msg); puts :warning; end
              end
            end
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def coerce(x); raise; end
              def to_i; raise; end
              def to_f; raise; end
              def ==(x); raise; end
            end
            puts (base ** small).inspect
            puts (base ** tagged).infinite?, (base ** heap).infinite?, (base ** large).inspect
            """, """
            (-1/8)
            warning
            warning
            warning
            1
            -1
            0.0
            """ + "\n"),
        ("errors", """
            def probe(x, *args)
              puts x.**(*args) { :callee }.inspect
            rescue StandardError => e
              puts e.class, e.message
            end
            class ZeroDivisionError
              def initialize(msg)
                puts yield
                super(msg)
              end
            end
            x = Rational(0)
            n = Rational(-3)
            probe(x)
            probe(x, n, n)
            probe(x, n)
            class Integer
              def <(other)
                puts [self, other].inspect
                false
              end
              private :<
            end
            probe(x, n)
            """, """
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            callee
            ZeroDivisionError
            divided by 0
            [-3, 0]
            (0/1)
            """ + "\n"),
        ("exact", """
            x = Rational(-3, 4)
            puts (x ** Rational(-6, 2)).inspect, (x ** Rational(4, 2)).inspect
            y = x.**(Rational(1)) { raise }
            puts [y, y.equal?(x), y.frozen?].inspect
            n = 2 ** 80
            puts (Rational(0) ** Rational(0)).inspect
            puts (Rational(0) ** Rational(n)).inspect, (Rational(1) ** Rational(-n)).inspect
            puts (Rational(-1) ** Rational(-n - 1)).inspect
            """, """
            (-64/27)
            (9/16)
            [(-3/4), false, true]
            (1/1)
            (0/1)
            (1/1)
            (-1/1)
            """ + "\n")
    ];
}
