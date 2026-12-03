using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayCombination(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        // NUM2LONG precedes both Enumerator creation and the live length read.
        var length = StringByteIndex(arguments[0]);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "combination", arguments.ToArray(),
                RubyMethodEnumeratorSize.ArrayCombination);
        var array = (RubyArray)receiver.Reference!;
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
            for (var i = 0; i < indices.Length; i++)
                indices[i] = i;
            for (;;)
            {
                var tuple = new RubyValue[indices.Length];
                for (var i = 0; i < tuple.Length; i++)
                    tuple[i] = values[indices[i]];
                block([new RubyArray(arrayClass, tuple).WithNativeCapacity(tuple.Length)]);
                var position = indices.Length - 1;
                while (position >= 0 && indices[position] == count - indices.Length + position)
                    position--;
                if (position < 0)
                    break;
                indices[position]++;
                for (var i = position + 1; i < indices.Length; i++)
                    indices[i] = indices[i - 1] + 1;
            }
        }
        return receiver;
    }

    private RubyValue ArrayCombinationSize(RubyMethodEnumerator enumerator)
    {
        // Native size captures n BEFORE reconverting the saved original object.
        var count = ((RubyArray)enumerator.Receiver.Reference!).Count;
        var length = StringByteIndex(enumerator.Arguments[0]);
        if (length < 0 || length > count)
            return RubyValue.FromInteger(0, integerClass);
        var k = (int)Math.Min(length, count - length);
        var result = BigInteger.One;
        for (var i = 1; i <= k; i++)
            result = result * (count - i + 1) / i;
        return RubyValue.FromInteger(result, integerClass);
    }
}
