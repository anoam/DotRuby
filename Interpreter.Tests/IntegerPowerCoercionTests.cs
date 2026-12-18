using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerPowerCoercionTests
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
            class Exponent
              def coerce(base)
                puts base
                yield
              rescue LocalJumpError
                [self, :right]
              end
              private :coerce
              def **(value)
                yield
              rescue LocalJumpError
                value
              end
              private :**
            end
            e = Exponent.new
            puts 0.**(e) { raise }, (2 ** 70).pow(e) { raise }
            class Exponent
              def coerce(base)
                [base, 3]
              end
            end
            class Integer
              def **(x)
                [:replaced, self, x]
              end
            end
            puts 2.pow(e).inspect, 2.pow(3), 2.pow(3, 5)
            """, """
            0
            1180591620717411303424
            right
            right
            [:replaced, 2, 3]
            8
            3
            """ + "\n"),
        ("errors", """
            class BrokenPower
              def coerce(x)
                puts x
                [x]
              end
            end
            e = BrokenPower.new
            [nil, :power, e].each do |v|
              begin
                1 ** v
              rescue TypeError => error
                puts error.message, error.message.encoding.name
              end
            end
            begin
              2.pow(e, 7)
            rescue TypeError => error
              puts error.message
            end
            begin
              3.**(e, e)
            rescue ArgumentError => error
              puts error.message
            end
            class BrokenPower
              def coerce(x)
                throw :stop, x
              end
            end
            puts catch(:stop) { 4.pow(e) }
            """, """
            nil can't be coerced into Integer
            ASCII-8BIT
            :power can't be coerced into Integer
            ASCII-8BIT
            1
            coerce must return [x, y]
            ASCII-8BIT
            Integer#pow() 2nd argument not allowed unless a 1st argument is integer
            wrong number of arguments (given 2, expected 1)
            4
            """ + "\n"),
        ("rational", """
            begin
              puts (2 ** Rational(3, 1)).inspect
              puts ((2 ** 70).pow(Rational(-1, 1))).inspect
              puts 9.pow(Rational(1, 2)), (4 ** Rational(-1, 2))
              puts (0 ** Rational(-1, 1))
            rescue StandardError => e
              puts e.class
            end
            class Rational
              def coerce(x)
                [self, x]
              end
              def **(x)
                [:replaced, x]
              end
            end
            puts 1.pow(2r).inspect
            """, """
            (8/1)
            (1/1180591620717411303424)
            3.0
            0.5
            ZeroDivisionError
            [:replaced, 1]
            """ + "\n")
    ];
}
