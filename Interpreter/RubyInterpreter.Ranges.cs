using System.Numerics;

namespace DotRuby.Interpreter;

internal sealed class RubyRange(RubyClass type, RubyValue start, RubyValue end, bool excludesEnd) : RubyObject(type)
{
    public RubyValue Start { get; } = start;
    public RubyValue End { get; } = end;
    public bool ExcludesEnd { get; } = excludesEnd;
}

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod nativeIntegerSubtraction;

    private RubyValue CreateRange(RubyValue start, RubyValue end, bool excludesEnd, int offset)
    {
        if (start.Reference != nil && end.Reference != nil && (start.Reference is RubyString
            ? InvokeEnumerableProtocol(start, "<=>", [end], null).Reference == nil
            : CompareRangeValues(start, end) is null))
            throw new RubyRaisedException(new RubyException(argumentErrorClass, "bad value for range"), offset);
        return new RubyRange(rangeClass, start, end, excludesEnd);
    }

    private RubyValue RangeCovers(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var range = (RubyRange)receiver.Reference!;
        var value = arguments[0];
        if (range.Start.Reference != nil && CompareRangeValues(range.Start, value) is not <= 0)
            return rubyFalse;
        if (range.End.Reference == nil)
            return rubyTrue;
        var comparison = CompareRangeValues(value, range.End);
        return Boolean(range.ExcludesEnd ? comparison is < 0 : comparison is <= 0);
    }

    private RubyValue RangeSize(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        arguments.IsEmpty ? RangeSize((RubyRange)receiver.Reference!) : throw ArgumentError(arguments.Length, "0");

    private RubyValue RangeSize(RubyRange range)
    {
        var start = range.Start;
        var end = range.End;
        if (start.IsSmallInteger && end.IsSmallInteger)
        {
            // The difference, including the exclusive decrement, fits in a
            // long. Only the largest inclusive result needs a wider integer.
            var delta = end.SmallInteger - start.SmallInteger - (range.ExcludesEnd ? 1 : 0);
            return delta == long.MaxValue
                ? RubyValue.FromInteger((BigInteger)delta + 1, integerClass)
                : RubyValue.FromInteger(Math.Max(0, delta + 1), integerClass);
        }

        var numeric = integerClass.Superclass!;
        var startIsNumeric = IsAncestor(start.GetClass(integerClass), numeric);
        var endIsNumeric = IsAncestor(end.GetClass(integerClass), numeric);
        if (!startIsNumeric || !endIsNumeric)
            return (startIsNumeric && end.Reference == nil) || (start.Reference == nil && endIsNumeric)
                ? new RubyFloat(floatClass, double.PositiveInfinity) : nil;

        if (start.Reference is RubyFloat || end.Reference is RubyFloat)
        {
            var first = ((RubyFloat)NumericCoercionFloat(start).Reference!).Value;
            var last = ((RubyFloat)NumericCoercionFloat(end).Reference!).Value;
            var count = RangeFloatSize(first, last, range.ExcludesEnd);
            if (double.IsInfinity(count))
                return new RubyFloat(floatClass, count);
            if (double.IsNaN(count))
                throw new RubyRaisedException(new RubyException(floatDomainErrorClass, "NaN"), -1);
            return RubyValue.FromInteger(new BigInteger(count), integerClass);
        }

        return RangeNumericSize(start, end, range.ExcludesEnd);
    }

    private static double RangeFloatSize(double start, double end, bool excludesEnd)
    {
        // ruby_float_step_size with a fixed unit of 1. Double.Epsilon in
        // .NET is the least subnormal, so use the spacing at 1.0 here.
        const double epsilon = 2.2204460492503131e-16;
        var count = end - start;
        var error = Math.Min(0.5, (Math.Abs(start) + Math.Abs(end) + Math.Abs(count)) * epsilon);
        if (excludesEnd ? count <= 0 : count < 0)
            return 0;

        if (excludesEnd)
            count = count < 1 ? 0 : Math.Floor(count - error);
        else
            count = Math.Floor(count + error);
        var next = (count + 1) + start;
        if (start < end && (excludesEnd ? next < end : next <= end) ||
            start > end && (excludesEnd ? next > end : next >= end))
            count++;
        return count + 1;
    }

    private RubyValue RangeNumericSize(RubyValue start, RubyValue end, bool excludesEnd)
    {
        var zero = RubyValue.FromInteger(0, integerClass);
        var unit = RubyValue.FromInteger(1, integerClass);
        var pair = CheckNativeProtocol(zero, "coerce", [unit], refreshDirectLookup: true);
        var comparison = (RubyValue)nil;
        if (!pair.IsUnset && pair.Reference != nil)
        {
            if (pair.Reference is not RubyArray { Count: 2 } values)
                throw ClassTypeError(-1, "coerce must return [x, y]");
            comparison = InvokeEnumerableProtocol(values[0], "<=>", [values[1]], null);
        }
        var direction = ArrayComparisonSign(comparison, unit, zero);
        if (direction == 0)
            return new RubyFloat(floatClass, double.PositiveInfinity);

        var beyond = direction > 0 ? ">" : "<";
        if (IsTruthy(InvokeEnumerableProtocol(start, beyond, [end], null)))
            return zero;

        var result = RangeSizeDivide(RangeSizeSubtract(end, start), unit);
        if (excludesEnd)
        {
            var scaled = RangeSizeMultiply(result, unit);
            var reached = InvokeEnumerableProtocol(start, "+", [scaled], null);
            if (!IsTruthy(InvokeEnumerableProtocol(end, beyond, [reached], null)))
                return result;
        }
        return InvokeEnumerableProtocol(result, "+", [unit], null);
    }

    private RubyValue RangeSizeSubtract(RubyValue receiver, RubyValue operand)
    {
        var lookup = GetLookupClass(receiver);
        if (receiver.IsInteger && lookup.FindMethod("-") is { } method &&
            method.Method.HasSameImplementation(nativeIntegerSubtraction))
        {
            if (operand.IsInteger)
                return RubyInteger.Subtract(integerClass, receiver, [operand]);
            if (operand.Reference is RubyFloat right)
                return new RubyFloat(floatClass, AdditionIntegerDouble(receiver) - right.Value);
        }
        else if (receiver.Reference is RubyFloat left && !HasRangeSizeOverride(lookup, "-", floatClass))
        {
            if (operand.Reference is RubyFloat right)
                return new RubyFloat(floatClass, left.Value - right.Value);
            if (operand.IsInteger)
                return new RubyFloat(floatClass, left.Value - AdditionIntegerDouble(operand));
        }
        else
            return InvokeEnumerableProtocol(receiver, "-", [operand], null);

        // The existing Integer subtraction body only supports Integer pairs,
        // and Float subtraction is still absent from the public method table.
        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            var pair = CheckNativeProtocol(operand, "coerce", [receiver], refreshDirectLookup: true);
            if (pair.IsUnset)
                throw ClassTypeError(-1, $"{CoerceOperandName(operand)} can't be coerced into {receiver.GetClass(integerClass).Name}");
            if (pair.Reference is not RubyArray { Count: 2 } values)
                throw ClassTypeError(-1, "coerce must return [x, y]");
            return RangeSizeSubtract(values[0], values[1]);
        }
        finally
        {
            coercionDepth--;
        }
    }

    private RubyValue RangeSizeDivide(RubyValue receiver, RubyValue unit)
    {
        var lookup = GetLookupClass(receiver);
        var numeric = integerClass.Superclass!;
        var owner = receiver.IsInteger ? integerClass : numeric;
        if (!IsAncestor(lookup, owner) || HasRangeSizeOverride(lookup, "div", owner))
            return InvokeEnumerableProtocol(receiver, "div", [unit], null);
        if (receiver.IsInteger)
            return RubyValue.FromInteger(receiver.Integer, integerClass);

        var quotient = NativeNumericDivQuotient(receiver, unit, dispatchMissing: true);
        lookup = GetLookupClass(quotient);
        owner = quotient.IsInteger ? integerClass : quotient.Reference is RubyFloat ? floatClass : numeric;
        return !IsAncestor(lookup, owner) || HasRangeSizeOverride(lookup, "floor", owner)
            ? InvokeEnumerableProtocol(quotient, "floor", [], null)
            : NativeNumericFloor(quotient);
    }

    private RubyValue RangeSizeMultiply(RubyValue receiver, RubyValue unit)
    {
        var owner = receiver.IsInteger ? integerClass : receiver.Reference is RubyFloat ? floatClass : null;
        if (owner is null || HasRangeSizeOverride(GetLookupClass(receiver), "*", owner))
            return InvokeEnumerableProtocol(receiver, "*", [unit], null);
        return receiver.Reference is RubyFloat floating
            ? new RubyFloat(floatClass, floating.Value * unit.SmallInteger)
            : RubyValue.FromInteger(receiver.Integer, integerClass);
    }

    private static bool HasRangeSizeOverride(RubyClass lookup, string name, RubyClass nativeOwner) =>
        lookup.FindMethod(name) is { } method && HasComparisonBeforeNativeDefault(lookup, method.Entry, nativeOwner);

    private int? CompareRangeValues(RubyValue left, RubyValue right)
    {
        if (left.IsInteger && right.IsInteger)
            return RubyInteger.Compare(left, right);
        if (left.Reference is RubyString a && right.Reference is RubyString b)
            return string.CompareOrdinal(a.Value, b.Value);

        var method = GetLookupClass(left).FindMethod("<=>");
        if (method is null)
            return null;
        var result = method.Value.Invoke(left, [right]);
        return result.IsInteger ? result.Integer.Sign : null;
    }
}
