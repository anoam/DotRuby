using System.Numerics;

namespace DotRuby.Interpreter;

public sealed class RubyFloat(RubyClass rubyClass, double value) : RubyObject(rubyClass)
{
    public double Value { get; } = value;

    internal int ValueHash()
    {
        // CRuby's rb_dbl_long_hash normalizes signed zero and preserves the other bits.
        var bits = Value == 0.0 ? 0UL : BitConverter.DoubleToUInt64Bits(Value);
        return HashCode.Combine(unchecked((uint)bits), (uint)(bits >> 32));
    }

    public static double FromInteger(BigInteger value)
    {
        if (value.IsZero)
            return 0.0;

        var negative = value.Sign < 0;
        var magnitude = BigInteger.Abs(value);
        var bits = magnitude.GetBitLength();
        if (bits > 1024)
            return negative ? double.NegativeInfinity : double.PositiveInfinity;
        if (bits <= 53)
            return negative ? -(double)(long)magnitude : (double)(long)magnitude;

        var shift = checked((int)bits - 53);
        var significand = magnitude >> shift;
        var remainder = magnitude - (significand << shift);
        var half = BigInteger.One << (shift - 1);
        if (remainder > half || remainder == half && !significand.IsEven)
            significand++;

        var exponent = checked((int)bits - 1);
        if (significand.GetBitLength() == 54)
        {
            significand >>= 1;
            exponent++;
        }
        if (exponent > 1023)
            return negative ? double.NegativeInfinity : double.PositiveInfinity;

        var fraction = (ulong)(significand - (BigInteger.One << 52));
        var raw = ((negative ? 1L : 0L) << 63) | ((long)(exponent + 1023) << 52) | (long)fraction;
        return BitConverter.Int64BitsToDouble(raw);
    }

    // Both Rational#to_f and Integer#fdiv arrive here with a reduced pair and nonzero divisor.
    internal static double ReducedIntegerQuotient(RubyValue numerator, RubyValue denominator)
    {
        // CRuby 3.3.14 fix_fdiv_double promotes a tagged pair at |divisor| >= 2**53.
        // rb_big_fdiv_double still divides a finite Bignum by any tagged divisor directly.
        if (denominator.IsSmallInteger)
        {
            if (numerator.IsSmallInteger && Math.Abs(denominator.SmallInteger) < (1L << 53))
                return (double)numerator.SmallInteger / denominator.SmallInteger;
            if (!numerator.IsSmallInteger)
            {
                var value = FromInteger(numerator.Integer);
                if (double.IsFinite(value))
                    return value / denominator.SmallInteger;
            }
        }

        // big_fdiv_int retains two 32-bit limbs. The shift acts on the signed divisor.
        var y = denominator.Integer;
        var shift = checked((int)BigInteger.Abs(y).GetBitLength()) - 64;
        return ScaledQuotient(numerator.Integer, y >> shift, shift);
    }

    internal static double ScaledQuotient(BigInteger x, BigInteger significand, int exponent)
    {
        // big_fdiv keeps four to five limbs in x, truncating the quotient before rounding.
        var shift = checked((int)BigInteger.Abs(x).GetBitLength()) - 128;
        if (shift > 0)
            shift = Math.Max(0, shift - 32);
        var quotient = (x >> shift) / significand;
        return Math.ScaleB(FromInteger(quotient), shift - exponent);
    }

    internal static bool EqualsInteger(double value, BigInteger integer)
    {
        if (!double.IsFinite(value))
            return false;
        var raw = BitConverter.DoubleToInt64Bits(value);
        var exponent = (int)((raw >> 52) & 0x7ff);
        var fraction = raw & 0x000f_ffff_ffff_ffffL;
        if (exponent == 0)
            return fraction == 0 && integer.IsZero;

        var power = exponent - 1023;
        if (power < 0)
            return false;
        var significand = (new BigInteger(1) << 52) | fraction;
        BigInteger exact;
        if (power >= 52)
            exact = significand << (power - 52);
        else
        {
            var shift = 52 - power;
            if ((significand & ((BigInteger.One << shift) - 1)) != 0)
                return false;
            exact = significand >> shift;
        }
        return (raw < 0 ? -exact : exact) == integer;
    }
}
