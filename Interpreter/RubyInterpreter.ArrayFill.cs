namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayFill(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var minimum = block is null ? 1 : 0;
        var maximum = block is null ? 3 : 2;
        if (arguments.Length < minimum || arguments.Length > maximum)
            throw ArgumentError(arguments.Length, $"{minimum}..{maximum}");

        var array = (RubyArray)receiver.Reference!;
        var selectors = block is null ? arguments[1..] : arguments;
        long start, length;
        // rb_range_beg_len receives the length before duck extraction and
        // endpoint conversions. Unlike #[], fill probes even an Integer.
        var capturedCount = array.Count;
        if (selectors.IsEmpty)
        {
            start = 0;
            length = capturedCount;
        }
        else if (selectors.Length == 1 &&
            TryArraySliceRange(selectors[0], out var begin, out var end, out var excluded))
        {
            start = begin.Reference == nil ? 0 : StringByteIndex(begin);
            var finish = end.Reference == nil ? -1 : StringByteIndex(end);
            if (start < 0)
                start += capturedCount;
            if (start < 0)
                throw new RubyRaisedException(new RubyException(rangeErrorClass,
                    $"{InspectArrayWriteRange(selectors[0])} out of range"), -1);
            if (finish < 0)
                finish += capturedCount;
            if ((!excluded || end.Reference == nil) && finish < long.MaxValue)
                finish++;
            length = finish > start ? finish - start : 0;
        }
        else
        {
            start = selectors[0].Reference == nil ? 0 : StringByteIndex(selectors[0]);
            if (start < 0)
                start = Math.Max(0, start + array.Count);
            // Read Count here, before a possible length callback. This is a
            // separate phase from the captured upper bound of Range selectors.
            length = selectors.Length == 1 || selectors[1].Reference == nil
                ? array.Count - start : StringByteIndex(selectors[1]);
        }

        CheckArrayMutable(receiver);
        array.PrepareForWriteDuringSort();
        if (length < 0)
            return receiver;
        // Native ARY_MAX_SIZE is larger than managed Array.MaxLength. Apply
        // the managed allocation ceiling explicitly, without signed overflow.
        if (start >= Array.MaxLength || length > Array.MaxLength - start)
            throw ArgumentError("argument too big");
        var limit = (int)(start + length);
        // A zero-length selection beyond Count still grows through its start.
        // All newly visible slots are nil before the first block callback.
        if (array.Count < limit)
            array.Store(limit - 1, nil, nil);
        for (var i = (int)start; i < limit; i++)
        {
            var value = block is null ? arguments[0] : block([RubyValue.FromInteger(i, integerClass)]);
            // Native yields before testing live length, so a shrinking callback
            // may receive one final index without a corresponding store.
            if (i >= array.Count)
                break;
            // ARY_SET does not recheck frozen after yielding. Store likewise
            // allows that write while detaching any callback-replaced backing.
            array.Store(i, value, nil);
        }
        return receiver;
    }
}
