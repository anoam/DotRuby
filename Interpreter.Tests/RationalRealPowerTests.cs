using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalRealPowerTests
{
    public static IEnumerable<object[]> PowerCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(PowerCases))]
    public void MatchesPowerContract(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("dispatch", """
            x = Rational(9, 4)
            half = Rational(1, 2)
            class Rational
              def to_f; raise; end
              def numerator; raise; end
              def denominator; raise; end
              def ==(other); raise; end
            end
            class Float
              def **(other)
                yield
              rescue LocalJumpError
                [:called, self, other]
              end
            end
            puts x.**(0.5) { raise }.inspect
            puts x.**(half) { raise }.inspect
            class Rational
              def coerce(x)
                yield
              rescue LocalJumpError
                puts [x.class, x].inspect
                [16.0, 0.25]
              end
              private :coerce
            end
            puts x.**(half) { raise }.inspect
            puts (Rational(-1) ** half).inspect
            """, """
            1.5
            [:called, 2.25, 0.5]
            [Float, 2.25]
            [:called, 16.0, 0.25]
            [Float, -1.0]
            [:called, 16.0, 0.25]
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
            n = Rational(-1, 2)
            probe(x)
            probe(x, n, 0.5)
            probe(x, n)
            class Rational
              def <(other)
                puts [self, other].inspect
                false
              end
              private :<
              def coerce(x); [x]; end
            end
            probe(x, n)
            probe(Rational(1), n)
            probe(Rational(4), n)
            """, """
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            callee
            ZeroDivisionError
            divided by 0
            [(-1/2), 0]
            (0/1)
            (1/1)
            TypeError
            coerce must return [x, y]
            """ + "\n"),
        ("real", """
            x = Rational(9, 4)
            half = Rational(1, 2)
            puts [x.**(half) { raise }, x ** -0.5, x ** Rational(-1, 2)].inspect
            puts [x ** 0.0, x ** Rational(0), Rational(-2) ** 3.0].inspect
            puts [Rational(0) ** -0.5, Rational(0) ** half, Rational(1) ** half].inspect
            puts [Rational(1) ** Float::NAN, (x ** Float::NAN).nan?].inspect
            puts [x ** Float::INFINITY, x ** -Float::INFINITY].inspect
            puts (Rational(-1, 2 ** 1500) ** -3.0).infinite?
            """, """
            [1.5, 0.6666666666666666, 0.6666666666666666]
            [1.0, (1/1), -8.0]
            [Infinity, (0/1), (1/1)]
            [1.0, true]
            [Infinity, 0.0]
            -1
            """ + "\n"),
        // CRuby returns Complex here. DotRuby retains the Float power boundary.
        ("complex result boundary", """
            [0.5, Float::NAN, Rational(1, 2)].each do |exponent|
              begin
                puts Rational(-1) ** exponent
              rescue Math::DomainError => e
                puts e.message
              end
            end
            """, """
            Float#** requires a Complex result
            Float#** requires a Complex result
            Float#** requires a Complex result
            """ + "\n")
    ];
}
