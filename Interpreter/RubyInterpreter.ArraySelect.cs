namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArraySelect(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string methodName)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, methodName, []);

        var source = (RubyArray)receiver.Reference!;
        var result = new RubyArray(arrayClass, []).WithNativeCapacity(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            var element = source[i];
            if (IsTruthy(block([element])))
                // Native select re-reads the source after yielding, unlike map.
                result.Append(i < source.Count ? source[i] : nil);
        }
        return result;
    }

    private RubyValue ArraySelectBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string methodName)
    {
        if (!arguments.IsEmpty)
            throw ArrayMutationArityError(arguments.Length, "0", block);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, methodName, []);

        return ArrayFilterInPlace(receiver, block, keep: true, detachInitially: true);
    }

    private RubyValue ArrayFilterInPlace(RubyValue receiver, RubyBlock block, bool keep, bool detachInitially)
    {
        CheckArrayMutable(receiver, block);
        var source = (RubyArray)receiver.Reference!;
        if (detachInitially)
            source.PrepareForWrite();
        var i = 0;
        var j = 0;
        try
        {
            for (; i < source.Count; i++)
            {
                var element = source[i];
                if (IsTruthy(block([element])) != keep)
                    continue;
                if (i != j)
                {
                    CheckArrayMutable(receiver, block);
                    source.Store(j, element, nil);
                }
                j++;
            }
            return i == j ? nil : receiver;
        }
        finally
        {
            // Only completed iterations belong to the processed prefix. Keep
            // the current element and unprocessed tail on errors/nonlocal exits.
            if (j < source.Count && j < i)
            {
                CheckArrayMutable(receiver, block);
                source.RemoveRange(j, Math.Min(i, source.Count) - j);
            }
        }
    }
}
