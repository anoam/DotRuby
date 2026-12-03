namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableEachCons(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var keywords = !arguments.IsEmpty &&
            arguments[^1].Reference is RubyHash { IsKeywordArguments: true, Count: > 0 };
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var count = arguments[0];
        var length = EnumerableEachConsLength(count);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_cons", [count],
                RubyMethodEnumeratorSize.EnumerableEachCons) { OriginalKeywords = keywords };

        var size = CheckNativeProtocol(receiver, "size", [], refreshDirectLookup: true);
        // FIX2ULONG treats negative Fixnums as unsigned values larger than any valid length.
        if (size.IsSmallInteger && size.SmallInteger >= 0 && size.SmallInteger < length)
            return receiver;
        if (length > long.MaxValue / sizeof(long))
            throw ArgumentError("array size too big");

        var window = new RubyArray(arrayClass, []).WithNativeCapacity(length);
        var recycle = block.Target is BytecodeBlockInvocation { Arity: 0 or > 1 };
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            var entry = EnumerableMinEntry(values);
            CheckArrayMutable(window);
            if (window.Count == length)
                window.RemoveEndpoint(1, last: false, nil, scalar: true);
            window.Append(entry);
            if (window.Count != length)
                return nil;

            var yielded = recycle
                ? window
                : new RubyArray(arrayClass, window.Elements.ToArray()).WithNativeCapacity(length);
            return block([yielded]);
        });
        return receiver;
    }

    private long EnumerableEachConsLength(RubyValue count)
    {
        var length = ConvertToNativeLong(count, checkConversionProtocol: true);
        return length > 0 ? length : throw ArgumentError("invalid size");
    }

    private RubyValue EnumerableEachConsSize(RubyMethodEnumerator enumerator)
    {
        var length = EnumerableEachConsLength(enumerator.Arguments[0]);
        var size = CheckNativeProtocol(enumerator.Receiver, "size", [], refreshDirectLookup: true);
        if (size.IsUnset || size.HasSameIdentity(nil))
            return nil;

        var offset = RubyValue.FromInteger(1 - length, integerClass);
        var adjusted = size.IsInteger
            ? RubyInteger.Add(integerClass, size, [offset])
            : InvokeCoercionMessage(size, "+", [offset]);
        var zero = RubyValue.FromInteger(0, integerClass);
        return OptimizedArrayComparison(adjusted, zero) < 0 ? zero : adjusted;
    }
}
