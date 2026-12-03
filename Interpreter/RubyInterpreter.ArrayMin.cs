namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod nativeIntegerComparison;
    private readonly RubyMethod nativeFloatComparison;
    private RubyMethod nativeStringComparison = null!;
    private readonly RubyMethod nativeArrayMin;
    private readonly RubyMethod nativeArrayMax;

    private RubyValue LiteralArrayExtremum(RubyValue receiver, bool maximum)
    {
        var name = maximum ? "max" : "min";
        var original = maximum ? nativeArrayMax : nativeArrayMin;
        var method = arrayClass.FindMethod(name);
        if (method is not { IsPrivate: false } resolved || !resolved.Method.HasSameImplementation(original))
            return InvokeEnumerableProtocol(receiver, name, [], null);
        var source = (RubyArray)receiver.Reference!;
        if (source.Count == 0) return nil;
        var minimum = source[0];
        for (var i = 1; i < source.Count; i++)
            if (maximum ? OptimizedArrayComparison(source[i], minimum) > 0 : OptimizedArrayComparison(source[i], minimum) < 0) minimum = source[i];
        return minimum;
    }

    private RubyValue ArrayMin(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
        => ArrayExtremum(receiver, arguments, block, maximum: false);

    private RubyValue ArrayMax(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
        => ArrayExtremum(receiver, arguments, block, maximum: true);

    private RubyValue ArrayExtremum(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block, bool maximum)
    {
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "0..1");
        var source = (RubyArray)receiver.Reference!;
        if (!arguments.IsEmpty && !arguments[0].HasSameIdentity(nil))
            return ArrayExtremumCount(source, arguments[0], block, maximum);
        if (source.Count == 0) return nil;

        var minimum = source[0];
        if (block is not null)
        {
            for (var i = 1; i < source.Count; i++)
            {
                var entry = source[i];
                var sign = ArrayComparisonSign(block([entry, minimum]), entry, minimum);
                if (maximum ? sign > 0 : sign < 0)
                    minimum = entry;
            }
            return minimum;
        }

        // Native chooses a uniform fast path once, captures its initial length,
        // then falls through permanently to live generic traversal on mismatch.
        var count = source.Count;
        var kind = minimum.IsSmallInteger && ComparisonIsBasic(integerClass, nativeIntegerComparison) ? 1 :
            IsBasicComparisonString(minimum) && ComparisonIsBasic(stringClass, nativeStringComparison) ? 2 :
            minimum.Reference is RubyFloat && ComparisonIsBasic(floatClass, nativeFloatComparison) ? 3 : 0;
        var index = 1;
        if (kind != 0)
            for (; index < count; index++)
            {
                var entry = source[index];
                if (kind == 1 && entry.IsSmallInteger)
                {
                    if (maximum ? minimum.SmallInteger < entry.SmallInteger : minimum.SmallInteger > entry.SmallInteger) minimum = entry;
                }
                else if (kind == 2 && IsBasicComparisonString(entry))
                {
                    var sign = PrimitiveStringComparison(minimum, entry);
                    if (maximum ? sign < 0 : sign > 0) minimum = entry;
                }
                else if (kind == 3 && entry.Reference is RubyFloat)
                {
                    var sign = PrimitiveFloatComparison(minimum, entry);
                    if (maximum ? sign < 0 : sign > 0) minimum = entry;
                }
                else break;
            }
        for (; index < source.Count; index++)
        {
            var entry = source[index];
            var sign = ArrayComparisonSign(InvokeArrayComparison(minimum, entry), minimum, entry);
            if (maximum ? sign < 0 : sign > 0)
                minimum = entry;
        }
        return minimum;
    }

    private bool ComparisonIsBasic(RubyClass type, RubyMethod original) =>
        type.FindMethod("<=>") is { } method && method.Method.HasSameImplementation(original);

    private bool IsBasicComparisonString(RubyValue value) =>
        value.Reference is RubyString text && text.LookupClass == stringClass;

    private int PrimitiveStringComparison(RubyValue left, RubyValue right) =>
        (int)StringCompare(left, [right]).SmallInteger;

    private int PrimitiveFloatComparison(RubyValue left, RubyValue right)
    {
        var a = ((RubyFloat)left.Reference!).Value;
        var b = ((RubyFloat)right.Reference!).Value;
        if (double.IsNaN(a) || double.IsNaN(b)) throw ComparisonError(left, right);
        return a.CompareTo(b);
    }

    private RubyValue InvokeArrayComparison(RubyValue left, RubyValue right)
    {
        // Symbol and Module still have native defaults supplied by this helper.
        // BasicObject's genuinely missing message uses current method_missing.
        if (GetLookupClass(left).FindMethod("<=>") is null &&
            left.Reference is not (RubySymbol or RubyModule))
            return InvokeEnumerableProtocol(left, "<=>", [right], null);
        return InvokeStringProtocolComparison(left, right);
    }

    private int ArrayComparisonSign(RubyValue result, RubyValue left, RubyValue right)
    {
        if (result.HasSameIdentity(nil)) throw ComparisonError(left, right);
        if (result.IsInteger) return result.Integer.Sign;
        if (IsTruthy(InvokeEnumerableProtocol(result, ">", [RubyValue.FromInteger(0, integerClass)], null))) return 1;
        return IsTruthy(InvokeEnumerableProtocol(result, "<", [RubyValue.FromInteger(0, integerClass)], null)) ? -1 : 0;
    }

    private int OptimizedArrayComparison(RubyValue left, RubyValue right)
    {
        if (left.IsSmallInteger && right.IsSmallInteger && ComparisonIsBasic(integerClass, nativeIntegerComparison))
            return left.SmallInteger.CompareTo(right.SmallInteger);
        if (IsBasicComparisonString(left) && IsBasicComparisonString(right) && ComparisonIsBasic(stringClass, nativeStringComparison))
            return PrimitiveStringComparison(left, right);
        if (left.Reference is RubyFloat && right.Reference is RubyFloat && ComparisonIsBasic(floatClass, nativeFloatComparison))
            return PrimitiveFloatComparison(left, right);
        return ArrayComparisonSign(InvokeArrayComparison(left, right), left, right);
    }

    private RubyValue ArrayExtremumCount(RubyArray source, RubyValue argument, RubyBlock? block, bool maximum)
    {
        var requested = StringByteIndex(argument);
        if (requested < 0) throw ArgumentError($"negative size ({requested})");
        if (requested == 0) return new RubyArray(arrayClass, []);
        if (requested > long.MaxValue / 4) throw ArgumentError("too big size");
        // rb_ary_hidden_new rejects representationally impossible VALUE
        // capacities before attempting the physical allocation (4*n > LONG_MAX/8).
        if (requested > long.MaxValue / 32) throw ArgumentError("array size too big");
        // Native preallocates 4*n VALUEs. Managed storage grows as needed, avoiding
        // a platform-specific allocation threshold in this read-only operation.
        var buffer = new List<RubyValue>();
        RubyValue limit = default;
        int Compare(RubyValue a, RubyValue b) => block is null ? OptimizedArrayComparison(a, b) :
            ArrayComparisonSign(block([a, b]), a, b);
        void Filter()
        {
            if (buffer.Count <= requested) return;
            var left = 0;
            var right = buffer.Count - 1;
            while (true)
            {
                var pivot = left + (right - left) / 2;
                Swap(pivot, right);
                pivot = right;
                var pivots = 1;
                var store = left;
                var i = left;
                while (i <= right - pivots)
                {
                    var sign = Compare(buffer[i], buffer[pivot]);
                    if (maximum) sign = -sign;
                    if (sign == 0) { Swap(i, right - pivots); pivots++; continue; }
                    if (sign < 0) { Swap(i, store); store++; }
                    i++;
                }
                var j = store;
                for (i = right; right - pivots < i; i--)
                {
                    if (i <= j) break;
                    Swap(j++, i);
                }
                if (store <= requested && requested <= store + pivots)
                {
                    limit = buffer[store];
                    buffer.RemoveRange((int)requested, buffer.Count - (int)requested);
                    return;
                }
                if (requested < store) right = store - 1;
                else left = store + pivots;
            }
        }
        void Swap(int a, int b) => (buffer[a], buffer[b]) = (buffer[b], buffer[a]);
        for (var i = 0; i < source.Count; i++)
        {
            var entry = source[i];
            if (!limit.IsUnset)
            {
                var sign = Compare(entry, limit);
                if (maximum) sign = -sign;
                if (sign >= 0) continue;
            }
            buffer.Add(entry);
            if (buffer.Count == requested * 4) Filter();
        }
        Filter();
        var result = buffer.ToArray();
        NativeMergeSort(result, Compare);
        // Native max sorts with the original ascending comparator, then reverses.
        if (maximum) Array.Reverse(result);
        return new RubyArray(arrayClass, result).WithNativeCapacity(requested * 4);
    }
}
