namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArraySortByBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArrayMutationArityError(arguments.Length, "0", block);
        if (block is null) return new RubyMethodEnumerator(enumeratorClass, receiver, "sort_by!", []);
        CheckArrayMutable(receiver, block);
        ((RubyArray)receiver.Reference!).PrepareForWrite();
        // array.c's ifunc bridge forwards exactly one first argument (nil for
        // zero yields), even when a current private sort_by yields many values.
        var sorted = InvokeEnumerableProtocol(receiver, "sort_by", [],
            values => block([values.IsEmpty ? (RubyValue)nil : values[0]]));
        ArrayReplace(receiver, [sorted], block);
        return receiver;
    }

    private RubyValue EnumerableSortBy(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null) return new RubyMethodEnumerator(enumeratorClass, receiver, "sort_by", [],
            RubyMethodEnumeratorSize.EnumerableSize);
        var initialCapacity = receiver.Reference is RubyArray array ? (long)array.Count * 2 : 0;
        var integerBasic = ComparisonIsBasic(integerClass, nativeIntegerComparison);
        var floatBasic = ComparisonIsBasic(floatClass, nativeFloatComparison);
        var uniform = (integerBasic && floatBasic ? 4 : 0) | (floatBasic ? 2 : 0) | (integerBasic ? 1 : 0);
        var entries = new List<(RubyValue Key, RubyValue Entry)>();
        var returned = false;
        var tailResized = false;
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            // enum_yield sends no arguments for a zero-yield, and one packed
            // entry otherwise. Its key callback precedes BOTH reentry guards.
            var key = values.IsEmpty ? block([]) : block([entry]);
            if (returned || tailResized) throw SortByReentered();
            uniform &= key.IsSmallInteger ? 5 : key.Reference is RubyFloat ? 6 : 0;
            entries.Add((key, entry));
            return nil;
        });
        tailResized = entries.Count % 16 != 0;
        // Later retained callbacks with a full tail may populate the private
        // buffer without changing the already collected sorting work.
        var work = entries.ToArray();
        if (uniform != 0) UniformSortBy(work);
        else
        {
            // Configured GNU qsort_r compares pairs with OPTIMIZED_CMP,
            // whose Float shortcut requires BOTH operands to be Float.
            var indices = Enumerable.Range(0, work.Length)
                .Select(i => RubyValue.FromInteger(i, integerClass)).ToArray();
            NativeMergeSort(indices, (left, right) =>
            {
                if (returned) throw SortByReentered();
                return OptimizedArrayComparison(work[(int)left.SmallInteger].Key, work[(int)right.SmallInteger].Key);
            });
            work = indices.Select(i => work[(int)i.SmallInteger]).ToArray();
        }
        // A retained full-buffer callback can append COMPLETE groups of16
        // while qsort compares its original range. Native's final folding reads
        // the resulting live length; an unfinished buffer is not appended again.
        var appended = (entries.Count - work.Length) / 16 * 16;
        var payloads = work.Select(pair => pair.Entry)
            .Concat(entries.Skip(work.Length).Take(appended).Select(pair => pair.Entry)).ToArray();
        returned = true;
        return new RubyArray(arrayClass, payloads)
            .WithNativeSortByCapacity(initialCapacity);
    }

    private RubyRaisedException SortByReentered() =>
        new(new RubyException(runtimeErrorClass, "sort_by reentered"), -1);

    // enum.c rb_uniform_intro_sort_2: sorted scan, insertion threshold16,
    // median-of-three partition with right-first recursion and NORMAL depth
    // fallback heapsort. Pair swaps preserve the native identities of ties.
    private void UniformSortBy((RubyValue Key, RubyValue Entry)[] values)
    {
        int Compare(RubyValue a, RubyValue b)
        {
            if (a.IsSmallInteger && b.IsSmallInteger) return a.SmallInteger.CompareTo(b.SmallInteger);
            if (a.IsSmallInteger) return -FloatCompare(b, a);
            return FloatCompare(a, b);
        }
        int FloatCompare(RubyValue a, RubyValue b)
        {
            var x = ((RubyFloat)a.Reference!).Value;
            var result = b.IsSmallInteger ? -CompareStringProtocolIntegerFloat(b.Integer, x) :
                double.IsNaN(x) || double.IsNaN(((RubyFloat)b.Reference!).Value) ? null :
                (int?)x.CompareTo(((RubyFloat)b.Reference!).Value);
            if (result is null) throw ComparisonError(a, b);
            return result.Value;
        }
        bool Less(RubyValue a, RubyValue b) => Compare(a, b) < 0;
        for (var i = 1; i < values.Length; i++)
        {
            if (Compare(values[i - 1].Key, values[i].Key) <= 0) continue;
            Intro(0, values.Length, 2 * (System.Numerics.BitOperations.Log2((uint)values.Length)));
            break;
        }
        void Swap(int a, int b) => (values[a], values[b]) = (values[b], values[a]);
        void Intro(int start, int end, int depth)
        {
            if (end - start <= 16)
            {
                for (var index = start + 1; index < end; index++)
                {
                    var temp = values[index];
                    var insertion = index;
                    if (Less(temp.Key, values[start].Key))
                        while (start < insertion) { values[insertion] = values[insertion - 1]; insertion--; }
                    else
                        while (Less(temp.Key, values[insertion - 1].Key)) { values[insertion] = values[insertion - 1]; insertion--; }
                    values[insertion] = temp;
                }
                return;
            }
            if (depth == 0)
            {
                var n = end - start;
                for (var offset = n >> 1; offset > 0;) Down(start, --offset, n - 1);
                for (var offset = n - 1; offset > 0;)
                {
                    Swap(start, start + offset);
                    Down(start, 0, --offset);
                }
                return;
            }
            var a = values[start].Key;
            var b = values[start + ((end - start) >> 1)].Key;
            var c = values[end - 1].Key;
            var pivot = Less(a, b) ? Less(b, c) ? b : Less(c, a) ? a : c :
                Less(c, b) ? b : Less(a, c) ? a : c;
            var i = start;
            var j = end - 1;
            do
            {
                while (Less(values[i].Key, pivot)) i++;
                while (Less(pivot, values[j].Key)) j--;
                if (i <= j) { Swap(i, j); i++; j--; }
            } while (i <= j);
            j++;
            if (end - j > 1) Intro(j, end, depth - 1);
            if (i - start > 1) Intro(start, i, depth - 1);
        }
        void Down(int start, int offset, int length)
        {
            var temp = values[start + offset];
            int child;
            while ((child = (offset << 1) + 1) <= length)
            {
                if (child < length && Less(values[start + child].Key, values[start + child + 1].Key)) child++;
                if (!Less(temp.Key, values[start + child].Key)) break;
                values[start + offset] = values[start + child];
                offset = child;
            }
            values[start + offset] = temp;
        }
    }
}
