namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableMinBy(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var keywords = !arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true };
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "0..1");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "min_by", arguments.ToArray(),
                RubyMethodEnumeratorSize.EnumerableSizeWithArguments) { OriginalKeywords = keywords && !arguments.IsEmpty };
        if (!arguments.IsEmpty && !arguments[0].HasSameIdentity(nil))
            return EnumerableMinByCount(receiver, arguments[0], block);
        RubyValue minimumKey = default;
        RubyValue minimum = nil;
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            var entry = EnumerableMinEntry(values);
            var key = values.IsEmpty ? block([]) : block([entry]);
            // min_by_i reads the GC memo AFTER key (nested keys can fill it).
            if (minimumKey.IsUnset || OptimizedArrayComparison(key, minimumKey) < 0)
            {
                minimumKey = key;
                minimum = entry;
            }
            return nil;
        });
        return minimum;
    }

    private RubyValue EnumerableMinByCount(RubyValue receiver, RubyValue argument, RubyBlock block)
    {
        var requested = StringByteIndex(argument);
        if (requested < 0) throw ArgumentError($"negative size ({requested})");
        if (requested == 0) return new RubyArray(arrayClass, []);
        if (requested > long.MaxValue / 8) throw ArgumentError("too big size");
        if (requested > long.MaxValue / 64) throw ArgumentError("array size too big");
        var bufmax = requested * 4;
        var factory = requested * 8;
        var buffer = new List<RubyValue>();
        long curlen = 0;
        RubyValue limit = default;
        var published = false;
        // Track the actual hidden allocation's GC slot separately from its
        // mutable heap capacity, including every push and rb_ary_resize.
        var slot = factory > 78 ? 3 : factory <= 3 ? 3 : factory <= 8 ? 8 :
            factory <= 18 ? 18 : factory <= 38 ? 38 : 78;
        long capacity = Math.Max(factory, slot);
        int Compare(RubyValue a, RubyValue b)
        {
            {
                // OPTIMIZED_CMP bypasses cmpint_reenter_check for these paths.
                if (a.IsSmallInteger && b.IsSmallInteger && ComparisonIsBasic(integerClass, nativeIntegerComparison))
                    return a.SmallInteger.CompareTo(b.SmallInteger);
                if (IsBasicComparisonString(a) && IsBasicComparisonString(b) && ComparisonIsBasic(stringClass, nativeStringComparison))
                    return PrimitiveStringComparison(a, b);
                if (a.Reference is RubyFloat && b.Reference is RubyFloat && ComparisonIsBasic(floatClass, nativeFloatComparison))
                    return PrimitiveFloatComparison(a, b);
            }
            var sign = ArrayComparisonSign(InvokeArrayComparison(a, b), a, b);
            if (published) throw new RubyRaisedException(new RubyException(runtimeErrorClass, "min_by reentered"), -1);
            return sign;
        }
        void Swap(int a, int b)
        {
            (buffer[a * 2], buffer[b * 2]) = (buffer[b * 2], buffer[a * 2]);
            (buffer[a * 2 + 1], buffer[b * 2 + 1]) = (buffer[b * 2 + 1], buffer[a * 2 + 1]);
        }
        void Resize(int length)
        {
            var old = buffer.Count;
            if (old == length) return;
            if (length < old)
            {
                buffer.RemoveRange(length, old - length);
                if (length <= slot) capacity = slot;
                else if (old > length + 16) capacity = length;
            }
            else while (buffer.Count < length) buffer.Add(nil);
        }
        void Push(RubyValue value)
        {
            if (buffer.Count == capacity) capacity = buffer.Count + 1L + Math.Max(capacity / 2, 16);
            buffer.Add(value);
        }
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
                    var sign = Compare(buffer[i * 2], buffer[pivot * 2]);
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
            limit = buffer[store * 2];
            curlen = requested;
            Resize(checked((int)requested * 2));
        }
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            var entry = EnumerableMinEntry(values);
            // Capture the packed entry before key; reread live limit after key.
            var key = values.IsEmpty ? block([]) : block([entry]);
            if (!limit.IsUnset)
            {
                var sign = Compare(key, limit);
                if (sign >= 0) return nil;
            }
            // Native makes TWO separate rb_ary_push calls.
            Push(key);
            Push(entry);
            curlen++;
            if (curlen == bufmax) Filter();
            return nil;
        });
        Filter();
        NativeNminPairSort(buffer, Compare, buffer.Count / 2);
        // qsort fixes its range before callbacks, but fold reads ALL live pairs.
        var rawLength = buffer.Count;
        for (var i = 1; i < rawLength; i += 2) buffer[i / 2] = buffer[i];
        Resize(rawLength / 2);
        published = true;
        return new RubyArray(arrayClass, buffer.ToArray()).WithNativeCapacity(factory)
            .WithNativeRetainedCapacity(capacity);
    }

    private static void NativeNminPairSort(List<RubyValue> values, Func<RubyValue, RubyValue, int> compare, int sortLength)
    {
        if (sortLength < 2) return;
        var scratch = new (RubyValue Key, RubyValue Entry)[sortLength];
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
                {
                var index = compare(values[left * 2], values[right * 2]) <= 0 ? left++ : right++;
                scratch[output++] = (values[index * 2], values[index * 2 + 1]);
            }
            while (left < middle) { scratch[output++] = (values[left * 2], values[left * 2 + 1]); left++; }
            for (var i = start; i < output; i++) { values[i * 2] = scratch[i].Key; values[i * 2 + 1] = scratch[i].Entry; }
        }
    }
}
