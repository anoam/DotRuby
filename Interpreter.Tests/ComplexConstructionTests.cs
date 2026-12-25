using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ComplexConstructionTests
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
        ("binding", """
            z = Kernel.Complex(5, 6, exception: false) { raise }
            puts [z.rect, Complex(7, **{}).imag, Complex.rectangular(8, **{}).imag,
                  Kernel.Complex(nil, exception: false), z.real(**{}) { raise }].inspect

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

            def bad_calls(z)
              begin
                Complex() { :inner }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
              begin
                Kernel.Complex(1, 2, 3, exception: false) { :inner }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
              begin
                Complex.rect(1, 2, extra: true) { :inner }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
              begin
                z.imag(42, extra: true) { :inner }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
              begin
                Complex(1, extra: true) { :inner }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
            end

            bad_calls(z) { :outer }
            begin
              Kernel.Complex(1, nil)
            rescue TypeError => error
              puts [error.message, error.message.encoding.name].inspect
            end
            begin
              Complex.rect(nil)
            rescue TypeError => error
              puts [error.message, error.message.encoding.name].inspect
            end
            """, """
            [[5, 6], 0, 0, nil, 5]
            inner
            ["wrong number of arguments (given 0, expected 1..2)", "ASCII-8BIT"]
            inner
            ["wrong number of arguments (given 3, expected 1..2)", "ASCII-8BIT"]
            inner
            ["wrong number of arguments (given 3, expected 1..2)", "ASCII-8BIT"]
            inner
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            inner
            ["unknown keyword: :extra", "ASCII-8BIT"]
            ["can't convert nil into Complex", "ASCII-8BIT"]
            ["not a real", "ASCII-8BIT"]
            """ + "\n"),
        ("construction", """
            wide = 2 ** 100
            fraction = Rational(3, 5)
            square_root = Integer.sqrt(2 ** 100)
            negative_zero = -0.0
            nan = Float::NAN

            z = Complex(fraction, negative_zero) { raise }
            puts [z.class.equal?(Complex), Complex.superclass.equal?(Numeric),
                  z.is_a?(Numeric), z.real.equal?(fraction), z.imag.equal?(negative_zero),
                  z.imaginary.equal?(negative_zero), 1.0 / z.imag, z.real?,
                  z.frozen?, z.freeze.equal?(z)].inspect
            one = Kernel.Complex(wide)
            puts [one.real.equal?(wide), one.imag, one.imag.class, one.real?,
                  Complex(one).equal?(one), Kernel.Complex(z).equal?(z),
                  Complex(wide).equal?(Complex(wide))].inspect
            rect = Complex.rect(nan, square_root)
            puts [rect.real.equal?(nan), rect.imag.equal?(square_root), rect.frozen?].inspect
            rect2 = Complex.rectangular(7.5, fraction)
            arr = rect2.rect
            arr.clear
            puts [rect2.rectangular, rect2.rect.equal?(arr), rect2.rect.equal?(rect2.rectangular)].inspect
            """, """
            [true, true, true, true, true, true, -Infinity, false, true, true]
            [true, 0, Integer, false, true, true, false]
            [true, true, true]
            [[7.5, (3/5)], false, false]
            """ + "\n"),
        ("dispatch", """
            class DerivedComplex < Complex
            end
            z = DerivedComplex.rectangular(2, 3)
            puts [z.class.equal?(DerivedComplex), z.is_a?(Complex), z.frozen?, z.rect].inspect
            exact_zero = DerivedComplex.rect(2, Rational(0))
            float_zero = DerivedComplex.rect(2, -0.0)
            puts [Complex(z).equal?(z), Complex(float_zero).equal?(float_zero),
                  Complex(exact_zero).class.equal?(Complex), Complex(exact_zero).imag.class].inspect
            attached = Complex(12, Rational(0))
            class << attached
              self
            end
            converted = Complex(attached)
            puts [converted.equal?(attached), converted.imag.class].inspect
            puts [Complex.respond_to?(:new), Complex.respond_to?(:allocate),
                  DerivedComplex.respond_to?(:new), DerivedComplex.respond_to?(:allocate),
                  respond_to?(:Complex), respond_to?(:Complex, true),
                  Kernel.respond_to?(:Complex)].inspect

            class << Complex
              def rect(real)
                [:rect_override, real]
              end
            end
            class Complex
              def imag
                :imag_override
              end
              def set_tag
                @tag = 1
              end
              def inspect
                "custom"
              end
            end
            puts [Complex.rect(1), Complex.rectangular(1).real, z.imag, z.imaginary].inspect
            class Numeric
              def step
                :ordinary_numeric_step
              end
            end
            puts [1.real?, z.real?, z.is_a?(Comparable), z.respond_to?(:step), z.respond_to?(:div),
                  z.respond_to?(:%), z.respond_to?(:positive?), z.respond_to?(:<),
                  z.respond_to?(:between?)].inspect
            begin
              z.set_tag
            rescue FrozenError => e
              puts [e.receiver.equal?(z), z.instance_variables.empty?].inspect
            end
            """, """
            [true, true, true, [2, 3]]
            [true, true, true, Integer]
            [false, Integer]
            [false, false, false, false, false, true, true]
            [[:rect_override, 1], 1, :imag_override, 3]
            [true, false, true, false, false, false, false, false, false]
            [true, true]
            """ + "\n"),
        ("frozen-source", """
            c = Complex(1.3, 3.1)
            puts c.frozen?
            """, """
            true
            """ + "\n")
    ];
}
