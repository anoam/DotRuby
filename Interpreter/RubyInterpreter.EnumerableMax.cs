namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableMax(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "0..1");
        if (!arguments.IsEmpty && !arguments[0].HasSameIdentity(nil))
            return EnumerableExtremumCount(receiver, arguments[0], block, maximum: true);
        RubyValue maximum = default;
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            var entry = EnumerableMinEntry(values);
            if (maximum.IsUnset) maximum = entry;
            else
            {
                // max_ii rereads the live MEMO after the comparator returns.
                var comparison = block is null ? default : block([entry, maximum]);
                var sign = block is null ? OptimizedArrayComparison(entry, maximum) :
                    ArrayComparisonSign(comparison, entry, maximum);
                if (sign > 0) maximum = entry;
            }
            return nil;
        });
        return maximum.IsUnset ? nil : maximum;
    }

}
