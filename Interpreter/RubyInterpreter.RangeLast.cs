using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod nativeRangeEach;
    private readonly RubyMethod nativeIntegerLess;

    private RubyValue RangeLast(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var range = (RubyRange)receiver.Reference!;
        if (range.End.Reference == nil)
            throw new RubyRaisedException(new RubyException(rangeErrorClass,
                "cannot get the last element of endless range"), -1);
        if (arguments.IsEmpty)
            return range.End;

        if (range.Start.IsInteger && range.End.IsInteger && rangeClass.FindMethod("each") is { } each &&
            each.Method.HasSameImplementation(nativeRangeEach))
            return IntegerRangeLast(range, arguments);

        var array = CheckRangeLastArrayConversion(receiver, "to_ary") ??
            CheckRangeLastArrayConversion(receiver, "to_a") ?? new RubyArray(arrayClass, [receiver]).WithNativeCapacity(1);
        return ArrayFirstOrLast(array, arguments, last: true, checkConversionProtocol: true);
    }

    private RubyArray? CheckRangeLastArrayConversion(RubyValue receiver, string name)
    {
        var result = CheckNativeProtocol(receiver, name, [], refreshDirectLookup: true);
        if (result.IsUnset || result.Reference == nil)
            return null;

        var className = receiver.GetClass(integerClass).Name;
        return result.Reference as RubyArray ?? throw ClassTypeError(-1,
            $"can't convert {className} to Array ({className}#{name} gives {result.GetClass(integerClass).Name})");
    }

    private RubyValue IntegerRangeLast(RubyRange range, ReadOnlySpan<RubyValue> arguments)
    {
        var end = range.End.Integer;
        if (range.ExcludesEnd)
            end--;
        var length = end - range.Start.Integer + 1;

        // MRI skips even the comparison for zero length, before checking argc.
        if (length.IsZero || IntegerRangeLastLengthIsNegative(length))
            return new RubyArray(arrayClass, []).WithNativeCapacity(0);

        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var count = ConvertToNativeLong(arguments[0], checkConversionProtocol: true);
        if (count < 0)
            throw ArgumentError("negative array size");
        if (count > length)
            count = ConvertToNativeLong(RubyValue.FromInteger(length, integerClass), checkConversionProtocol: true);

        // An overridden Integer#< can let a negative length reach allocation.
        if (count < 0)
            throw ArgumentError("negative array size (or size too big)");
        if (count > Array.MaxLength)
            throw ArgumentError("array size too big");

        var entries = new RubyValue[(int)count];
        var current = end - count;
        for (var index = 0; index < entries.Length; index++)
            entries[index] = RubyValue.FromInteger(++current, integerClass);
        return new RubyArray(arrayClass, entries).WithNativeCapacity(count);
    }

    private bool IntegerLessIsBasic() =>
        integerClass.FindMethod("<") is { } less && less.Method.HasSameImplementation(nativeIntegerLess);

    private bool IntegerRangeLastLengthIsNegative(BigInteger length)
    {
        if (IntegerLessIsBasic())
            return length.Sign < 0;

        var value = RubyValue.FromInteger(length, integerClass);
        var zero = RubyValue.FromInteger(0, integerClass);
        var result = CheckNativeProtocol(value, "<", [zero], refreshDirectLookup: true);
        return result.IsUnset ? throw ComparisonError(value, zero) : IsTruthy(result);
    }
}
