namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private (RubyValue Receiver, RubySymbol Name)? pendingRangeMethodMissing;
    private enum MissingCall { Protocol, Super, Explicit, Private }
    private MissingCall missingCall;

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
        bool initializeArityError = false, bool allowsPrivate = true, RubyValue callerSelf = default)
    {
        var lookup = GetLookupClass(receiver);
        // Both rb_funcall and rb_call_super accept private methods. Only super
        // starts after the entry that owns the executing Range method.
        var method = lookup.FindMethod(name, after);
        if (method is { } next)
        {
            if (next.Visibility == RubyMethodVisibility.Protected && !allowsPrivate && !IsProtectedCaller(callerSelf, next))
                return InvokeDeniedProtected(receiver, name, arguments,
                    new RubyCallContext(callerSelf, -1, SourceContext: sourceContext, DefinitionPolicy: definitionPolicy), block);
            if (allowsPrivate || !next.IsPrivate)
                return InvokeProtocolHook(next, receiver, arguments, initializeArityError, block, sourceContext, definitionPolicy);
        }

        missingCall = after is not null ? MissingCall.Super :
            allowsPrivate ? MissingCall.Protocol : method is null ? MissingCall.Explicit : MissingCall.Private;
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
        if (missingCall is MissingCall.Explicit or MissingCall.Private)
        {
            var target = receiver.Reference switch
            {
                var value when value == nil => "nil",
                var value when value == rubyFalse => "false",
                var value when value == rubyTrue => "true",
                RubyClass type => $"class {type.Name}",
                RubyModule module => $"module {module.Name}",
                _ => $"an instance of {receiver.GetClass(integerClass).Name}"
            };
            var message = missingCall == MissingCall.Private
                ? $"private method `{name}' called for {target}"
                : $"undefined method `{name}' for {target}";
            var encoding = System.Text.Ascii.IsValid(message) ? usAsciiEncoding : utf8Encoding;
            var error = CreateNameError(-1, noMethodErrorClass, name, receiver.ToObject(integerClass), message);
            error.Error.RetainedMessage = new RubyString(stringClass, encoding, message);
            return error;
        }
        var reason = missingCall == MissingCall.Super ? "super: no superclass method" : "undefined method";
        return CreateNameError(-1, noMethodErrorClass, name, receiver.ToObject(integerClass),
            $"{reason} `{name}' for an instance of {receiver.GetClass(integerClass).Name}");
    }
}
