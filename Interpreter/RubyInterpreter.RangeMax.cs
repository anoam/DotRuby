namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue RangeMax(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        var range = (RubyRange)receiver.Reference!;
        var end = range.End;
        if (end.Reference == nil)
            throw new RubyRaisedException(new RubyException(rangeErrorClass,
                "cannot get the maximum of endless range"), -1);

        var start = range.Start;
        var beginless = start.Reference == nil;
        arguments = RubyMethod.StripKeywords(arguments);
        if (block is not null || !arguments.IsEmpty ||
            (range.ExcludesEnd && !end.IsSmallInteger &&
             !IsAncestor(end.GetClass(integerClass), integerClass.Superclass!)))
        {
            if (beginless)
                throw new RubyRaisedException(new RubyException(rangeErrorClass,
                    "cannot get the maximum of beginless range with custom comparison method"), -1);

            return InvokeRangeMethod(receiver, "max", arguments, block, owner, sourceContext, definitionPolicy);
        }

        var sign = beginless ? -1 : OptimizedArrayComparison(start, end);
        if (sign > 0)
            return nil;
        if (!range.ExcludesEnd)
            return end;
        if (!end.IsInteger)
            throw ClassTypeError(-1, "cannot exclude non Integer end value");
        if (sign == 0)
            return nil;
        if (!start.IsInteger)
            throw ClassTypeError(-1, "cannot exclude end value with non Integer begin value");

        return end.IsSmallInteger
            ? RubyValue.FromInteger(end.SmallInteger - 1, integerClass)
            : InvokeEnumerableProtocol(end, "-", [RubyValue.FromInteger(1, integerClass)], null);
    }
}
