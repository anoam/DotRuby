namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue RangeMinMax(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        if (block is not null)
            return InvokeRangeMethod(receiver, "minmax", [], block, owner, sourceContext, definitionPolicy);

        // The pinned CRuby build evaluates rb_assoc_new's arguments right to left.
        var maximum = InvokeRangeMethod(receiver, "max", [], null, null, sourceContext, definitionPolicy);
        var minimum = InvokeRangeMethod(receiver, "min", [], null, null, sourceContext, definitionPolicy);
        return new RubyArray(arrayClass, [minimum, maximum]);
    }
}
