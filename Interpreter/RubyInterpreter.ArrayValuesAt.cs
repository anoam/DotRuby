namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayValuesAt(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var array = (RubyArray)receiver.Reference!;
        // array.c captures olen once, before ANY selector callback. Scalar
        // rb_ary_entry still uses the live length after each NUM2LONG.
        var capturedCount = array.Count;
        var result = new List<RubyValue>(arguments.Length);
        long nativeCapacity = arguments.Length switch { <= 3 => 3, <= 8 => 8, <= 18 => 18, <= 38 => 38, <= 78 => 78, _ => arguments.Length };
        void Grow(long minimum)
        {
            nativeCapacity = Math.Min(Array.MaxLength, minimum + Math.Max(nativeCapacity / 2, 16));
        }
        foreach (var selector in arguments)
        {
            if (!selector.IsSmallInteger && TryArraySliceRange(selector, out var begin, out var end, out var excluded))
            {
                var start = begin.Reference == nil ? 0 : StringByteIndex(begin);
                var finish = end.Reference == nil ? -1 : StringByteIndex(end);
                if (start < 0)
                    start += capturedCount;
                if (start < 0)
                    throw new RubyRaisedException(new RubyException(rangeErrorClass,
                        $"{InspectArrayWriteRange(selector)} out of range"), -1);
                if (finish < 0)
                    finish += capturedCount;
                if ((!excluded || end.Reference == nil) && finish < long.MaxValue)
                    finish++;
                var length = finish > start ? finish - start : 0;
                var available = start < capturedCount ? Math.Min(length, capturedCount - start) : 0;
                if (length > Array.MaxLength - result.Count)
                {
                    // The padding path calls rb_ary_store, whose diagnostic
                    // uses the final index (and native signed wrap), after cat.
                    var index = unchecked(result.Count + length - 1);
                    if (index < 0)
                        throw ArrayWriteIndexTooSmall(index, result.Count + (int)available);
                    throw ArrayWriteIndexTooBig(index);
                }
                // Validate and reserve once, before traversing or padding a
                // potentially huge range. Do not dispatch through Ruby #[].
                result.EnsureCapacity(result.Count + (int)length);
                if (result.Count + available > nativeCapacity) Grow(result.Count + available);
                if (length > available && result.Count + length - 1 >= nativeCapacity) Grow(result.Count + length - 1);
                for (long i = 0; i < available; i++)
                {
                    var index = start + i;
                    // Native copies raw backing beyond live Count after a
                    // shrinking callback. Managed cleared-tail storage cannot
                    // expose stale slots: those positions safely become nil.
                    result.Add(index < array.Count ? array[(int)index] : nil);
                }
                for (var i = available; i < length; i++)
                    result.Add(nil);
            }
            else
            {
                var index = StringByteIndex(selector);
                if (index < 0)
                    index += array.Count;
                if (result.Count == Array.MaxLength)
                    throw ArgumentError("array size too big");
                if (result.Count + 1 > nativeCapacity) Grow(result.Count + 1);
                result.Add(index < 0 || index >= array.Count ? nil : array[(int)index]);
            }
        }
        return new RubyArray(arrayClass, result.ToArray()).WithNativeCapacity(arguments.Length).WithNativeRetainedCapacity(nativeCapacity);
    }
}
