namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ComplexEquals(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var left = (RubyComplex)receiver.Reference!;
        if (other.Reference is RubyComplex right)
            return Boolean(ComplexComponentsEqual(left.Real, right.Real, block) &&
                ComplexComponentsEqual(left.Imaginary, right.Imaginary, block));

        if (IsRealForComplex(other))
        {
            return Boolean(ComplexComponentsEqual(left.Real, other, block) &&
                (left.Imaginary.Reference is RubyFloat floating
                    ? floating.Value == 0.0
                    : IsComplexExactZero(left.Imaginary)));
        }

        return ReverseNativeEqual(other, receiver);
    }

    private bool IsRealForComplex(RubyValue value)
    {
        if (IsBuiltInReal(value)) return true;
        if (!IsAncestor(value.GetClass(integerClass), integerClass.Superclass!)) return false;
        // f_real_p converts the VALUE to a C bool: only Qfalse is zero.
        return InvokeRangeMethod(value, "real?", [], null, null, null, null, initializeArityError: true)
            .Reference != rubyFalse;
    }

    private RubyValue ComplexEql(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var left = (RubyComplex)receiver.Reference!;
        // CLASS_OF compares the raw classes of the stored components, including
        // any attached singleton class, before rb_equal compares the Complex values.
        return Boolean(other.Reference is RubyComplex right &&
            GetLookupClass(left.Real) == GetLookupClass(right.Real) &&
            GetLookupClass(left.Imaginary) == GetLookupClass(right.Imaginary) &&
            NativeEqual(receiver, other));
    }

    private bool ComplexComponentsEqual(RubyValue left, RubyValue right, RubyBlock? block)
    {
        if (left.IsSmallInteger && right.IsSmallInteger)
            return left.SmallInteger == right.SmallInteger;
        if (left.Reference is RubyFloat || right.Reference is RubyFloat)
            return ComplexComparisonDouble(left, block) == ComplexComparisonDouble(right, block);
        return NativeEqual(left, right);
    }

    private double ComplexComparisonDouble(RubyValue value, RubyBlock? block)
    {
        if (value.IsInteger) return IntegerToDouble(value);
        if (value.Reference is RubyFloat floating) return floating.Value;
        // NUM2DBL converts each Rational term separately before dividing.
        if (value.Reference is RubyRational ratio)
            return IntegerToDouble(ratio.Numerator) / IntegerToDouble(ratio.Denominator);

        var converted = RequiredConversion(value, "Float", "to_f", block, implicitConversion: false);
        return converted.Reference is RubyFloat result ? result.Value
            : throw ConversionMismatch(value, "Float", "to_f", converted, block);
    }
}
