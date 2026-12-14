namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayRepeatedPermutation(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        // Native RETURN_SIZED_ENUMERATOR precedes NUM2LONG for this fixed-arity method.
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "repeated_permutation", arguments.ToArray(),
                RubyMethodEnumeratorSize.ArrayRepeatedPermutation);
        var length = StringByteIndex(arguments[0]);
        var array = (RubyArray)receiver.Reference!;
        var count = array.Count;
        if (length < 0)
            return receiver;
        if (length == 0)
            block([new RubyArray(arrayClass, [])]);
        else if (length == 1)
        {
            for (var i = 0; i < array.Count; i++)
                block([new RubyArray(arrayClass, [array[i]])]);
        }
        else
        {
            // Native allocates its index buffer even when n is zero. Apply the
            // managed capacity boundary here, before the empty traversal branch.
            if ((ulong)length > ulong.MaxValue / sizeof(long))
                throw ArgumentError($"malloc: possible integer overflow ({length}*8)");
            if (length > Array.MaxLength)
                throw ArgumentError("array size too big");
            if (count == 0)
                return receiver;
            var indices = new int[(int)length];
            var values = array.Elements.ToArray();
            for (;;)
            {
                var tuple = new RubyValue[indices.Length];
                for (var i = 0; i < tuple.Length; i++)
                    tuple[i] = values[indices[i]];
                block([new RubyArray(arrayClass, tuple).WithNativeCapacity(tuple.Length)]);
                var position = indices.Length - 1;
                while (position >= 0 && ++indices[position] == count)
                    indices[position--] = 0;
                if (position < 0)
                    break;
            }
        }
        return receiver;
    }

    private RubyValue ArrayRepeatedPermutationSize(RubyMethodEnumerator enumerator)
    {
        // rb_ary_repeated_permutation_size captures n before reconverting k.
        var count = ((RubyArray)enumerator.Receiver.Reference!).Count;
        var length = StringByteIndex(enumerator.Arguments[0]);
        if (length < 0)
            return RubyValue.FromInteger(0, integerClass);
        if (count == 0)
            return RubyValue.FromInteger(length == 0 ? 1 : 0, integerClass);
        return PositiveIntegerPower(count, length);
    }
}
