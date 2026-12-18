using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalNegateTests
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
            x = Rational(5, 11)
            puts (x.-@() { raise }).inspect
            begin
              x.-@(1)
            rescue ArgumentError => error
              puts error.class, error.message, error.message.encoding.name
            end
            """, """
            (-5/11)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            """ + "\n"),
        ("dispatch", """
            x = Rational(-10, 6)
            class Rational
              def -(other)
                :subtraction
              end
              def numerator
                raise
              end
              def denominator
                raise
              end
            end
            puts (-x).inspect
            class Rational
              def coerce(other)
                raise
              end
            end
            class Integer
              def -@
                raise
              end
            end
            puts (-x).inspect
            class Rational
              def -@
                :replaced
              end
            end
            puts (-x).inspect
            """, """
            (5/3)
            (5/3)
            :replaced
            """ + "\n"),
        ("exact", """
            wide = 2 ** 100
            [Rational(0), Rational(12, -8), Rational(-(2 ** 62)), Rational(wide + 1, wide)].each do |r|
              z = -r
              puts [z.class, z, z.frozen?, z.equal?(r), -z, (-z).equal?(r)].inspect
            end
            [-1, 1, -3, 3].each do |n|
              r = Rational(n, wide)
              z = -r
              puts [z.numerator, z.denominator == wide, z.denominator.equal?(r.denominator)].inspect
            end
            """, """
            [Rational, (0/1), true, false, (0/1), false]
            [Rational, (3/2), true, false, (-3/2), false]
            [Rational, (4611686018427387904/1), true, false, (-4611686018427387904/1), false]
            [Rational, (-1267650600228229401496703205377/1267650600228229401496703205376), true, false, (1267650600228229401496703205377/1267650600228229401496703205376), false]
            [1, true, true]
            [-1, true, false]
            [3, true, false]
            [-3, true, false]
            """ + "\n")
    ];
}
