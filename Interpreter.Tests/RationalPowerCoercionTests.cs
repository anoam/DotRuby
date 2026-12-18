using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalPowerCoercionTests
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
            class Operand
              def ==(x); raise; end
              def coerce(x)
                yield
              rescue LocalJumpError
                puts x.equal?($base)
                [self, x]
              end
              private :coerce
              def **(y)
                yield
              rescue LocalJumpError
                [:called, y]
              end
              private :**
            end
            v = Operand.new
            [0r, 1r, Rational(2, 5)].each do |x|
              $base = x
              puts x.**(v) { raise }.inspect
            end
            class Operand
              def **(y); throw :out, y; end
            end
            puts catch(:out) { $base ** v }.inspect
            class Operand
              def coerce(x); [x, -2]; end
            end
            puts ($base ** v).inspect
            """, """
            true
            [:called, (0/1)]
            true
            [:called, (1/1)]
            true
            [:called, (2/5)]
            true
            (2/5)
            (25/4)
            """ + "\n"),
        ("errors", """
            class Bad
              def coerce(x); $pair; end
            end
            def probe(*args)
              puts 1r.**(*args) { :callee }
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            v = Bad.new
            probe
            probe(v, v)
            probe(nil)
            [nil, false, [1], [1, 2, 3]].each do |pair|
              $pair = pair
              probe(v)
            end
            class Bad
              def coerce(x); raise ArgumentError, "custom"; end
            end
            probe(v)
            """, """
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            TypeError
            nil can't be coerced into Rational
            ASCII-8BIT
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            ArgumentError
            custom
            UTF-8
            """ + "\n"),
        ("numeric", """
            class Exponent < Numeric
              def ==(n)
                puts [:equal, n].inspect
                $zero
              end
              private :==
              def <(n)
                puts [:less, n].inspect
                $negative
              end
              private :<
              def zero?; raise; end
              def negative?; raise; end
              def coerce(x)
                puts [:coerce, x].inspect
                [3, 4]
              end
            end
            v = Exponent.new
            def power(x, n)
              y = x.**(n) { raise }
              puts [y, y.equal?(x)].inspect
            rescue StandardError => e
              puts e.class, e.message
            end
            $zero = :truthy
            power(0r, v)
            power(2r, v)
            $zero = nil
            power(1r, v)
            power(0r, v)
            $negative = :truthy
            power(0r, v)
            power(-1r, v)
            class Exponent
              def ==(n); throw :leave, :equal_exit; end
            end
            puts catch(:leave) { 1r ** v }
            """, """
            [:equal, 0]
            [(1/1), false]
            [:equal, 0]
            [(1/1), false]
            [:equal, 0]
            [(1/1), false]
            [:equal, 0]
            [:less, 0]
            [(0/1), false]
            [:equal, 0]
            [:less, 0]
            ZeroDivisionError
            divided by 0
            [:equal, 0]
            [:coerce, (-1/1)]
            [81, false]
            equal_exit
            """ + "\n")
    ];
}
