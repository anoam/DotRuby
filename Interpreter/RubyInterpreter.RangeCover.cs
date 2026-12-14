namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue RangeCovers(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool subranges)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var range = (RubyRange)receiver.Reference!;
        var value = arguments[0];
        return Boolean(subranges && value.Reference is RubyRange inner
            ? RangeCoversRange(range, inner)
            : RangeCoversValue(range, value));
    }

    private bool RangeCoversValue(RubyRange range, RubyValue value)
    {
        if (range.Start.Reference != nil && RangeComparison(range.Start, value) is not <= 0)
            return false;
        if (range.End.Reference == nil)
            return true;
        var sign = RangeComparison(value, range.End);
        return range.ExcludesEnd ? sign is < 0 : sign is <= 0;
    }

    private bool RangeCoversRange(RubyRange outer, RubyRange inner)
    {
        if (inner.End.Reference == nil && outer.End.Reference != nil ||
            inner.Start.Reference == nil && outer.Start.Reference != nil)
            return false;
        if (EmptyRangeRegion(inner.Start, inner.End, inner.ExcludesEnd))
            return false;
        if (inner.Start.Reference != nil && !RangeCoversValue(outer, inner.Start))
            return false;

        var ends = RangeComparison(outer.End, inner.End);
        // For two present ends MRI checks nil directly. Its r_less helper
        // treats an incomparable pair as INT_MAX everywhere else.
        if (ends is null && outer.End.Reference != nil && inner.End.Reference != nil)
            return false;
        var endOrder = ends ?? int.MaxValue;
        if (outer.ExcludesEnd == inner.ExcludesEnd)
            return endOrder >= 0;
        if (outer.ExcludesEnd)
            return endOrder > 0;
        if (endOrder >= 0)
            return true;

        RubyValue maximum;
        try
        {
            maximum = InvokeRangeMethod(inner, "max", [], null, null, null, null);
        }
        catch (RubyRaisedException error) when (IsAncestor(error.Error.Class, typeErrorClass))
        {
            return false;
        }
        return maximum.Reference != nil && (RangeComparison(outer.End, maximum) ?? int.MaxValue) >= 0;
    }

    private int? RangeComparison(RubyValue left, RubyValue right, bool initializeArityError = false)
    {
        var result = InvokeRangeMethod(left, "<=>", [right], null, null, null, null, initializeArityError);
        return result.Reference == nil ? null : ArrayComparisonSign(result, left, right);
    }
}
