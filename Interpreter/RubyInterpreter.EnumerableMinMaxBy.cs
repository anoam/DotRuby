namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableMinMaxBy(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "minmax_by", [],
                RubyMethodEnumeratorSize.EnumerableSize);

        RubyValue minimumKey = default, maximumKey = default, pendingKey = default;
        RubyValue minimum = nil, maximum = nil, pending = default;
        void Update(RubyValue lowKey, RubyValue highKey, RubyValue low, RubyValue high)
        {
            if (minimumKey.IsUnset)
            {
                minimumKey = lowKey;
                maximumKey = highKey;
                minimum = low;
                maximum = high;
            }
            else
            {
                if (OptimizedArrayComparison(lowKey, minimumKey) < 0)
                {
                    minimumKey = lowKey;
                    minimum = low;
                }
                // Reread the live maximum AFTER the minimum comparison, which
                // may itself invoke the retained each callback.
                if (OptimizedArrayComparison(highKey, maximumKey) > 0)
                {
                    maximumKey = highKey;
                    maximum = high;
                }
            }
        }

        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            var entry = EnumerableMinEntry(values);
            var key = values.IsEmpty ? block([]) : block([entry]);
            // Both the packed entry and key are captured before reading memo.
            if (pendingKey.IsUnset)
            {
                pendingKey = key;
                pending = entry;
                return nil;
            }
            var previousKey = pendingKey;
            var previous = pending;
            pendingKey = default;
            var sign = OptimizedArrayComparison(previousKey, key);
            if (sign == 0)
            {
                entry = previous;
                key = previousKey;
            }
            else if (sign < 0)
            {
                (entry, previous) = (previous, entry);
                (key, previousKey) = (previousKey, key);
            }
            Update(key, previousKey, entry, previous);
            return nil;
        });
        // Native leaves pending live during odd-tail update and afterwards.
        if (!pendingKey.IsUnset) Update(pendingKey, pendingKey, pending, pending);
        return new RubyArray(arrayClass, [minimum, maximum]).WithNativeCapacity(2);
    }
}
