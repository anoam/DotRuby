namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue RangeMin(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        var range = (RubyRange)receiver.Reference!;
        if (range.Start.Reference == nil)
            throw new RubyRaisedException(new RubyException(rangeErrorClass,
                "cannot get the minimum of beginless range"), -1);

        arguments = RubyMethod.StripKeywords(arguments);
        if (block is not null)
        {
            if (range.End.Reference == nil)
                throw new RubyRaisedException(new RubyException(rangeErrorClass,
                    "cannot get the minimum of endless range with custom comparison method"), -1);

            return InvokeRangeMethod(receiver, "min", arguments, block, owner, sourceContext, definitionPolicy);
        }

        if (!arguments.IsEmpty)
            return RangeFirst(receiver, arguments);

        var sign = range.End.Reference == nil ? -1 : OptimizedArrayComparison(range.Start, range.End);
        return sign > 0 || (sign == 0 && range.ExcludesEnd) ? nil : range.Start;
    }
}
