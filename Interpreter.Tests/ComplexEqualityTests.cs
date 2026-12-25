using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ComplexEqualityTests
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
        ("binary64", """
            wide = 9_007_199_254_740_993
            rounded = 9_007_199_254_740_992.0
            divisor = wide + 1
            ratio = Rational(wide, divisor)
            quotient = ratio.to_f
            split = wide.to_f / divisor.to_f
            huge = 2 ** 1200
            overflow_ratio = Rational(huge + 1, huge + 3)
            puts [Complex(wide) == rounded, rounded == Complex(wide), wide == rounded,
                  Complex(ratio) == quotient, Complex(ratio) == split, ratio == quotient,
                  Complex(overflow_ratio) == Complex(1.0), overflow_ratio == 1.0].inspect

            class Integer
              def real?
                raise 'unexpected Integer#real?'
              end
              def to_f
                raise 'unexpected Integer#to_f'
              end
            end
            class Rational
              def real?
                raise 'unexpected Rational#real?'
              end
              def to_f
                raise 'unexpected Rational#to_f'
              end
            end
            class Float
              def real?
                raise 'unexpected Float#real?'
              end
              def ==
                raise 'unexpected Float#=='
              end
            end
            puts [Complex(wide) == rounded, Complex(split) == ratio, Complex(ratio) == split].inspect
            """, """
            [true, true, false, false, true, true, false, true]
            [true, true, true]
            """ + "\n"),
        ("dispatch", """
            class DispatchedReal < Numeric
              def initialize(flag)
                @flag = flag
              end
              def real?
                puts [:real, @flag].inspect
                @flag
              end
              def to_f
                puts :to_f
                2.0
              end
              def ==(other)
                puts [:reverse, other.class].inspect
                nil
              end
              private :real?
              private :to_f
              private :==
            end
            class DispatchedObject
              def real?
                raise 'unexpected real?'
              end
              def ==(other)
                puts [:reverse_object, other.class].inspect
                0
              end
              private :==
            end
            float = Complex(2.0, 0)
            puts (float == DispatchedReal.new(false))
            puts (float == DispatchedReal.new(nil))
            puts (float == DispatchedReal.new(:yes))
            puts (float == DispatchedObject.new)

            class Integer
              def ==(other)
                puts [:integer_equality, other.class].inspect
                :integer_match
              end
              private :==
            end
            puts (Complex(2, 0) == DispatchedReal.new(true))
            puts (Complex(1, 0) == Complex(2, 0))
            wide = 2 ** 100
            puts (Complex(wide, 0) == Complex(wide + 1, 0))

            class Complex
              def ==(other)
                puts [:complex_equal, other.class].inspect
                0
              end
              private :==
            end
            puts [float.eql?(Complex(3.0, 0)), float.eql?(Complex(3, 0)), float.eql?(float)].inspect
            puts [float.respond_to?(:==), float.respond_to?(:==, true), float.respond_to?(:eql?)].inspect
            """, """
            [:real, false]
            [:reverse, Complex]
            false
            [:real, nil]
            to_f
            true
            [:real, :yes]
            to_f
            true
            [:reverse_object, Complex]
            true
            [:real, true]
            [:integer_equality, DispatchedReal]
            true
            false
            [:integer_equality, Integer]
            true
            [:complex_equal, Complex]
            [true, false, true]
            [false, true, true]
            """ + "\n"),
        ("errors", """
            z = Complex(2.0, 0)
            class MissingFloatConversion < Numeric
            end
            class InvalidFloatConversion < Numeric
              def to_f
                nil
              end
              private :to_f
            end
            [MissingFloatConversion.new, InvalidFloatConversion.new].each do |op|
              begin
                puts(z == op)
              rescue TypeError => error
                puts [error.message, error.message.encoding.name].inspect
              end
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
            def failed_comparisons(z)
              begin
                z.==() { :inner_equal }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
              begin
                z.eql?(2, extra: true) { :inner_eql }
              rescue ArgumentError => error
                puts [error.message, error.message.encoding.name].inspect
              end
            end
            failed_comparisons(z) { :outer }
            puts [z.==(2, **{}) { raise }, z.eql?(Complex(2.0, 0), **{}) { raise }].inspect
            """, """
            ["can't convert MissingFloatConversion into Float", "ASCII-8BIT"]
            ["can't convert InvalidFloatConversion to Float (InvalidFloatConversion#to_f gives NilClass)", "ASCII-8BIT"]
            inner_equal
            ["wrong number of arguments (given 0, expected 1)", "ASCII-8BIT"]
            inner_eql
            ["wrong number of arguments (given 2, expected 1)", "ASCII-8BIT"]
            [true, true]
            """ + "\n"),
        ("values", """
            int = Complex(1, 0)
            flt = Complex(1.0, -0.0)
            zero = Complex(1.0, +0.0)
            ratio = Complex(Rational(1), Rational(0))
            nonzero = Complex(1, 1)
            nan = Complex(Float::NAN, 0)
            puts [int == flt, int.eql?(flt), flt == zero, flt.eql?(zero),
                  int == ratio, int.eql?(ratio), int == Rational(1), Rational(1) == int,
                  flt == 1, 1 == flt, flt == 1.0, 1.0 == flt,
                  nonzero == 1, 1 == nonzero, int.eql?(1), nan == nan, nan.eql?(nan),
                  nan == Complex(Float::NAN, 0), nan.eql?(Complex(Float::NAN, 0))].inspect

            class DerivedComplex < Complex
            end
            derived = DerivedComplex.rect(1, 0)
            puts [derived == int, int.eql?(derived), derived.eql?(int)].inspect

            a = Rational(7, 11)
            b = Rational(7, 11)
            left = Complex(a, 0)
            right = Complex(b, 0)
            class Rational
              def eql?(other)
                raise 'unexpected component eql?'
              end
            end
            puts [left == right, left.eql?(right)].inspect
            class << a
              self
            end
            puts [left == right, left.eql?(right), left.eql?(left)].inspect
            """, """
            [true, false, true, true, true, false, true, true, true, true, true, true, false, false, false, false, true, false, false]
            [true, true, true]
            [true, true]
            [true, false, true]
            """ + "\n")
    ];
}
