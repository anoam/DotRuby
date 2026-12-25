using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ComplexArithmeticTests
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
        ("canonical", """
            $canonical_real = Complex(100, 200)
            $canonical_imag = Complex(300, 400)
            $canonical_combined = Complex(500, 600)
            $opening_source = nil
            $open_at = 0
            left = Complex(10, 20)
            right = Complex(1, 2)

            class Integer
              def +(other)
                if self == $open_at
                  $opened_class = class << $opening_source
                    self
                  end
                end
                puts [:plus, self, other.class].inspect
                case self
                when 10
                  $canonical_real
                when 20
                  $canonical_imag
                when 200
                  $canonical_combined
                else
                  501
                end
              end
              private :+
              def -(other)
                puts [:minus, self, other].inspect
                -500
              end
              private :-
            end

            $opening_source = left
            result = left + right
            puts [result.real, result.imag, ($opened_class === result)].inspect

            $opening_source = Complex(10, 20)
            $open_at = 10
            result = $opening_source + right
            puts [result.real, result.imag, ($opened_class === result)].inspect

            class Integer
              def -(other)
                puts [:minus_override, self, other].inspect
                :component
              end
              private :-
            end
            result = left - Complex(0, 0)
            puts [result.real, result.imag, result.frozen?].inspect
            """, """
            [:plus, 10, Integer]
            [:plus, 20, Integer]
            [:plus, 200, Complex]
            [:plus, 0, Integer]
            [:minus, 100, 600]
            [-500, 501, false]
            [:plus, 10, Integer]
            [:plus, 20, Integer]
            [:plus, 200, Complex]
            [:plus, 0, Integer]
            [:minus, 100, 600]
            [-500, 501, true]
            [:minus_override, 10, 0]
            [:minus_override, 20, 0]
            [:component, :component, true]
            """ + "\n"),
        ("components", """
            wide = 2 ** 100
            real = Rational(2, 3)
            imag = Rational(3, 5)
            x = Complex(real, imag)
            y = Complex(wide, -0.5)
            [x + y, x - y, y + x, y - x, 9 + x, 9 - x, Rational(1, 2) + x,
             0.5 - x, x + 7, x - 7].each do |result|
              puts [result.real, result.imag, result.class, result.frozen?].inspect
            end
            puts [(x + 7).imag.equal?(imag), (x - 7).imag.equal?(imag)].inspect
            float = Complex(real, -0.0)
            zero = Complex(0, 0)
            sum = float + zero
            difference = float - zero
            reversed_sum = zero + float
            puts [sum.real.equal?(real), difference.real.equal?(real), reversed_sum.real.equal?(real),
                  1.0 / sum.imag, 1.0 / difference.imag, 1.0 / reversed_sum.imag].inspect
            puts [1 + 2.5, 1 - 2.5, Rational(1, 2) + Rational(3, 5)].inspect
            """, """
            [(3802951800684688204490109616130/3), 0.09999999999999998, Complex, true]
            [(-3802951800684688204490109616126/3), 1.1, Complex, true]
            [(3802951800684688204490109616130/3), 0.09999999999999998, Complex, true]
            [(3802951800684688204490109616126/3), -1.1, Complex, true]
            [(29/3), (3/5), Complex, true]
            [(25/3), (-3/5), Complex, true]
            [(7/6), (3/5), Complex, true]
            [-0.16666666666666663, (-3/5), Complex, true]
            [(23/3), (3/5), Complex, true]
            [(-19/3), (3/5), Complex, true]
            [true, true]
            [true, true, true, -Infinity, -Infinity, -Infinity]
            [3.5, -1.5, (11/10)]
            """ + "\n"),
        ("dispatch", """
            class ComplexTerms
              def initialize(left, right, source)
                @left = left
                @right = right
                @source = source
              end
              def coerce(received)
                puts [:coerce, received.equal?(@source)].inspect
                [@left, @right]
              end
              private :coerce
            end
            class PrivateComponent
              def +(right)
                puts [:private_plus, right].inspect
                :sum
              end
              private :+
              def -(right)
                puts [:private_minus, right].inspect
                :difference
              end
              private :-
            end
            class MarkedReal < Numeric
              def real?
                puts :real_probe
                nil
              end
              private :real?
            end

            x = Complex(3, -0.0)
            terms = ComplexTerms.new(PrivateComponent.new, :marker, x)
            puts (x + terms)
            puts (x - terms)
            operand = MarkedReal.new
            promoted, original = x.coerce(operand)
            puts [promoted.real.equal?(operand), promoted.imag, original.equal?(x)].inspect
            result = Complex(0, -0.0) + operand
            puts [result.real.equal?(operand), 1.0 / result.imag].inspect

            class Complex
              def coerce(other)
                puts [:scalar_coerce, other.class].inspect
                [20, 2]
              end
              private :coerce
              def +(other)
                raise 'unexpected current Complex#+'
              end
            end
            result = 2 + x
            puts [result.real, 1.0 / result.imag].inspect
            puts [(2 ** 100) + x, 2 - x, 2.0 + x, Rational(1, 2) + x].inspect
            """, """
            [:coerce, true]
            [:private_plus, :marker]
            sum
            [:coerce, true]
            [:private_minus, :marker]
            difference
            real_probe
            [true, 0, true]
            real_probe
            [true, -Infinity]
            [5, -Infinity]
            [:scalar_coerce, Integer]
            [:scalar_coerce, Integer]
            [:scalar_coerce, Float]
            [:scalar_coerce, Rational]
            [22, 18, 22, 22]
            """ + "\n"),
        ("errors", """
            class MissingTerms
            end
            class InvalidTerms
              def coerce(other)
                nil
              end
              private :coerce
            end

            x = Complex(1, 2)
            [MissingTerms.new, InvalidTerms.new, :tag].each do |term|
              begin
                x + term
              rescue TypeError => error
                puts [error.message, error.message.encoding.name].inspect
              end
            end
            begin
              x.coerce(nil)
            rescue TypeError => error
              puts [error.message, error.message.encoding.name].inspect
            end

            class ArgumentError
              def initialize(message)
                begin
                  puts yield
                rescue LocalJumpError
                  puts :no_block
                end
                super(message)
              end
            end
            def failed_calls(x)
              begin
                x.+() { :plus }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
              begin
                x.-(1, extra: true) { :minus }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
              begin
                x.coerce() { :coerce }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
            end
            failed_calls(x) { :outer }
            result = x.+(3, **{}) { raise }
            puts [result.real, result.imag].inspect
            """, """
            ["MissingTerms can't be coerced into Complex", "ASCII-8BIT"]
            ["coerce must return [x, y]", "ASCII-8BIT"]
            [":tag can't be coerced into Complex", "ASCII-8BIT"]
            ["NilClass can't be coerced into Complex", "ASCII-8BIT"]
            plus
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT"]
            minus
            ["wrong number of arguments (given 2, expected 1)", "ASCII-8BIT"]
            coerce
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT"]
            [4, 2]
            """ + "\n"),
        ("result-class", """
            class DerivedComplex < Complex
            end

            x = DerivedComplex.rect(2, 0)
            eigen = class << x
              self
            end
            sum = x + 1
            difference = x - 1
            reverse = 1 - x
            pair = x.coerce(3)
            same = x.coerce(sum)
            [sum, difference, reverse, pair[0]].each do |value|
              puts [value.class.equal?(DerivedComplex), (eigen === value), value.frozen?,
                    Complex(value).equal?(value), value.real, value.imag].inspect
            end
            puts [pair[1].equal?(x), same[0].equal?(sum), same[1].equal?(x)].inspect

            next_sum = sum + 1
            next_eigen = class << next_sum
              self
            end
            sum_eigen = class << sum
              self
            end
            puts [sum_eigen.equal?(eigen), sum_eigen.superclass.equal?(eigen),
                  next_eigen.superclass.equal?(eigen), sum_eigen.frozen?].inspect
            """, """
            [true, true, true, false, 3, 0]
            [true, true, true, false, 1, 0]
            [true, true, true, false, -1, 0]
            [true, true, true, false, 3, 0]
            [true, true, true]
            [false, true, true, true]
            """ + "\n")
    ];
}
