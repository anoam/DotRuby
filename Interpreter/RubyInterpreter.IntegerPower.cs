using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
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

    private RubyValue BigPower(long value, long exponent, long factor, bool skipBigResult)
    {
        var bits = 64 - BitOperations.LeadingZeroCount((ulong)value);
        if (exponent > (32 * 1024 * 1024) / bits)
        {
            // Retain the existing defined-hook/default-stderr warning boundary.
            if (HasDefinedFetchWarningHook())
                InvokeCoercionMessage(warningModule, "warn",
                    [new RubyString(stringClass, binaryEncoding, "warning: in a**b, b may be too big\n")]);
            return new RubyFloat(floatClass, double.PositiveInfinity);
        }
        if (skipBigResult) return default;
        return RubyValue.FromInteger(BigInteger.Pow(new BigInteger(value), (int)exponent) * factor, integerClass);
    }
}
