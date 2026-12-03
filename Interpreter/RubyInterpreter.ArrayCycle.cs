using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayCycle(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "cycle", arguments.ToArray(),
                RubyMethodEnumeratorSize.ArrayCycle);
        var infinite = arguments.IsEmpty || arguments[0].HasSameIdentity(nil);
        var repetitions = infinite ? -1 : StringByteIndex(arguments[0]);
        if (!infinite && repetitions <= 0)
            return nil;
        var array = (RubyArray)receiver.Reference!;
        while (array.Count > 0 && (repetitions < 0 || repetitions-- > 0))
            for (var i = 0; i < array.Count; i++)
                block([array[i]]);
        return nil;
    }

    private RubyValue ArrayCycleSize(RubyMethodEnumerator enumerator)
    {
        var array = (RubyArray)enumerator.Receiver.Reference!;
        if (array.Count == 0)
            return RubyValue.FromInteger(0, integerClass);
        if (enumerator.Arguments.Length == 0 || enumerator.Arguments[0].HasSameIdentity(nil))
            return new RubyFloat(floatClass, double.PositiveInfinity);
        var repetitions = StringByteIndex(enumerator.Arguments[0]);
        if (repetitions <= 0)
            return RubyValue.FromInteger(0, integerClass);
        // Native LONG2FIX narrows the converted signed long to a signed 63-bit
        // Fixnum before multiplication. Count is read after conversion callbacks.
        var fixnum = unchecked(repetitions << 1) >> 1;
        return RubyValue.FromInteger(new BigInteger(array.Count) * fixnum, integerClass);
    }
}
