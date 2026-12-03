using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayRepeatedCombination(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        // Native NUM2LONG precedes both Enumerator creation and the live Count.
        var length = StringByteIndex(arguments[0]);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "repeated_combination", arguments.ToArray(),
                RubyMethodEnumeratorSize.ArrayRepeatedCombination);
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
        else if (count != 0)
        {
            // Managed tuple/index arrays are bounded only after native no-allocation branches.
            if (length > Array.MaxLength)
                throw ArgumentError("array size too big");
            var indices = new int[(int)length];
            var values = array.Elements.ToArray();
            for (;;)
            {
                var tuple = new RubyValue[indices.Length];
                for (var i = 0; i < tuple.Length; i++)
                    tuple[i] = values[indices[i]];
                block([new RubyArray(arrayClass, tuple).WithNativeCapacity(tuple.Length)]);
                var position = indices.Length - 1;
                while (position >= 0 && indices[position] == count - 1)
                    position--;
                if (position < 0)
                    break;
                var next = indices[position] + 1;
                for (var i = position; i < indices.Length; i++)
                    indices[i] = next;
            }
        }
        return receiver;
    }

    private RubyValue ArrayRepeatedCombinationSize(RubyMethodEnumerator enumerator)
    {
        // Native captures n before reconverting the ORIGINAL argument on every size read.
        var count = ((RubyArray)enumerator.Receiver.Reference!).Count;
        var length = StringByteIndex(enumerator.Arguments[0]);
        if (length == 0)
            return RubyValue.FromInteger(1, integerClass);
        // Pinned CRuby3.3.14 uses signed long arithmetic and unchecked LONG2FIX,
        // including values outside the 63-bit Fixnum range. Preserve those edge results.
        var top = unchecked(count + length - 1);
        var k = Math.Min(length, unchecked(top - length));
        if (k < 0)
            return RubyValue.FromInteger(0, integerClass);
        if (k == 0)
            return RubyValue.FromInteger(1, integerClass);
        var result = new BigInteger(NativeFixnum(top));
        for (long i = 1; i < k; i++)
        {
            result *= NativeFixnum(unchecked(top - i));
            var divisor = new BigInteger(i + 1);
            result = BigInteger.DivRem(result, divisor, out var remainder);
            if (remainder.Sign < 0)
                result--; // rb_int_idiv floors; BigInteger division truncates toward zero.
        }
        return RubyValue.FromInteger(result, integerClass);
    }

    private static long NativeFixnum(long value) => unchecked(value << 1) >> 1;
}
