using System.Numerics;

namespace DotRuby.Interpreter;

internal sealed class RubyRange(RubyClass type, RubyValue start, RubyValue end, bool excludesEnd) : RubyObject(type)
{
    public RubyValue Start { get; private set; } = start;
    public RubyValue End { get; private set; } = end;
    public bool ExcludesEnd { get; private set; } = excludesEnd;
    internal bool IsInitialized { get; private set; } = true;
    internal bool IsFrozen { get; private set; }

    internal static RubyRange Allocate(RubyClass type, RubyValue nil) =>
        new(type, nil, nil, false) { IsInitialized = false };

    internal void SetBounds(RubyValue start, RubyValue end, bool excludesEnd, RubyClass rangeClass)
    {
        Start = start;
        End = end;
        ExcludesEnd = excludesEnd;
        IsInitialized = true;
        IsFrozen |= LookupClass == rangeClass;
    }
}

public sealed partial class RubyInterpreter
{
    private readonly HashSet<RubyObject> inspectingFrozenRanges = new(ReferenceEqualityComparer.Instance);

    private RubyValue CreateRange(RubyValue start, RubyValue end, bool excludesEnd, int offset)
    {
        var range = RubyRange.Allocate(rangeClass, nil);
        SetRangeBounds(range, start, end, excludesEnd, null, offset);
        return range;
    }

    private RubyValue InitializeRange(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length is < 2 or > 3)
            throw CreateBinaryMessageError(argumentErrorClass, $"wrong number of arguments (given {arguments.Length}, expected 2..3)", block);

        var range = (RubyRange)receiver.Reference!;
        if (range.IsFrozen)
            throw FrozenRangeError(range, block, -1);
        if (range.IsInitialized)
            throw CreateNameError(-1, nameErrorClass, "initialize", range, "`initialize' called twice");

        SetRangeBounds(range, arguments[0], arguments[1], arguments.Length == 3 && IsTruthy(arguments[2]), block, -1);
        return nil;
    }

    private void SetRangeBounds(RubyRange range, RubyValue start, RubyValue end, bool excludesEnd, RubyBlock? block, int offset)
    {
        if (!(start.IsSmallInteger && end.IsSmallInteger) && start.Reference != nil && end.Reference != nil &&
            InvokeRangeMethod(start, "<=>", [end], null, null, null, null).Reference == nil)
            throw CreateBinaryMessageError(argumentErrorClass, "bad value for range", block, offset);

        // range_init commits after the comparison, even if it re-entered initialize.
        range.SetBounds(start, end, excludesEnd, rangeClass);
    }

    private RubyRaisedException FrozenRangeMethodError(RubyObject receiver)
    {
        var message = InspectDiagnostic("can't modify frozen object: ", ObjectAsString(receiver));
        var error = CreateException(frozenErrorClass, [message], null);
        error.WriteInstanceVariable("receiver", receiver);
        return new RubyRaisedException(error, -1);
    }

    private RubyRaisedException FrozenRangeError(RubyObject receiver, RubyBlock? block, int offset)
    {
        var prefix = InspectDiagnostic("can't modify frozen ", ObjectAsString(GetLookupClass(receiver)), ": ");
        var error = CreateException(frozenErrorClass, [prefix], block);
        error.WriteInstanceVariable("receiver", receiver);
        // rb_error_frozen_object initializes the exception with this same String
        // before asking the receiver for its representation.
        if (inspectingFrozenRanges.Add(receiver))
        {
            try { AppendBufferString(prefix, InspectValue(receiver)); }
            finally { inspectingFrozenRanges.Remove(receiver); }
        }
        else
            AppendBytes(prefix, " ..."u8, binaryEncoding);
        return new RubyRaisedException(error, offset);
    }

    private RubyValue RangeEquals(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool eql)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var left = (RubyRange)receiver.Reference!;
        if (ReferenceEquals(left, arguments[0].Reference))
            return rubyTrue;
        if (arguments[0].Reference is not RubyRange right)
            return rubyFalse;

        // rb_exec_recursive_paired keys the ordered pair by the original method.
        var pair = new EqualityPair(receiver, arguments[0]);
        var active = eql ? eqlPairs : equalPairs;
        if (!active.Add(pair))
            return rubyTrue;
        try
        {
            if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw SystemStackError();
            bool Compare(RubyValue a, RubyValue b) => eql ? NativeEql(a, b) : EndpointsEqual(a, b);
            return Boolean(Compare(left.Start, right.Start) && Compare(left.End, right.End) &&
                left.ExcludesEnd == right.ExcludesEnd);
        }
        finally
        {
            active.Remove(pair);
        }
    }

    private bool EndpointsEqual(RubyValue left, RubyValue right) =>
        NativeValueIdentity(left, right) || IsTruthy(InvokeRangeMethod(left, "==", [right], null, null, null, null));

    private RubyValue RangeToString(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        var range = (RubyRange)receiver.Reference!;
        var start = ObjectAsString(range.Start);
        var end = ObjectAsString(range.End);
        // range_to_s copies only after the second callback, which may have changed start.
        var result = start.Retag(start.Class, start.Encoding);
        AppendBytes(result, range.ExcludesEnd ? "..."u8 : ".."u8, result.Encoding);
        AppendBufferString(result, end);
        return result;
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

        var result = RangeSizeDivide(InvokeRangeMethod(end, "-", [start], null, null, null, null, initializeArityError: true), unit);
        if (excludesEnd)
        {
            var scaled = RangeSizeMultiply(result, unit);
            var reached = InvokeEnumerableProtocol(start, "+", [scaled], null);
            if (!IsTruthy(InvokeEnumerableProtocol(end, beyond, [reached], null)))
                return result;
        }
        return InvokeEnumerableProtocol(result, "+", [unit], null);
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
}
