using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue GcdLcmOperand(ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1)", block);
        // MRI's f_integer_p checks the representation even for Numeric subclasses.
        if (!arguments[0].IsInteger)
            throw CreateBinaryMessageError(typeErrorClass, "not an integer", block);
        return arguments[0];
    }

    private RubyValue IntegerGcd(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        GcdResult(receiver, GcdLcmOperand(arguments, block));

    private RubyValue IntegerLcm(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        LcmResult(receiver, GcdLcmOperand(arguments, block));

    private RubyValue IntegerGcdLcm(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = GcdLcmOperand(arguments, block);
        var gcd = GcdResult(receiver, other);
        return new RubyArray(arrayClass, [gcd, LcmResult(receiver, other, gcd.Integer)]);
    }

    private RubyValue GcdResult(RubyValue receiver, RubyValue other)
    {
        var x = receiver.Integer;
        var y = other.Integer;
        // With a zero operand MRI preserves the identity of a positive Bignum.
        if (x.IsZero && y.Sign >= 0) return other;
        if (y.IsZero && x.Sign >= 0) return receiver;
        var gcd = BigInteger.GreatestCommonDivisor(x, y);
        // f_gcd_normal returns the original positive Bignum if the first
        // remainder is zero. This includes unnormalized roots and -FIXNUM_MIN.
        // Two original Bignums go through GMP and normalize a new result.
        if (!receiver.IsSmallInteger && other.IsSmallInteger && x == gcd) return receiver;
        return RubyValue.FromInteger(gcd, integerClass);
    }

    private RubyValue LcmResult(RubyValue receiver, RubyValue other, BigInteger? gcd = null)
    {
        var x = receiver.Integer;
        var y = other.Integer;
        if (x.IsZero || y.IsZero) return RubyValue.FromInteger(0, integerClass);

        // MRI preserves a positive operand when division and multiplication
        // by one leave it unchanged. Taking the absolute value of a negative
        // product always creates a fresh large result.
        if (y.IsOne && x.Sign > 0) return receiver;
        var reduced = x / (gcd ?? BigInteger.GreatestCommonDivisor(x, y));
        if (reduced.IsOne && y.Sign > 0) return other;
        return RubyValue.FromInteger(BigInteger.Abs(reduced * y), integerClass);
    }
}
