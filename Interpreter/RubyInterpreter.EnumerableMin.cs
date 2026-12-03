namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableMin(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "0..1");
        if (!arguments.IsEmpty && !arguments[0].HasSameIdentity(nil))
            return EnumerableExtremumCount(receiver, arguments[0], block, maximum: false);
        RubyValue minimum = default;
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            var entry = EnumerableMinEntry(values);
            if (minimum.IsUnset) minimum = entry;
            else
            {
                // min_ii rereads the live MEMO after the comparator returns.
                var comparison = block is null ? default : block([entry, minimum]);
                var sign = block is null ? OptimizedArrayComparison(entry, minimum) :
                    ArrayComparisonSign(comparison, entry, minimum);
                if (sign < 0) minimum = entry;
            }
            return nil;
        });
        return minimum.IsUnset ? nil : minimum;
    }

    private RubyValue EnumerableMinEntry(ReadOnlySpan<RubyValue> values)
    {
        // The native C callback consumes invocation keywords before packing.
        values = RubyMethod.StripKeywords(values);
        return values.Length switch
        {
            0 => nil,
            1 => values[0],
            _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
        };
    }

    private RubyValue EnumerableExtremumCount(RubyValue receiver, RubyValue argument, RubyBlock? block, bool maximum)
    {
        var requested = StringByteIndex(argument);
        if (requested < 0) throw ArgumentError($"negative size ({requested})");
        if (requested == 0) return new RubyArray(arrayClass, []);
        if (requested > long.MaxValue / 4) throw ArgumentError("too big size");
        if (requested > long.MaxValue / 32) throw ArgumentError("array size too big");
        var bufmax = requested * 4;
        var buffer = new List<RubyValue>();
        long curlen = 0;
        RubyValue limit = default;
        var published = false;
        // Track the actual hidden allocation's GC slot separately from its
        // mutable heap capacity, including every push and rb_ary_resize.
        var slot = bufmax > 78 ? 3 : bufmax <= 3 ? 3 : bufmax <= 8 ? 8 :
            bufmax <= 18 ? 18 : bufmax <= 38 ? 38 : 78;
        long capacity = Math.Max(bufmax, slot);
        int Compare(RubyValue a, RubyValue b)
        {
            if (block is null)
            {
                // OPTIMIZED_CMP bypasses cmpint_reenter_check for these paths.
                if (a.IsSmallInteger && b.IsSmallInteger && ComparisonIsBasic(integerClass, nativeIntegerComparison))
                    return a.SmallInteger.CompareTo(b.SmallInteger);
                if (IsBasicComparisonString(a) && IsBasicComparisonString(b) && ComparisonIsBasic(stringClass, nativeStringComparison))
                    return PrimitiveStringComparison(a, b);
                if (a.Reference is RubyFloat && b.Reference is RubyFloat && ComparisonIsBasic(floatClass, nativeFloatComparison))
                    return PrimitiveFloatComparison(a, b);
            }
            var sign = ArrayComparisonSign(block is null ? InvokeArrayComparison(a, b) : block([a, b]), a, b);
            if (published) throw new RubyRaisedException(new RubyException(runtimeErrorClass, maximum ? "max reentered" : "min reentered"), -1);
            return sign;
        }
        void Swap(int a, int b) => (buffer[a], buffer[b]) = (buffer[b], buffer[a]);
        void Filter()
        {
            if (curlen <= requested) return;
            var left = 0;
            var right = checked((int)curlen - 1);
            int store;
            while (true)
            {
                var pivot = left + (right - left) / 2;
                Swap(pivot, right);
                pivot = right;
                var pivots = 1;
                store = left;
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
                if (store <= requested && requested <= store + pivots) break;
                if (requested < store) right = store - 1;
                else left = store + pivots;
            }
            limit = buffer[store];
            curlen = requested;
            var previousLength = buffer.Count;
            if (requested < previousLength)
            {
                buffer.RemoveRange((int)requested, previousLength - (int)requested);
                if (requested <= slot) capacity = slot;
                else if (previousLength > requested + 16) capacity = requested;
            }
            else while (buffer.Count < requested) buffer.Add(nil);
        }
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            var entry = EnumerableMinEntry(values);
            if (!limit.IsUnset)
            {
                var sign = Compare(entry, limit);
                if (maximum) sign = -sign;
                if (sign >= 0) return nil;
            }
            if (buffer.Count == capacity) capacity = buffer.Count + 1L + Math.Max(capacity / 2, 16);
            buffer.Add(entry);
            curlen++;
            if (curlen == bufmax) Filter();
            return nil;
        });
        Filter();
        NativeNminSort(buffer, Compare, buffer.Count);
        // rb_nmin_run reverses the entire live array, including callback tails.
        if (maximum) buffer.Reverse();
        published = true;
        return new RubyArray(arrayClass, buffer.ToArray()).WithNativeCapacity(bufmax)
            .WithNativeRetainedCapacity(capacity);
    }

    // Same configured GNU qsort_r merge schedule as NativeMergeSort. Access
    // the live hidden buffer: a callback can append outside the original range.
    private static void NativeNminSort(List<RubyValue> values, Func<RubyValue, RubyValue, int> compare, int sortLength)
    {
        if (sortLength < 2) return;
        var scratch = new RubyValue[sortLength];
        Sort(0, sortLength);
        void Sort(int start, int length)
        {
            if (length < 2) return;
            var leftLength = length / 2;
            var middle = start + leftLength;
            var end = start + length;
            Sort(start, leftLength);
            Sort(middle, length - leftLength);
            var left = start;
            var right = middle;
            var output = start;
            while (left < middle && right < end)
                scratch[output++] = compare(values[left], values[right]) <= 0 ? values[left++] : values[right++];
            while (left < middle) scratch[output++] = values[left++];
            for (var i = start; i < output; i++) values[i] = scratch[i];
        }
    }
}
