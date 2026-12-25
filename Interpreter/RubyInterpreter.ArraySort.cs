using System.Globalization;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArraySort(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        // rb_ary_sort duplicates through the original native body, then sorts
        // that private base Array. Neither Ruby dup nor sort! is dispatched.
        // The working copy is not the original receiver: callbacks can still
        // mutate, freeze, inspect or recursively sort the original independently.
        var values = ((RubyArray)receiver.Reference!).Elements.ToArray();
        NativeMergeSort(values, (left, right) => block is null
            ? ArraySortComparison(left, right)
            : ArrayComparisonSign(block([left, right]), left, right));
        return new RubyArray(arrayClass, values).WithNativeCapacity(values.Length);
    }

    private RubyValue ArraySortBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArrayMutationArityError(arguments.Length, "0", block);
        CheckArrayMutable(receiver, block);
        var array = (RubyArray)receiver.Reference!;
        array.PrepareForWrite();
        if (array.Count < 2) return receiver;
        var count = array.Count;
        using var substitution = array.MakeSortSubstitution(nil);
        var values = substitution.Values;
        NativeMergeSort(values, (left, right) =>
        {
            if (block is null) return ArraySortComparison(left, right, Returned);
            var sign = ArrayComparisonSign(block([left, right]), left, right);
            Returned();
            return sign;
        }, count);
        CheckArrayMutable(receiver, block);
        array.CommitSortSubstitution(substitution, count);
        return receiver;

        void Returned()
        {
            if (array.IsFrozen)
                throw CreateBinaryMessageError(frozenErrorClass, "array frozen during sort", block);
        }
    }

    private int ArraySortComparison(RubyValue left, RubyValue right, Action? returned = null)
    {
        if (left.IsSmallInteger && right.IsSmallInteger && ComparisonIsBasic(integerClass, nativeIntegerComparison))
            return left.SmallInteger.CompareTo(right.SmallInteger);
        if (IsBasicComparisonString(left) && IsBasicComparisonString(right) && ComparisonIsBasic(stringClass, nativeStringComparison))
            return PrimitiveStringComparison(left, right);
        // array.c sort_2 uses FLOAT_LEFT, even when the right operand is not
        // Float. rb_float_cmp converts flo_cmp's result with NUM2INT, rather
        // than interpreting it through rb_cmpint's > / < sign protocol.
        if (left.Reference is RubyFloat && ComparisonIsBasic(floatClass, nativeFloatComparison))
        {
            var result = StringProtocolNumericCompare(left, right);
            if (result.HasSameIdentity(nil)) throw ComparisonError(left, right);
            var number = StringByteIndex(result);
            if (number < int.MinValue || number > int.MaxValue)
                throw new RubyRaisedException(new RubyException(rangeErrorClass,
                    $"integer {number.ToString(CultureInfo.InvariantCulture)} too {(number < 0 ? "small" : "big")} to convert to `int'"), -1);
            return (int)number;
        }
        var sign = ArrayComparisonSign(InvokeArrayComparison(left, right), left, right);
        returned?.Invoke();
        return sign;
    }
}
