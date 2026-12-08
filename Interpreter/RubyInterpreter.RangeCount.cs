namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue RangeCount(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.IsEmpty && block is null)
        {
            var range = (RubyRange)receiver.Reference!;
            if (range.Start.Reference == nil || range.End.Reference == nil)
                return new RubyFloat(floatClass, double.PositiveInfinity);

            var integer = range.Start.IsInteger
                ? (RubyValue)rubyTrue
                : CheckNativeProtocol(range.Start, "integer?", [], refreshDirectLookup: true);
            if (!integer.IsUnset && IsTruthy(integer))
            {
                var size = RangeSize(range);
                if (size.Reference != nil)
                    return size;
            }
        }

        return InvokeRangeMethod(receiver, "count", arguments, block, owner, sourceContext, definitionPolicy);
    }
}
