using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ComplexConversionTests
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
            z = Complex(2)
            class ArgumentError
              def initialize(message)
                puts [message.encoding.name, message, yield].inspect
                super(message)
              end
            end
            def rejected(z)
              [:to_i, :to_f, :to_r, :to_c, :to_s].each do |name|
                begin
                  z.send(name, :bad) { name }
                rescue ArgumentError => error
                  puts error.class
                end
              end
            end
            rejected(z) { :outer }
            puts [z.to_i(**{}) { raise }, z.to_f { raise }, z.to_r { raise },
                  z.to_c { raise }.equal?(z), z.to_s { raise }].inspect
            """, """
            ["ASCII-8BIT", "wrong number of arguments (given 1, expected 0)", :to_i]
            ArgumentError
            ["ASCII-8BIT", "wrong number of arguments (given 1, expected 0)", :to_f]
            ArgumentError
            ["ASCII-8BIT", "wrong number of arguments (given 1, expected 0)", :to_r]
            ArgumentError
            ["ASCII-8BIT", "wrong number of arguments (given 1, expected 0)", :to_c]
            ArgumentError
            ["ASCII-8BIT", "wrong number of arguments (given 1, expected 0)", :to_s]
            ArgumentError
            [2, 2.0, (2/1), true, "2+0i"]
            """ + "\n"),
        ("component-text", """
            class TextReal < Numeric
              def initialize(text)
                @text = text
              end
              def to_str
                puts :component_to_str
                @text
              end
              private :to_str
              def to_s
                raise 'unexpected component to_s'
              end
            end
            memo = "π"
            z = Complex(0, -0.0) + TextReal.new(memo)
            begin
              z.to_i
            rescue RangeError => error
              puts [error.message, error.message.encoding.name, memo].inspect
            end
            text = z.to_s
            puts [text.equal?(memo), text, text.encoding.name].inspect
            immutable = "frozen".freeze
            begin
              (Complex(0, 1) + TextReal.new(immutable)).to_i
            rescue FrozenError => error
              puts [error.receiver.equal?(immutable), immutable].inspect
            end

            $complex_component = " -12_34.50tail"
            class Rational
              def +(other)
                $complex_component
              end
            end
            through_string = Complex(Rational(2), 0) + 1
            class String
              def to_i(*args)
                raise 'unexpected String#to_i'
              end
              private :to_i
              def to_f
                raise 'unexpected String#to_f'
              end
              private :to_f
              def to_r
                :private_string_hook
              end
              private :to_r
            end
            puts [through_string.real, through_string.to_i, through_string.to_f, through_string.to_r].inspect
            """, """
            component_to_str
            ["can't convert π-0.0i into Integer", "UTF-8", "π-0.0i"]
            component_to_str
            [true, "π-0.0i-0.0i", "UTF-8"]
            component_to_str
            [true, "frozen"]
            [" -12_34.50tail", -1234, -1234.5, :private_string_hook]
            """ + "\n"),
        ("diagnostics", """
            values = [Complex(2, 1), Complex(2, 0.0), Complex(2, -0.0),
                      Complex(Float::NAN, Rational(-1, 2)), Complex(Rational(-2, 3), Float::INFINITY),
                      Complex(8, -Float::INFINITY), Complex(0, Float::NAN)]
            values.each do |z|
              [:to_i, :to_f, :to_r].each do |method|
                begin
                  z.send(method)
                rescue RangeError => error
                  puts [error.message, error.message.encoding.name].inspect
                end
              end
            end
            class Float
              def abs
                raise 'unexpected Float#abs'
              end
            end
            class Rational
              def abs
                raise 'unexpected Rational#abs'
              end
            end
            class Integer
              def abs
                raise 'unexpected Integer#abs'
              end
            end
            puts [Complex(2, -3).to_s, Complex(2, -0.0).to_s, Complex(2, Rational(-1, 2)).to_s].inspect
            """, """
            ["can't convert 2+1i into Integer", "ASCII-8BIT"]
            ["can't convert 2+1i into Float", "ASCII-8BIT"]
            ["can't convert 2+1i into Rational", "ASCII-8BIT"]
            ["can't convert 2+0.0i into Integer", "ASCII-8BIT"]
            ["can't convert 2+0.0i into Float", "ASCII-8BIT"]
            ["can't convert 2+0.0i into Rational", "ASCII-8BIT"]
            ["can't convert 2-0.0i into Integer", "ASCII-8BIT"]
            ["can't convert 2-0.0i into Float", "ASCII-8BIT"]
            ["can't convert 2-0.0i into Rational", "ASCII-8BIT"]
            ["can't convert NaN-1/2i into Integer", "ASCII-8BIT"]
            ["can't convert NaN-1/2i into Float", "ASCII-8BIT"]
            ["can't convert NaN-1/2i into Rational", "ASCII-8BIT"]
            ["can't convert -2/3+Infinity*i into Integer", "ASCII-8BIT"]
            ["can't convert -2/3+Infinity*i into Float", "ASCII-8BIT"]
            ["can't convert -2/3+Infinity*i into Rational", "ASCII-8BIT"]
            ["can't convert 8-Infinity*i into Integer", "ASCII-8BIT"]
            ["can't convert 8-Infinity*i into Float", "ASCII-8BIT"]
            ["can't convert 8-Infinity*i into Rational", "ASCII-8BIT"]
            ["can't convert 0+NaN*i into Integer", "ASCII-8BIT"]
            ["can't convert 0+NaN*i into Float", "ASCII-8BIT"]
            ["can't convert 0+NaN*i into Rational", "ASCII-8BIT"]
            ["2-3i", "2-0.0i", "2-1/2i"]
            """ + "\n"),
        ("format-overrides", """
            bad = Complex(5, 6)
            class RangeError
              def initialize(message)
                puts [message.encoding.name, message.bytes].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :no_error_block
                end
                super(message)
              end
            end
            class ArgumentError
              def initialize(message)
                puts [message.encoding.name, message].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :no_argument_block
                end
                super(message)
              end
            end
            class Complex
              def to_s
                begin
                  yield
                rescue LocalJumpError
                  puts :no_format_block
                end
                "é"
              end
              private :to_s
            end
            begin
              bad.to_i { :conversion_block }
            rescue RangeError => error
              puts error.class
            end
            class Complex
              def to_s
                "\xff".b
              end
            end
            begin
              bad.to_f
            rescue RangeError => error
              puts error.class
            end
            class Complex
              def to_s
                "a\0\xff".b
              end
            end
            begin
              bad.to_r { :nul_block }
            rescue ArgumentError => error
              puts error.class
            end
            class Complex
              def to_s
                raise "format stopped"
              end
            end
            begin
              bad.to_r
            rescue RuntimeError => error
              puts [error.class, error.message].inspect
            end
            """, """
            no_format_block
            ["UTF-8", [99, 97, 110, 39, 116, 32, 99, 111, 110, 118, 101, 114, 116, 32, 195, 169, 32, 105, 110, 116, 111, 32, 73, 110, 116, 101, 103, 101, 114]]
            conversion_block
            RangeError
            ["ASCII-8BIT", [99, 97, 110, 39, 116, 32, 99, 111, 110, 118, 101, 114, 116, 32, 255, 32, 105, 110, 116, 111, 32, 70, 108, 111, 97, 116]]
            no_error_block
            RangeError
            ["ASCII-8BIT", "string contains null byte"]
            nul_block
            ArgumentError
            [RuntimeError, "format stopped"]
            """ + "\n"),
        ("values", """
            fraction = Rational(-5, 2)
            wide = 2 ** 100
            ratio_zero = Complex(fraction, Rational(0))
            integer_zero = Complex(wide)
            float_real = Complex(-0.0, 0)
            puts [ratio_zero.to_i, ratio_zero.to_f, ratio_zero.to_r.equal?(fraction),
                  ratio_zero.to_c.equal?(ratio_zero), integer_zero.to_i.equal?(wide),
                  integer_zero.to_f, 1.0 / float_real.to_f, float_real.to_r].inspect
            puts Complex(1, -0.0).to_c.frozen?
            class Integer
              def to_i
                begin
                  yield
                rescue LocalJumpError
                  :current_to_i
                end
              end
              private :to_i
              def to_f
                :current_to_f
              end
              private :to_f
              def to_r
                :current_to_r
              end
              private :to_r
            end
            puts [integer_zero.to_i(**{}) { raise 'forwarded' }, integer_zero.to_f, integer_zero.to_r].inspect
            """, """
            [-2, -2.5, true, true, true, 1.2676506002282294e+30, -Infinity, (0/1)]
            true
            [:current_to_i, :current_to_f, :current_to_r]
            """ + "\n")
    ];
}
