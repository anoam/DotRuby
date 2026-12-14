using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerDivTests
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
        ("quotient", """
            edge = 2 ** 62
            big = 2 ** 80
            root = Integer.sqrt(big)
            puts [13.div(5), 13.div(-5), (-13).div(5), (-13).div(-5), (-15).div(5)].inspect
            puts [(-edge).div(-1), big.div(-3), (-big).div(big+1), 7.div(-big), big.div(-big)].inspect
            puts [big.div(1).equal?(big), root.div(1).equal?(root), root.div(1).equal?(2**40)].inspect
            puts [(7 / -2.5), 7.div(-2.5), 1.div(0.1), root.div(-2.5), (2**40).div(-2.5)].inspect
            puts [big.div(-1.0e30), big.div(-0.5), (big+1).div(1.0), big.div(-Float::INFINITY)].inspect
            class Integer
              def /(x); raise "unexpected /"; end
              def to_f; raise "unexpected to_f"; end
            end
            class Float
              def coerce(x); raise "unexpected coerce"; end
              def floor; raise "unexpected floor"; end
            end
            puts 7.div(-2, **{}) { raise "unused" }, 7.div(-2.5), big.div(-2.5)
            """, """
            [2, -3, -3, 2, -3]
            [4611686018427387904, -402975273204876391568726, -1, -1, -1]
            [false, false, true]
            [-2.8, -3, 10, -439804651110, -439804651111]
            [0, -2417851639229258349412352, 1208925819614629174706176, 0]
            -4
            -3
            -483570327845851696726016
            """ + "\n"),
        ("errors", """
            class ZeroDivisionError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            class FloatDomainError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            class ArgumentError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            def check(x, *args)
              puts x.div(*args) { :inner }
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check(5) { :outer }
            check(5, 1, 2)
            check(5, 0)
            check(5, -0.0)
            check(2**1100, 0.0)
            check(2**80, Float::NAN)
            check(1, Float::MIN / 4.0)
            check(-(2**1100), 1.0)
            class Integer
              def div; raise "wrong arity"; end
              private :div
            end
            begin
              puts (2**80..2**81).size { :range }
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            inner
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            inner
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            inner
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            inner
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            inner
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            inner
            FloatDomainError
            NaN
            ASCII-8BIT
            inner
            FloatDomainError
            Infinity
            ASCII-8BIT
            inner
            FloatDomainError
            -Infinity
            ASCII-8BIT
            range
            wrong number of arguments (given 1, expected 0)
            """ + "\n"),
        ("coercion", """
            class Pair
              def coerce(x)
                yield
              rescue LocalJumpError
                [self, x]
              end
              private :coerce
              def div(x)
                yield
              rescue LocalJumpError
                [:quotient, x]
              end
              private :div
            end
            def quotient(x, y)
              puts x.div(y) { raise "forwarded" }.inspect
            rescue StandardError => e
              puts e.class, e.message
            end
            pair = Pair.new
            quotient(2**80, pair)
            quotient(5, :value)
            class Pair
              def coerce(x); [x]; end
            end
            quotient(7, pair)
            class Pair
              def coerce(x); raise "coerce failed"; end
            end
            quotient(5, pair)
            class Pair
              def coerce(x); [x, -2]; end
            end
            quotient(7, pair)
            class Integer
              def div(x); [:replaced, x.class]; end
            end
            quotient(7, pair)
            """, """
            [:quotient, 1208925819614629174706176]
            TypeError
            :value can't be coerced into Integer
            TypeError
            coerce must return [x, y]
            RuntimeError
            coerce failed
            -4
            [:replaced, Pair]
            """ + "\n")
    ];
}
