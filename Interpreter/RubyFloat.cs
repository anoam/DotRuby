using System.Numerics;

namespace DotRuby.Interpreter;

public sealed class RubyFloat(RubyClass rubyClass, double value) : RubyObject(rubyClass)
{
    public double Value { get; } = value;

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
