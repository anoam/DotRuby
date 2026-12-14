using System.Numerics;
using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly List<(string Operation, RubyValue Left, RubyValue Right)> bitwiseSends = [];

    private RubyValue IntegerBitOr(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (receiver.IsSmallInteger && other.IsSmallInteger)
            return RubyValue.FromInteger(receiver.SmallInteger | other.SmallInteger, integerClass);
        if (other.IsInteger)
            return RubyValue.FromInteger(receiver.Integer | other.Integer, integerClass);
        return CoerceBitwise(receiver, other, "|", block);
    }

    private RubyValue IntegerBitXor(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (receiver.IsSmallInteger && other.IsSmallInteger)
            return RubyValue.FromInteger(receiver.SmallInteger ^ other.SmallInteger, integerClass);
        if (other.IsInteger)
            return RubyValue.FromInteger(receiver.Integer ^ other.Integer, integerClass);
        return CoerceBitwise(receiver, other, "^", block);
    }

    private RubyValue IntegerLeftShift(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        ShiftInteger(receiver.Integer, ShiftWidth(arguments, block), block);

    private RubyValue IntegerRightShift(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        ShiftInteger(receiver.Integer, -ShiftWidth(arguments, block), block);

    private BigInteger ShiftWidth(ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        StrictToInteger(BinaryNumericOperand(arguments, block), block).Integer;

    private RubyValue ShiftInteger(BigInteger value, BigInteger width, RubyBlock? block)
    {
        if (value.IsZero)
            return RubyValue.FromInteger(0, integerClass);

        if (width.Sign < 0)
        {
            // Only sign bits remain once the shift consumes the signed bit length.
            if (-width >= value.GetBitLength())
                return RubyValue.FromInteger(value.Sign < 0 ? -1 : 0, integerClass);
            return RubyValue.FromInteger(value >> (int)-width, integerClass);
        }

        // Bound the resulting magnitude before narrowing the count or allocating limbs.
        if (width > int.MaxValue - BigInteger.Abs(value).GetBitLength())
            throw CreateBinaryMessageError(rangeErrorClass, "shift width too big", block);
        return RubyValue.FromInteger(value << (int)width, integerClass);
    }

    private RubyValue IntegerAllBits(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var mask = StrictToInteger(BinaryNumericOperand(arguments, block), block);
        if (receiver.IsSmallInteger && mask.IsSmallInteger)
            return Boolean((receiver.SmallInteger & mask.SmallInteger) == mask.SmallInteger);
        return Boolean((receiver.Integer & mask.Integer) == mask.Integer);
    }

    private RubyValue IntegerAnyBits(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        Boolean(IntegerSharesBits(receiver, arguments, block));

    private RubyValue IntegerNoBits(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        Boolean(!IntegerSharesBits(receiver, arguments, block));

    private bool IntegerSharesBits(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var mask = StrictToInteger(BinaryNumericOperand(arguments, block), block);
        if (receiver.IsSmallInteger && mask.IsSmallInteger)
            return (receiver.SmallInteger & mask.SmallInteger) != 0;
        return !(receiver.Integer & mask.Integer).IsZero;
    }

    private RubyValue CoerceBitwise(RubyValue receiver, RubyValue other, string operation, RubyBlock? block)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw SystemStackError();
        var (left, right) = NumericCoercionPair(receiver, other, block);

        // MRI guards only the checked operator send, after coerce has produced the pair.
        foreach (var active in bitwiseSends)
        {
            if (active.Operation != operation || !NativeValueIdentity(active.Left, left) ||
                !NativeValueIdentity(active.Right, right))
                continue;
            var message = InspectDiagnostic("", NumericRecursionOperand(left, block), operation);
            AppendBufferString(message, NumericRecursionOperand(right, block));
            throw NumericRecursionError(message, operation, block);
        }

        RubyValue result;
        bitwiseSends.Add((operation, left, right));
        try { result = CheckNativeProtocol(left, operation, [right], refreshDirectLookup: true, initializeArityError: true); }
        finally { bitwiseSends.RemoveAt(bitwiseSends.Count - 1); }

        // A missing operator names the original operands. Ruby nil is a valid result.
        return result.IsUnset ? throw NumericCoercionFailure(receiver, other, block) : result;
    }
}
