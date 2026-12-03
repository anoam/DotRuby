namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableCycle(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var keywords = !arguments.IsEmpty &&
            arguments[^1].Reference is RubyHash { IsKeywordArguments: true, Count: > 0 };
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "cycle", arguments.ToArray(),
                RubyMethodEnumeratorSize.EnumerableCycle) { OriginalKeywords = keywords };

        var count = arguments.IsEmpty ? (RubyValue)nil : arguments[0];
        var repetitions = count.HasSameIdentity(nil) ? -1 : ConvertToNativeLong(count, checkConversionProtocol: true);
        if (!count.HasSameIdentity(nil) && repetitions <= 0)
            return nil;

        var cache = new List<RubyArray>();
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            var packedYield = new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length);
            cache.Add(packedYield);
            YieldCycleEntry(packedYield, block);
            return nil;
        });

        // A retained each callback can append during replay. Only entries
        // captured by the end of the initial traversal are replayed.
        var length = cache.Count;
        if (length == 0)
            return nil;
        while (repetitions < 0 || --repetitions > 0)
            for (var index = 0; index < length; index++)
                YieldCycleEntry(cache[index], block);
        return nil;
    }

    private static void YieldCycleEntry(RubyArray entry, RubyBlock block)
    {
        // For multiple values the block receives this exact Array. Its
        // current length controls how the next repetition yields it.
        switch (entry.Count)
        {
            case 0:
                block([]);
                break;
            case 1:
                block([entry[0]]);
                break;
            default:
                block([entry]);
                break;
        }
    }

    private RubyValue EnumerableCycleSize(RubyMethodEnumerator enumerator)
    {
        var count = enumerator.Arguments.Length == 0 ? (RubyValue)nil : enumerator.Arguments[0];
        var endless = count.HasSameIdentity(nil);
        var repetitions = endless ? 0 : ConvertToNativeLong(count, checkConversionProtocol: true);
        var size = CheckNativeProtocol(enumerator.Receiver, "size", [], refreshDirectLookup: true);
        if (size.IsUnset)
            return nil;
        if (size.HasSameIdentity(nil) || size.IsSmallInteger && size.SmallInteger == 0)
            return size;
        if (endless)
            return new RubyFloat(floatClass, double.PositiveInfinity);
        if (repetitions <= 0)
            return RubyValue.FromInteger(0, integerClass);

        // LONG2FIX keeps the low 63 bits as a signed Fixnum.
        var multiplier = unchecked(repetitions << 1) >> 1;
        var argument = RubyValue.FromInteger(multiplier, integerClass);
        var nativeOwner = size.IsInteger ? integerClass : size.Reference is RubyFloat ? floatClass : null;
        if (nativeOwner is null)
            return InvokeEnumerableProtocol(size, "*", [argument], null);

        // The native numeric operations needed here are still absent from
        // the method tables. Honor overrides up to the native owner, where
        // the built-in would shadow methods farther down the chain.
        var lookup = GetLookupClass(size);
        if (lookup.FindMethod("*") is { } multiply)
        {
            foreach (var ancestor in lookup.Ancestors())
            {
                if (ancestor == multiply.Entry)
                    return multiply.Invoke(size, [argument]);
                if (ancestor.Module == nativeOwner)
                    break;
            }
        }

        return size.Reference is RubyFloat floating
            ? new RubyFloat(floatClass, floating.Value * multiplier)
            : RubyValue.FromInteger(size.Integer * multiplier, integerClass);
    }
}
