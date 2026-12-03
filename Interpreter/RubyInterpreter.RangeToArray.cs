namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private (RubyValue Receiver, RubySymbol Name)? pendingRangeMethodMissing;
    private bool rangeMethodMissingIsSuper;

    private RubyMethod RangeToArrayMethod(string name) => new(false,
        (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
        {
            arguments = RubyMethod.StripKeywords(arguments);
            if (!arguments.IsEmpty)
                throw ArgumentError(arguments.Length, "0");
            if (((RubyRange)receiver.Reference!).End.Reference == nil)
                throw new RubyRaisedException(new RubyException(rangeErrorClass,
                    "cannot convert endless range to an array"), -1);

            return InvokeRangeSuper(receiver, name, [], block, owner, sourceContext, definitionPolicy);
        }) { Arity = 0 };

    private RubyValue InvokeRangeSuper(RubyValue receiver, string name, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        var lookup = GetLookupClass(receiver);
        // rb_call_super uses the current method's original name and starts
        // after its actual owner, with no visibility check on the next entry.
        if (lookup.FindMethod(name, after: owner) is { } next)
            return next.Invoke(receiver, arguments, block, sourceContext, definitionPolicy);

        rangeMethodMissingIsSuper = true;
        var missing = lookup.FindMethod("method_missing");
        if (missing is not { } hook || hook.Method.HasSameImplementation(defaultMethodMissing))
            throw RangeMethodMissingError(receiver, name);

        var symbol = InternSymbol(name);
        var missingArguments = new RubyValue[arguments.Length + 1];
        missingArguments[0] = symbol;
        arguments.CopyTo(missingArguments.AsSpan(1));

        // Restore the enclosing invocation on unwind. The latest missing
        // reason belongs to the execution context and survives nested calls.
        var previous = pendingRangeMethodMissing;
        pendingRangeMethodMissing = (receiver, symbol);
        try { return hook.Invoke(receiver, missingArguments, block, sourceContext, definitionPolicy); }
        finally { pendingRangeMethodMissing = previous; }
    }

    private RubyRaisedException RangeMethodMissingError(RubyValue receiver, string name)
    {
        var reason = rangeMethodMissingIsSuper ? "super: no superclass method" : "undefined method";
        return CreateNameError(-1, noMethodErrorClass, name, receiver.ToObject(integerClass),
            $"{reason} `{name}' for an instance of {receiver.GetClass(integerClass).Name}");
    }
}
