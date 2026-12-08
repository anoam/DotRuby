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

            return InvokeRangeMethod(receiver, name, [], block, owner, sourceContext, definitionPolicy);
        }) { Arity = 0 };

    private RubyValue InvokeRangeMethod(RubyValue receiver, string name, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry? after, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy,
        bool initializeArityError = false)
    {
        var lookup = GetLookupClass(receiver);
        // Both rb_funcall and rb_call_super accept private methods. Only super
        // starts after the entry that owns the executing Range method.
        if (lookup.FindMethod(name, after) is { } next)
            return InvokeProtocolHook(next, receiver, arguments, initializeArityError, block, sourceContext, definitionPolicy);

        rangeMethodMissingIsSuper = after is not null;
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
        try { return InvokeProtocolHook(hook, receiver, missingArguments, initializeArityError, block, sourceContext, definitionPolicy); }
        finally { pendingRangeMethodMissing = previous; }
    }

    private RubyRaisedException RangeMethodMissingError(RubyValue receiver, string name)
    {
        var reason = rangeMethodMissingIsSuper ? "super: no superclass method" : "undefined method";
        return CreateNameError(-1, noMethodErrorClass, name, receiver.ToObject(integerClass),
            $"{reason} `{name}' for an instance of {receiver.GetClass(integerClass).Name}");
    }
}
