using System.Numerics;
using DotRuby.Core;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private int IntegerRoundingPrecision(ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 0..1)", block);
        return arguments.IsEmpty ? 0 :
            NarrowToNativeInt(ConvertToNativeLong(arguments[0], block), block, initializeError: true);
    }

    private RubyValue IntegerTruncate(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var precision = IntegerRoundingPrecision(arguments, block);
        if (precision >= 0) return receiver;

        // CRuby 3.3.14 int_round_zero_p checks the byte bound before int_pow can warn.
        var bytes = receiver.IsSmallInteger ? sizeof(long)
            : BigInteger.Abs(receiver.Integer).GetByteCount(isUnsigned: true);
        if (-0.415241 * precision - 0.125 > bytes)
            return RubyValue.FromInteger(0, integerClass);

        var scale = PositiveIntegerPower(10, -(long)precision);
        if (scale.Reference is RubyFloat)
            return RubyValue.FromInteger(0, integerClass);
        if (receiver.IsSmallInteger && scale.IsSmallInteger)
            return RubyValue.FromInteger(receiver.SmallInteger / scale.SmallInteger * scale.SmallInteger, integerClass);

        // rb_int_truncate adds a full scale to the floor even for exact negative multiples here.
        var value = receiver.Integer;
        var floor = value - IntegerMath.DivMod(value, scale.Integer).Remainder;
        return RubyValue.FromInteger(value.Sign < 0 ? floor + scale.Integer : floor, integerClass);
    }

    private RubyValue RoundIntegerDecimal(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, bool ceiling)
    {
        var precision = IntegerRoundingPrecision(arguments, block);
        if (precision >= 0) return receiver;

        // For finite scales ceil(x) = -floor(-x), with no Ruby arithmetic sends.
        var value = ceiling ? -receiver.Integer : receiver.Integer;
        var places = -(long)precision;
        // 10^n exceeds 2^(3n). Even when the quotient must be zero, check MRI's power limit.
        var scale = PositiveIntegerPower(10, places, skipBigResult: value.Sign >= 0 && value.GetBitLength() <= 3 * places);
        if (scale.IsUnset) return RubyValue.FromInteger(0, integerClass);
        if (scale.Reference is RubyFloat infinity)
            return IntegerRoundingOverflow(receiver, infinity, block, ceiling);

        var remainder = IntegerMath.DivMod(value, scale.Integer).Remainder;
        return RubyValue.FromInteger(ceiling ? remainder - value : value - remainder, integerClass);
    }

    private RubyValue IntegerRoundingOverflow(RubyValue receiver, RubyFloat scale, RubyBlock? block, bool ceiling)
    {
        // numeric.c adjusts the dividend in different orders. Subtracting from a Float
        // uses coerce, and rb_int_div returns nil for a non-Integer dividend.
        var negative = receiver.Integer.Sign < 0;
        var dividend = negative ? RubyValue.FromInteger(-receiver.Integer, integerClass) : receiver;
        var one = RubyValue.FromInteger(1, integerClass);
        if (ceiling && !negative)
        {
            var adjustment = CoerceBinaryArithmetic(scale, one, "-", block);
            dividend = IntegerPlus(dividend, [adjustment]);
        }
        else if (!ceiling && negative)
        {
            var sum = IntegerPlus(dividend, [scale]);
            dividend = CoerceBinaryArithmetic(sum, one, "-", block);
        }
        RubyValue quotient = dividend.IsInteger
            ? new RubyFloat(floatClass, IntegerToDouble(dividend) / scale.Value)
            : nil;
        var product = CoerceBinaryArithmetic(quotient, scale, "*", block);
        if (!negative) return product;
        if (product.Reference is RubyFloat result && double.IsNaN(result.Value))
        {
            // CRuby 3.3.14 x86-64 passes NaN to rb_int_uminus. rb_big_clone sees the
            // quiet NaN bits as a limb count and fails its allocation size check.
            var nanLength = BitConverter.DoubleToUInt64Bits(result.Value);
            throw CreateBinaryMessageError(argumentErrorClass,
                $"integer overflow: {nanLength} * {sizeof(uint)} > {ulong.MaxValue}", block);
        }
        return product.IsInteger ? RubyValue.FromInteger(-product.Integer, integerClass)
            : InvokeRangeMethod(product, "-@", [], null, null, null, null, initializeArityError: true);
    }
}
