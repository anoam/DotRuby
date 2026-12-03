using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayPermutation(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        // RETURN_SIZED_ENUMERATOR precedes even arity validation and NUM2LONG.
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "permutation", arguments.ToArray(),
                RubyMethodEnumeratorSize.ArrayPermutation);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        var array = (RubyArray)receiver.Reference!;
        var length = arguments.IsEmpty || arguments[0].HasSameIdentity(nil) ? array.Count : StringByteIndex(arguments[0]);
        var count = array.Count;
        if (length < 0 || length > count)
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
            var values = array.Elements.ToArray();
            var indices = new int[(int)length];
            var next = new int[indices.Length];
            var used = new bool[count];
            var depth = 0;
            while (depth >= 0)
            {
                if (depth == indices.Length)
                {
                    var tuple = new RubyValue[indices.Length];
                    for (var i = 0; i < tuple.Length; i++)
                        tuple[i] = values[indices[i]];
                    block([new RubyArray(arrayClass, tuple).WithNativeCapacity(tuple.Length)]);
                    used[indices[--depth]] = false;
                }
                else if (next[depth] == count)
                {
                    next[depth] = 0;
                    if (--depth >= 0)
                        used[indices[depth]] = false;
                }
                else
                {
                    var index = next[depth]++;
                    if (used[index])
                        continue;
                    indices[depth] = index;
                    used[index] = true;
                    depth++;
                }
            }
        }
        return receiver;
    }

    private RubyValue ArrayPermutationSize(RubyMethodEnumerator enumerator)
    {
        // Unlike iteration, size converts explicit nil and ignores saved tail arity.
        var count = ((RubyArray)enumerator.Receiver.Reference!).Count;
        var length = enumerator.Arguments.Length == 0 ? count : StringByteIndex(enumerator.Arguments[0]);
        // Native multiplication reaches zero for k>n; avoid its callback-free long loop.
        if (length < 0 || length > count)
            return RubyValue.FromInteger(0, integerClass);
        var result = BigInteger.One;
        for (var i = 0; i < length; i++)
            result *= count - i;
        return RubyValue.FromInteger(result, integerClass);
    }
}
