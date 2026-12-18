using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalAbsoluteValueTests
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
            x = Rational(-5, 8)
            puts (x.abs(**{}) { raise }).inspect
            puts (x.magnitude { raise }).inspect
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name, yield
                super(message)
              end
            end
            def check(x)
              begin
                x.abs(1, key: 2) { :abs }
              rescue ArgumentError => error
                puts error.class
              end
              begin
                x.magnitude(nil) { :magnitude }
              rescue ArgumentError => error
                puts error.class
              end
            end
            check(x) { :caller }
            """, """
            (5/8)
            (5/8)
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            abs
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            magnitude
            ArgumentError
            """ + "\n"),
        ("dispatch", """
            x = Rational(-7, 9)
            def check(x)
              puts [x.abs, x.magnitude].inspect
            end
            class Rational
              def -@
                :minus
              end
            end
            check(x)
            class Rational
              def <(other)
                false
              end
              def negative?
                false
              end
              def numerator
                raise
              end
              def denominator
                raise
              end
            end
            class Integer
              def abs
                raise
              end
            end
            check(x)
            class Numeric
              def magnitude
                :parent
              end
            end
            class Rational
              def abs
                :child
              end
            end
            check(x)
            """, """
            [(7/9), (7/9)]
            [(7/9), (7/9)]
            [:child, (7/9)]
            """ + "\n"),
        ("identity", """
            wide = 2 ** 100
            [Rational(0), Rational(-4, -6), Rational(4, -6),
             Rational(-(2 ** 62)), Rational(-3, wide), Rational(-wide, 3)].each do |x|
              a = x.abs
              b = x.magnitude
              puts [a, b, a.equal?(x), b.equal?(x), a.equal?(b), a.frozen?, b.frozen?,
                    a.denominator.equal?(x.denominator), b.denominator.equal?(x.denominator)].inspect
            end
            """, """
            [(0/1), (0/1), true, true, true, true, true, true, true]
            [(2/3), (2/3), true, true, true, true, true, true, true]
            [(2/3), (2/3), false, false, false, true, true, true, true]
            [(4611686018427387904/1), (4611686018427387904/1), false, false, false, true, true, true, true]
            [(3/1267650600228229401496703205376), (3/1267650600228229401496703205376), false, false, false, true, true, true, true]
            [(1267650600228229401496703205376/3), (1267650600228229401496703205376/3), false, false, false, true, true, true, true]
            """ + "\n")
    ];
}
