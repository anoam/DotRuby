using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class InheritedNumericModuloTests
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
            class Dividend < Numeric
              def div(other)
                yield
              rescue LocalJumpError
                puts :div, other.class
                :quotient
              end
              def -(value)
                puts :subtract, value
                self
              end
              private :div
              private :-
            end
            class Divisor
              def *(value)
                puts :multiply, value
                :product
              end
              private :*
            end
            x = Dividend.new
            puts x.modulo(Divisor.new) { raise "forwarded" }.equal?(x)
            puts (x % Divisor.new).equal?(x)
            class Divisor
              def *(value); raise "multiply failed"; end
            end
            begin
              x.modulo(Divisor.new)
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            div
            Divisor
            multiply
            quotient
            subtract
            product
            true
            div
            Divisor
            multiply
            quotient
            subtract
            product
            true
            div
            Divisor
            multiply failed
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            def check(*args)
              puts Rational(2, 3).modulo(*args) { :block }
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check
            check(1, 2)
            check(0)
            check(-0.0)
            check(Rational(0))
            """, """
            block
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            block
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            """ + "\n"),
        ("rational", """
            x = Rational(7, 4)
            puts (x % Rational(1, 7)).inspect, x.modulo(-1).inspect
            puts ((-x) % 1).inspect, (-x).remainder(1).inspect
            puts x.modulo(1.0) == 0.75, (2 % Rational(2, 3)).inspect
            n = 2 ** 100
            puts (Rational(n - 1, n) % 1).inspect
            class Numeric
              def %(other); :changed; end
            end
            puts x % 2, x.modulo(1).inspect, 7 % 2, 7.5 % 2
            """, """
            (1/28)
            (-1/4)
            (1/4)
            (-3/4)
            true
            (0/1)
            (1267650600228229401496703205375/1267650600228229401496703205376)
            changed
            (3/4)
            1
            1.5
            """ + "\n"),
        ("recursion", """
            class Recursive < Numeric
              def to_s; "x"; end
              def div(other)
                puts :div
                return 3 if @done
                if @again
                  @done = true
                  return modulo(other)
                end
                @again = true
                self % other
              end
              def -(value); 11 - value; end
            end
            x = Recursive.new
            begin
              puts x.modulo(3)
            rescue NameError => e
              puts e.class, e.message, e.message.encoding.name
            end
            puts x.modulo(3)
            class Retry < Numeric
              def div(other); 4; end
              def -(value)
                return value if @called
                @called = true
                self % 3
              end
            end
            puts Retry.new % 3
            """, """
            div
            div
            NameError
            x.div(3)
            ASCII-8BIT
            div
            2
            12
            """ + "\n")
    ];
}
