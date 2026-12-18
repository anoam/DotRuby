using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class InheritedNumericDivModTests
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
              def %(other); raise "unexpected percent"; end
              def modulo(other); raise "unexpected modulo"; end
              def div(other)
                yield
              rescue LocalJumpError
                puts :div
                :factor
              end
              def -(product)
                puts :minus, product
                :rest
              end
              def /(other)
                puts :divide
                self
              end
              def floor; :rounded; end
              private :div
              private :-
              private :/
              private :floor
            end
            class Divisor
              def *(factor)
                puts :times, factor
                :product
              end
              private :*
            end
            x = Dividend.new
            puts x.divmod(Divisor.new) { raise "forwarded" }.inspect
            class Dividend
              def -(product); raise "subtraction failed"; end
            end
            begin
              x.divmod(Divisor.new)
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            div
            times
            factor
            minus
            product
            divide
            [:rounded, :rest]
            div
            times
            factor
            subtraction failed
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            def check(*args)
              puts Rational(7, 4).divmod(*args) { :block }.inspect
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check
            check(1, 2)
            check(0)
            check(-0.0)
            check(Rational(0))
            class Rational
              def div(other); puts :custom; 42; end
            end
            check(0)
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
            custom
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            """ + "\n"),
        ("rational", """
            x = Rational(7, 4)
            a = x.divmod(Rational(1, 2)) { raise "unexpected yield" }
            b = x.divmod(Rational(1, 2))
            a[0] = :changed
            puts [a, b, a.equal?(b), x.divmod(-2), (-x).divmod(-2)].inspect
            puts x.divmod(Rational(-1, 2)).inspect, Rational(0).divmod(3).inspect
            puts x.divmod(-0.5).inspect, Rational(2 ** 64, 4).divmod(3).inspect
            puts 7.divmod(Rational(2, 3)).inspect
            class Numeric
              def divmod(y); :changed; end
            end
            puts x.divmod(2), 7.divmod(2).inspect, 7.5.divmod(2).inspect
            """, """
            [[:changed, (1/4)], [3, (1/4)], false, [-1, (-1/4)], [0, (-7/4)]]
            [-4, (-1/4)]
            [0, (0/1)]
            [-4, -0.25]
            [1537228672809129301, (1/1)]
            [10, (1/3)]
            changed
            [3, 1]
            [3, 1.5]
            """ + "\n"),
        ("recursion", """
            class Recursive < Numeric
              def to_s; "x"; end
              def /(other)
                @calls = (@calls || 0) + 1
                puts @calls
                return divmod(other)[0] if @calls == 2
                return div(other) if @calls == 4
                @calls
              end
              def -(product); 12 - product; end
            end
            x = Recursive.new
            begin
              puts x.divmod(3).inspect
            rescue NameError => e
              puts e.class, e.message, e.message.encoding.name
            end
            puts x.divmod(3).inspect
            """, """
            1
            2
            NameError
            x.div(3)
            ASCII-8BIT
            3
            4
            5
            [5, 3]
            """ + "\n")
    ];
}
