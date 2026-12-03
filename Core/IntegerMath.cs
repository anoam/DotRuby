using System.Numerics;

namespace DotRuby.Core;

public static class IntegerMath
{
    public static (BigInteger Quotient, BigInteger Remainder) DivMod(BigInteger dividend, BigInteger divisor)
    {
        var quotient = BigInteger.DivRem(dividend, divisor, out var remainder);
        // Ruby rounds the quotient down and gives the remainder the divisor's sign.
        if (!remainder.IsZero && remainder.Sign != divisor.Sign)
            return (quotient - BigInteger.One, remainder + divisor);

        return (quotient, remainder);
    }
}
