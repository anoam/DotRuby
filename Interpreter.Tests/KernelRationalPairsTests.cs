using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelRationalPairsTests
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
        ("errors", """
            class Empty
              def to_r
                puts :empty
                nil
              end
            end
            class Wrong
              def to_r
                puts :wrong
                false
              end
            end
            class Broken
              def to_r
                raise "broken"
              end
            end
            def check
              puts yield.inspect
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check { Rational(Empty.new, Wrong.new) }
            check { Rational(:absent, Empty.new) }
            check { Kernel.Rational(1, Broken.new) }
            check { Rational(Broken.new, "bad") }
            check { Rational(nil, Wrong.new) }
            check { Rational(1, 2, Wrong.new) }
            """, """
            empty
            wrong
            TypeError
            can't convert Wrong to Rational (Wrong#to_r gives FalseClass)
            ASCII-8BIT
            empty
            TypeError
            not an integer
            ASCII-8BIT
            RuntimeError
            broken
            UTF-8
            ArgumentError
            invalid value for convert(): "bad"
            ASCII-8BIT
            TypeError
            can't convert nil into Rational
            ASCII-8BIT
            ArgumentError
            wrong number of arguments (given 3, expected 1..2)
            ASCII-8BIT
            """ + "\n"),
        ("numeric", """
            class Left < Numeric
              def integer?
                raise "unexpected"
              end
              def to_r
                throw :stop, :ignored
              end
              def /(x)
                yield
              rescue LocalJumpError
                throw :stop, [:divided, x.class]
              end
              private :/
            end
            class Right < Numeric
              def to_r
                raise "unexpected"
              end
              def integer?
                raise "unexpected"
              end
              def coerce(x)
                puts x.inspect
                [6, 2]
              end
              private :coerce
            end
            a = Left.new
            b = Right.new
            puts catch(:stop) { Rational(a, b) { raise } }.inspect
            puts catch(:stop) { Rational(a, 1).equal?(a) }
            puts Kernel.Rational(5, b)
            class Integer
              def to_r
                :bad
              end
              def /(x)
                :current
              end
            end
            puts Rational(3, b)
            """, """
            [:divided, Right]
            true
            (5/1)
            3
            3
            current
            """ + "\n"),
        ("order", """
            class Fraction
              def initialize(name, n)
                @name = name
                @n = n
              end
              def respond_to?(*args)
                puts [@name, args].inspect
                true
              end
              def to_r
                yield
              rescue LocalJumpError
                puts @name
                Rational(@n, 7)
              end
            end
            class Count
              def to_int
                puts :fallback
                -3
              end
              private :to_int
            end
            a = Fraction.new(:left, 4)
            b = Fraction.new(:right, 2)
            puts Kernel.Rational(a, b) { raise }.inspect
            puts Rational(a, Count.new).inspect
            puts Rational(Count.new, Count.new).inspect
            class Unit
              def ==(arg)
                puts arg
                :yes
              end
              private :==
              def to_r
                raise "unexpected"
              end
            end
            x = Rational(5, 6)
            puts Rational(x, Unit.new).equal?(x)
            """, """
            [:left, [:to_r]]
            [:right, [:to_r]]
            [:left, [:to_r, true]]
            left
            [:right, [:to_r, true]]
            right
            (2/1)
            [:left, [:to_r]]
            fallback
            [:left, [:to_r, true]]
            left
            (-4/21)
            fallback
            fallback
            (1/1)
            1
            true
            """ + "\n")
    ];
}
