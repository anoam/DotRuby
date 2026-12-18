using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalSignTests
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
        ("arity", """
            x = Rational(-1, 3)
            puts x.positive?(**{}) { raise }
            puts x.negative? { raise }
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name, yield
                super(message)
              end
            end
            def check(x)
              begin
                x.positive?(nil) { :positive }
              rescue ArgumentError => error
                puts error.class
              end
              begin
                x.negative?(1, key: 2) { :negative }
              rescue ArgumentError => error
                puts error.class
              end
            end
            check(x) { :caller }
            """, """
            false
            true
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            positive
            ArgumentError
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            negative
            ArgumentError
            """ + "\n"),
        ("dispatch", """
            x = Rational(-5, 7)
            def signs(x)
              puts [x.positive?, x.negative?].inspect
            end
            class Rational
              def >(other)
                :greater
              end
              def <(other)
                false
              end
              def numerator
                raise
              end
              def denominator
                raise
              end
            end
            signs(x)
            class Numeric
              def positive?
                :parent
              end
              def negative?
                :parent
              end
            end
            signs(x)
            class Rational
              def positive?
                :positive
              end
            end
            signs(x)
            class Rational
              def negative?
                :negative
              end
            end
            signs(x)
            """, """
            [false, true]
            [false, true]
            [:positive, true]
            [:positive, :negative]
            """ + "\n"),
        ("sign", """
            wide = 2 ** 1200
            [Rational(0, -3), Rational(4, -6), Rational(-4, -6),
             Rational(wide, 3), Rational(-wide, 3), Rational(1, wide), Rational(-1, wide)].each do |x|
              puts [x.positive?, x.negative?].inspect
            end
            """, """
            [false, false]
            [false, true]
            [true, false]
            [true, false]
            [false, true]
            [true, false]
            [false, true]
            """ + "\n")
    ];
}
