namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayMinMax(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is not null)
        {
            // rb_call_super starts after the actual Array method owner, retaining
            // intervening includes and current Enumerable replacements.
            var next = GetLookupClass(receiver).FindMethod("minmax", after: owner)!.Value;
            return next.Invoke(receiver, [], block, sourceContext, definitionPolicy);
        }
        // Native calls its original scalar bodies, bypassing Ruby overrides and
        // each. The pinned GCC build evaluates rb_assoc_new arguments right to
        // left: maximum completes before minimum, while the pair is [min,max].
        var maximum = ArrayMax(receiver, [], null);
        var minimum = ArrayMin(receiver, [], null);
        return new RubyArray(arrayClass, [minimum, maximum]);
    }

    private RubyValue EnumerableMinMax(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        RubyValue minimum = default, maximum = default, last = default;
        int Compare(RubyValue left, RubyValue right) => block is null
            ? OptimizedArrayComparison(left, right)
            : ArrayComparisonSign(block([left, right]), left, right);

        void Update(RubyValue low, RubyValue high)
        {
            if (minimum.IsUnset)
            {
                minimum = low;
                maximum = high;
            }
            else
            {
                if (Compare(low, minimum) < 0) minimum = low;
                if (Compare(high, maximum) > 0) maximum = high;
            }
        }

        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            var entry = EnumerableMinEntry(values);
            if (last.IsUnset)
            {
                last = entry;
                return nil;
            }
            var previous = last;
            // Clear before comparison: a comparison may invoke this callback.
            last = default;
            var sign = Compare(previous, entry);
            if (sign == 0) entry = previous;
            else if (sign < 0) (entry, previous) = (previous, entry);
            Update(entry, previous);
            return nil;
        });
        if (!last.IsUnset) Update(last, last);
        return minimum.IsUnset
            ? new RubyArray(arrayClass, [nil, nil])
            : new RubyArray(arrayClass, [minimum, maximum]);
    }
}
