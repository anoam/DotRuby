namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod defaultRespondTo;
    private readonly RubyMethod defaultRespondToMissing;

    private RubyValue ObjectRespondTo(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is < 1 or > 2) throw ArgumentError(arguments.Length, "1..2");
        var originalName = arguments[0];
        if (originalName.Reference is RubySymbol { EncodedName: not null })
        {
            // Native rb_check_id leaves this distinct binary name unknown.
            // Forward the same interned Symbol and raw include_all to the hook.
            var missing = GetLookupClass(receiver).FindMethod("respond_to_missing?");
            return missing is { } hook && !hook.Method.HasSameImplementation(defaultRespondToMissing)
                ? hook.Invoke(receiver, [originalName, arguments.Length == 2 ? arguments[1] : nil], null)
                : rubyFalse;
        }
        var nameValue = originalName;
        if (nameValue.Reference is not (RubySymbol or RubyString))
        {
            nameValue = OptionalNativeProtocol(nameValue, "to_str");
            if (nameValue.Reference is not RubyString)
            {
                if (!nameValue.HasSameIdentity(nil))
                    throw ClassTypeError(-1, $"can't convert {originalName.GetClass(integerClass).Name} to String ({originalName.GetClass(integerClass).Name}#to_str gives {nameValue.GetClass(integerClass).Name})");
                throw ClassTypeError(-1, $"{Describe(originalName)} is not a symbol nor a string");
            }
        }
        if (nameValue.Reference is RubyString text && !text.ValidEncoding)
            throw new RubyRaisedException(new RubyException(encodingErrorClass,
                $"invalid symbol in encoding {text.Encoding.Name} :{RubyStringFormatter.Quote(text)}"), -1);
        var name = nameValue.Reference is RubySymbol symbol ? symbol.Name : ((RubyString)nameValue.Reference!).Value;
        return RespondToName(receiver, name, arguments.Length == 2 ? arguments[1] : nil);
    }

    private RubyValue RespondToName(RubyValue receiver, string name, RubyValue includeAll,
        bool initializeArityError = false)
    {
        var includePrivate = IsTruthy(includeAll);
        var known = staticIdentifiers.Contains(name);
        if (known && GetLookupClass(receiver).FindMethod(name) is { } method && (includePrivate || !method.IsPrivate))
            return rubyTrue;
        // rb_check_id returns0 for unpinned dynamic symbols/unknown Strings.
        // That branch preserves the hook result AND original include_all value.
        var answer = RespondToMissing(receiver, name, known ? Boolean(includePrivate) : includeAll,
            out _, pinName: known, initializeArityError: initializeArityError);
        return known ? Boolean(IsTruthy(answer)) : answer;
    }

    private RubyValue RespondToMissing(RubyValue receiver, string name, RubyValue includePrivate, out bool custom,
        bool pinName = true, RubyClass? lookup = null, bool initializeArityError = false)
    {
        var method = (lookup ?? GetLookupClass(receiver)).FindMethod("respond_to_missing?");
        custom = method is { } resolved && !resolved.Method.HasSameImplementation(defaultRespondToMissing);
        return custom ? InvokeProtocolHook(method!.Value, receiver,
            [pinName ? InternSymbol(name) : InternDynamicSymbol(name), includePrivate], initializeArityError) : rubyFalse;
    }

    private RubyValue EnumerableSize(RubyValue receiver) => OptionalNativeProtocol(receiver, "size");

    // Preserve the original size/name conversion API: absence means nil there.
    private RubyValue OptionalNativeProtocol(RubyValue receiver, string name)
    {
        var result = CheckNativeProtocol(receiver, name, []);
        return result.IsUnset ? nil : result;
    }

    // rb_check_funcall_default: optional size/to_str and numeric coerce share
    // lookup, but coerce must distinguish Qundef from an implemented nil.
    private RubyValue CheckNativeProtocol(RubyValue receiver, string name, ReadOnlySpan<RubyValue> arguments,
        bool refreshDirectLookup = false, bool initializeArityError = false)
    {
        var lookup = GetLookupClass(receiver);
        var respond = -1;
        if (lookup.FindMethod("respond_to?") is { } hook && !hook.Method.HasSameImplementation(defaultRespondTo))
        {
            var arity = hook.Method.Arity;
            if (arity > 2)
            {
                var message = $"respond_to? must accept 1 or 2 arguments (requires {arity})";
                throw initializeArityError
                    ? CreateBinaryMessageError(argumentErrorClass, message, lookup.FrameBlocks.Current)
                    : ArgumentError(message);
            }
            var answer = InvokeProtocolHook(hook, receiver,
                arity == 1 ? [InternSymbol(name)] : [InternSymbol(name), rubyTrue], initializeArityError);
            respond = IsTruthy(answer) ? 1 : 0;
        }
        if (respond == 0) return default;
        // The count conversion observes an installed singleton method here.
        // Native missing dispatch starts from the class captured before respond_to?.
        var directLookup = refreshDirectLookup ? GetLookupClass(receiver) : lookup;
        if (directLookup.FindMethod(name) is { } method)
            return InvokeProtocolHook(method, receiver, arguments, initializeArityError);
        var missingAnswer = RespondToMissing(receiver, name, rubyTrue, out var customMissingAnswer,
            lookup: refreshDirectLookup ? lookup : null, initializeArityError: initializeArityError);
        if (customMissingAnswer && !IsTruthy(missingAnswer)) return default;
        var missing = lookup.FindMethod("method_missing");
        if (missing is not { } missingMethod || missingMethod.Method.HasSameImplementation(defaultMethodMissing)) return default;
        var forwarded = new RubyValue[arguments.Length + 1];
        forwarded[0] = InternSymbol(name);
        arguments.CopyTo(forwarded.AsSpan(1));
        try { return InvokeProtocolHook(missingMethod, receiver, forwarded, initializeArityError); }
        catch (RubyRaisedException error) when (IsAncestor(error.Error.Class, noMethodErrorClass))
        {
            // check_funcall_failed starts at the actual MM callable owner,
            // including that owner but excluding earlier receiver overrides.
            if (respond > 0 || customMissingAnswer &&
                lookup.FindMethodFrom(name, missingMethod.Entry) is not { IsPrivate: false }) throw;
            return default;
        }
    }

    private (RubyMethod Method, RubyBlock? CallerBlock)? pendingProtocolBinding;

    private RubyValue InvokeProtocolHook(ResolvedMethod method, RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        bool initializeArityError, RubyBlock? block = null, SourceContext? sourceContext = null,
        RubyMethodDefinitionPolicy? definitionPolicy = null)
    {
        if (!initializeArityError)
            return method.Invoke(receiver, arguments, block, sourceContext, definitionPolicy);

        // Ruby binds an interpreted callback before entering its frame. Capture the caller's
        // block only for that binder; the callback body itself receives the requested block.
        var previous = pendingProtocolBinding;
        pendingProtocolBinding = (method.Method, method.Entry.Module.FrameBlocks.Current);
        try { return method.Invoke(receiver, arguments, block, sourceContext, definitionPolicy); }
        finally { pendingProtocolBinding = previous; }
    }
}
