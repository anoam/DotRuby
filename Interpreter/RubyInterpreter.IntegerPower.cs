using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue IntegerPow(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length == 1)
            return IntegerPower(receiver, arguments, block);
        if (arguments.Length != 2)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1..2)", block);
        if (!arguments[0].IsInteger)
            throw CreateBinaryMessageError(typeErrorClass,
                "Integer#pow() 2nd argument not allowed unless a 1st argument is integer", block);

        var exponent = arguments[0].Integer;
        if (exponent.Sign < 0)
            throw CreateBinaryMessageError(rangeErrorClass,
                "Integer#pow() 1st argument cannot be negative when 2nd argument specified", block);
        if (!arguments[1].IsInteger)
            throw CreateBinaryMessageError(typeErrorClass,
                "Integer#pow() 2nd argument not allowed unless all arguments are integers", block);

        // rb_int_powm checks the modulus type before this shortcut, but its value afterwards.
        if (receiver.Integer.IsZero && !exponent.IsZero)
            return RubyValue.FromInteger(0, integerClass);
        var modulus = arguments[1].Integer;
        if (modulus.IsZero)
            throw ZeroDivisionError(block);

        var remainder = BigInteger.ModPow(receiver.Integer, exponent, BigInteger.Abs(modulus));
        if (!remainder.IsZero && remainder.Sign != modulus.Sign)
            remainder += modulus;
        return RubyValue.FromInteger(remainder, integerClass);
    }

    private RubyValue IntegerPower(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (other.Reference is RubyFloat floating)
            return IntegerFloatPower(receiver, floating.Value);
        if (!other.IsInteger)
            return CoerceBinaryArithmetic(receiver, other, "**", block);

        var exponent = other.Integer;
        if (exponent.IsZero)
            return RubyValue.FromInteger(1, integerClass);
        if (exponent.IsOne)
            return receiver;

        var value = receiver.Integer;
        if (value.IsZero)
            return exponent.Sign < 0 ? throw ZeroDivisionError(block) : receiver;
        if (value.IsOne || value == -1)
            return value.Sign < 0 && exponent.IsEven ? RubyValue.FromInteger(1, integerClass) : receiver;

        // int_pow overflows through a positive magnitude. rb_big_pow uses
        // the signed base instead, which can produce negative infinity.
        var magnitude = BigInteger.Abs(exponent);
        // fix_pow normalizes an inverted exponent, but passes a positive
        // heap exponent (even one from Integer.sqrt) directly to rb_big_pow.
        var smallExponent = exponent.Sign < 0 ? magnitude < (1L << 62) : other.IsSmallInteger;
        var power = magnitude.IsOne ? receiver
            : receiver.IsSmallInteger && smallExponent
                ? PositiveIntegerPower(Math.Abs(receiver.SmallInteger), (long)magnitude)
                : BigPower(value, magnitude);
        if (power.Reference is RubyFloat infinity)
            return exponent.Sign < 0 ? new RubyFloat(floatClass, 1.0 / infinity.Value) : power;

        var negative = value.Sign < 0 && !exponent.IsEven;
        if (exponent.Sign > 0)
            return negative ? RubyValue.FromInteger(-power.Integer, integerClass) : power;

        // rb_rational_raw only moves the sign. Preserve the original positive
        // heap Integer for exponent one, including an unnormalized Bignum.
        var denominator = power.Integer.Sign < 0 ? RubyValue.FromInteger(-power.Integer, integerClass) : power;
        return new RubyRational(rationalClass, RubyValue.FromInteger(negative ? -1 : 1, integerClass), denominator);
    }

    private RubyValue IntegerFloatPower(RubyValue receiver, double exponent)
    {
        // fix_pow handles zero before pow, so 0 ** NaN is positive zero.
        if (receiver.IsSmallInteger && receiver.SmallInteger == 0)
            return new RubyFloat(floatClass, exponent == 0 ? 1.0 : exponent < 0 ? double.PositiveInfinity : 0.0);

        var value = IntegerToDouble(receiver);
        // rb_big_pow enters the polar helper for all Float exponents of a
        // negative base. fix_pow enters it only for a fractional or NaN exponent.
        if (value < 0 && (!receiver.IsSmallInteger || exponent != Math.Round(exponent)))
            return NegativeBasePolarPower(value, exponent);
        return new RubyFloat(floatClass, Math.Pow(value, exponent));
    }

    // When only overflow matters, leave a finite large result unset to avoid allocating its limbs.
    private RubyValue PositiveIntegerPower(long value, long exponent, bool skipBigResult = false)
    {
        // Follow CRuby3.3.14 numeric.c int_pow's transition to rb_big_pow.
        // The latter deliberately warns and returns Float for oversized powers.
        if (exponent == 0 || value == 1)
            return RubyValue.FromInteger(1, integerClass);
        if (exponent == 1)
            return RubyValue.FromInteger(value, integerClass);
        long factor = (exponent & 1) == 0 ? 1 : value;
        var remaining = exponent & ~1L;
        do
        {
            while ((remaining & 1) == 0)
            {
                // FIT_SQRT_LONG uses HALF_LONG_MSB, not sqrt(LONG_MAX).
                if (value >= 1L << 31)
                    return BigPower(value, remaining, factor, skipBigResult);
                value *= value;
                remaining >>= 1;
            }
            if (factor > ((1L << 62) - 1) / value)
                return BigPower(value, remaining, factor, skipBigResult);
            factor *= value;
        } while (--remaining != 0);
        return RubyValue.FromInteger(factor, integerClass);
    }

    private RubyValue BigPower(BigInteger value, BigInteger exponent, long factor = 1, bool skipBigResult = false)
    {
        var magnitude = BigInteger.Abs(value);
        var bits = magnitude.GetBitLength();
        if (exponent > (32 * 1024 * 1024) / bits)
        {
            WarnPowerTooBig();
            var power = IntegerToDouble(RubyValue.FromInteger(exponent, integerClass));
            var number = IntegerToDouble(RubyValue.FromInteger(value, integerClass));
            return new RubyFloat(floatClass, Math.Pow(number, power));
        }
        if (skipBigResult) return default;
        var result = magnitude.IsPowerOfTwo
            ? new BigInteger(factor) << ((int)(bits - 1) * (int)exponent)
            : BigInteger.Pow(magnitude, (int)exponent) * factor;
        return RubyValue.FromInteger(result, integerClass);
    }

    private void WarnPowerTooBig()
    {
        // Retain the existing defined-hook/default-stderr warning boundary.
        if (HasDefinedFetchWarningHook())
            InvokeCoercionMessage(warningModule, "warn",
                [new RubyString(stringClass, binaryEncoding, "warning: in a**b, b may be too big\n")]);
    }
}
