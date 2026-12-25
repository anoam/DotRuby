namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayInsert(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.IsEmpty)
            throw ArrayMutationArityError(0, "1+", block);
        CheckArrayMutable(receiver, block);
        // rb_ary_insert converts even when no objects follow the index.
        var position = StringByteIndex(arguments[0]);
        if (arguments.Length == 1)
            return receiver;

        var array = (RubyArray)receiver.Reference!;
        if (position == -1)
            position = array.Count;
        else if (position < 0)
        {
            var minimum = -(long)array.Count - 1;
            if (position < minimum)
                throw new RubyRaisedException(new RubyException(indexErrorClass,
                    $"index {position} too small for array; minimum: {minimum}"), -1);
            position += array.Count + 1L;
        }

        var values = arguments[1..];
        var retained = Math.Max(position, array.Count);
        if (retained > Array.MaxLength - values.Length)
            throw ArrayWriteIndexTooBig(position >= array.Count ? position : retained + values.Length);
        // Splice's native modify path rechecks frozen after conversion and
        // bounds errors. Varargs are raw values, never replacement to_ary.
        CheckArrayMutable(receiver, block);
        array.Splice((int)position, 0, values, nil);
        return receiver;
    }
}
