using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue IntegerFdiv(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (other.IsInteger)
        {
            if (other.Integer.IsZero)
                return IntegerFloatQuotient(receiver, 0.0, block);

            // rb_int_fdiv_double preserves both representations for coprime values.
            // Moving a negative sign to the numerator would also change signed shifts.
            var gcd = BigInteger.GreatestCommonDivisor(receiver.Integer, other.Integer);
            if (!gcd.IsOne)
            {
                receiver = RubyValue.FromInteger(receiver.Integer / gcd, integerClass);
                other = RubyValue.FromInteger(other.Integer / gcd, integerClass);
            }
            return new RubyFloat(floatClass, RubyFloat.ReducedIntegerQuotient(receiver, other));
        }
        if (other.Reference is RubyFloat floating)
            return IntegerFloatQuotient(receiver, floating.Value, block);

        var quotient = CoerceBinaryArithmetic(receiver, other, "fdiv", block);
        return new RubyFloat(floatClass, ImplicitDouble(quotient, block));
    }

    private RubyFloat IntegerFloatQuotient(RubyValue receiver, double divisor, RubyBlock? block)
    {
        if (receiver.IsSmallInteger)
            return FloatQuotient(receiver.SmallInteger, divisor);

        // rb_big_fdiv_double returns even a signaling NaN without dividing.
        if (double.IsNaN(divisor))
            return new RubyFloat(floatClass, divisor);
        var dividend = RubyFloat.FromInteger(receiver.Integer);
        if (double.IsFinite(dividend))
            return FloatQuotient(dividend, divisor);

        // CRuby 3.3.14 big_fdiv_float divides by the signed significand when the
        // dividend overflows. Decoding infinity raises FloatDomainError.
        if (divisor == 0.0)
            throw ZeroDivisionError(block);
        var (significand, exponent) = DecodeFloat(divisor, block);
        return new RubyFloat(floatClass, RubyFloat.ScaledQuotient(receiver.Integer, significand, exponent));
    }

    private double ImplicitDouble(RubyValue value, RubyBlock? block)
    {
        // object.c rb_num2dbl converts the two Rational components independently.
        if (value.Reference is RubyRational ratio)
            return IntegerToDouble(ratio.Numerator) / IntegerToDouble(ratio.Denominator);
        if (value.Reference is RubyString || value.Reference == nil || value.Reference == rubyTrue ||
            value.Reference == rubyFalse)
        {
            var source = value.Reference is RubyString ? "string" : CoerceOperandName(value);
            throw CreateBinaryMessageError(typeErrorClass, $"no implicit conversion to float from {source}", block);
        }
        return ((RubyFloat)NumericCoercionFloat(value).Reference!).Value;
    }
}
