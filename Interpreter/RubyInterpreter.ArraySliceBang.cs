namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArraySliceBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        // Unlike delete_at, the variable-arity native entry checks frozen even
        // before arity, conversions and selections which will remove nothing.
        CheckArrayMutable(receiver, block);
        if (arguments.Length is not (1 or 2))
            throw ArrayMutationArityError(arguments.Length, "1..2", block);

        var array = (RubyArray)receiver.Reference!;
        var capturedCount = array.Count;
        long start, length;
        if (arguments.Length == 2)
        {
            start = StringByteIndex(arguments[0]);
            length = StringByteIndex(arguments[1]);
        }
        else if (!arguments[0].IsSmallInteger && TryArraySliceRange(arguments[0], out var begin, out var end, out var excluded))
        {
            // rb_range_beg_len captures length before duck extraction as well
            // as endpoint conversions. Actual Ranges bypass Ruby accessors.
            start = begin.Reference == nil ? 0 : StringByteIndex(begin);
            var finish = end.Reference == nil ? -1 : StringByteIndex(end);
            if (start < 0)
                start += capturedCount;
            if (start < 0 || start > capturedCount)
                return nil;
            if (finish < 0)
                finish += capturedCount;
            if ((!excluded || end.Reference == nil) && finish < long.MaxValue)
                finish++;
            finish = Math.Min(finish, capturedCount);
            length = finish > start ? finish - start : 0;
        }
        else
            // Native scalar path is precisely delete_at, including live bounds
            // and its secondary frozen gate. Selector callbacks run only once.
            return ArrayDeleteAt(receiver, arguments, block);

        // ary_slice_bang_by_rb_ary_splice normalizes against the live receiver.
        if (length < 0)
            return nil;
        if (start < 0)
            start += array.Count;
        if (start < 0 || start > array.Count)
            return nil;
        // Pinned native signed pos+len overflow reaches rb_ary_new4's size
        // error before splice/frozen, rather than clamping the selection.
        if (length > long.MaxValue - start)
            throw new RubyRaisedException(new RubyException(argumentErrorClass, "array size too big"), -1);
        length = Math.Min(length, array.Count - start);
        var removed = new RubyArray(arrayClass, array.Elements.Slice((int)start, (int)length).ToArray()).WithNativeCapacity(length);
        if (length > 0)
        {
            CheckArrayMutable(receiver, block);
            array.RemoveRange((int)start, (int)length);
        }
        return removed;
    }
}
