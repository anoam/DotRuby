using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue IntegerSquareRoot(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1)", block);
        var number = StrictToInteger(arguments[0], block).Integer;
        if (number.Sign < 0)
            throw CreateBinaryMessageError(mathDomainErrorClass, "Numerical argument is out of domain - \"isqrt\"", block);

        var bits = checked((int)number.GetBitLength());
        if (bits <= 64)
            return RubyValue.FromInteger(WordSquareRoot((ulong)number, bits), integerClass);

        // CRuby 3.3.14 returns the Bignum allocation without normalizing it,
        // even when the value fits in the tagged Integer range.
        return new RubyInteger(integerClass, BigSquareRoot(number, bits));
    }

    private static long WordSquareRoot(ulong number, int bits)
    {
        // numeric.c rb_ulong_isqrt on x86-64.
        if (bits <= 53)
        {
            var rounded = (ulong)Math.Sqrt(number);
            return (long)(rounded * rounded > number ? rounded - 1 : rounded);
        }

        var root = (number >> (bits / 2 + 1)) | (1UL << ((bits - 1) / 2));
        ulong quotient;
        while ((quotient = number / root) < root)
            root = (root + quotient) >> 1;
        return (long)root;
    }

    private static BigInteger BigSquareRoot(BigInteger number, int bits)
    {
        // bignum.c estimate_initial_sqrt uses 32-bit BDIGITs. Shift the
        // leading two digits by an even count to obtain 52 or 53 bits.
        const int digitBits = 32;
        var digits = (bits - 1) / digitBits + 1;
        var lowerBits = (digits - 2) * digitBits;
        var shift = (bits - lowerBits - 53 + 1) & ~1;
        var discarded = lowerBits + shift;
        var estimate = Math.Sqrt((ulong)(number >> discarded));
        var high = (ulong)Math.Ceiling(estimate);

        // MRI's lowbits mask includes the lowest retained bit. A zero or
        // negative shift always requires refinement, even for an exact square.
        var refine = true;
        if (high == estimate)
        {
            refine = shift <= 0 || BigInteger.TrailingZeroCount(number) <= discarded;
            if (refine) high++;
        }

        // Keep the pinned 32-bit leading-zero test and 64-bit saturation.
        // This estimate can be returned directly, e.g. for 2**124.
        var left = shift / 2 + (2 - (digits & 1)) * (digitBits / 2);
        high = BitOperations.LeadingZeroCount((uint)high) + left >= digitBits ? ulong.MaxValue : high << left;
        var root = new BigInteger(high) << (((digits + 1) / 2 - 2) * digitBits);
        if (!refine) return root;

        BigInteger quotient;
        while ((quotient = number / root) < root)
            root = (root + quotient) >> 1;
        return root;
    }
}
