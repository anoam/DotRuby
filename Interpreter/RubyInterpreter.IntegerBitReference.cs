using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue IntegerBitReference(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length is not (1 or 2))
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1..2)", block);

        var index = arguments[0];
        if (arguments.Length == 2)
        {
            var value = ShiftInteger(receiver.Integer, -StrictToInteger(index, block).Integer, block);
            return MaskIntegerBits(value, arguments[1], block);
        }

        if (!TrySliceRange(index, out var begin, out var end, out var excluded, checkProtocol: true))
            return IntegerBitAt(receiver, index, block);

        var zero = RubyValue.FromInteger(0, integerClass);
        if (begin.Reference == nil)
        {
            if (NumericIsNegative(end)) return zero;
            var width = excluded ? end : InclusiveBitWidth(end, block);
            if (MaskIntegerBits(receiver, width, block).Integer.IsZero) return zero;
            throw CreateBinaryMessageError(argumentErrorClass,
                "The beginless range for Integer#[] results in infinity", block);
        }

        // MRI shifts before comparing the original endpoints, even for an empty range.
        var shifted = ShiftInteger(receiver.Integer, -StrictToInteger(begin, block).Integer, block);
        var comparison = RangeComparison(begin, end, initializeArityError: true);
        if (comparison == 0)
            return excluded ? zero : IntegerBitAt(receiver, begin, block);
        if (end.Reference == nil || comparison is null or > 0)
            return shifted;

        var length = end.IsInteger
            ? NumericSubtract(end, [begin], block)
            : CoerceBinaryArithmetic(end, begin, "-", block);
        return MaskIntegerBits(shifted, excluded ? length : InclusiveBitWidth(length, block), block);
    }

    private RubyValue InclusiveBitWidth(RubyValue length, RubyBlock? block)
    {
        if (length.IsInteger) return NextInteger(length);
        return CoerceBinaryArithmetic(length, RubyValue.FromInteger(1, integerClass), "+", block);
    }

    private RubyValue MaskIntegerBits(RubyValue value, RubyValue length, RubyBlock? block)
    {
        var width = StrictToInteger(length, block).Integer;
        // Avoid allocating a redundant mask, but still validate an oversized 1 << width.
        if (width.Sign < 0 || (width < int.MaxValue && value.Integer.Sign >= 0 && width >= value.Integer.GetBitLength()))
            return value;
        var mask = ShiftInteger(BigInteger.One, width, block).Integer - 1;
        return RubyValue.FromInteger(value.Integer & mask, integerClass);
    }

    private RubyValue IntegerBitAt(RubyValue receiver, RubyValue index, RubyBlock? block)
    {
        // Only rb_big_aref applies NUM2LONG, and only to a non-Integer index.
        var offset = !receiver.IsSmallInteger && !index.IsInteger
            ? ConvertToNativeLong(index, block)
            : StrictToInteger(index, block).Integer;
        if (offset.Sign < 0) return RubyValue.FromInteger(0, integerClass);
        var shifted = ShiftInteger(receiver.Integer, -offset, block);
        return RubyValue.FromInteger(shifted.Integer & BigInteger.One, integerClass);
    }
}
