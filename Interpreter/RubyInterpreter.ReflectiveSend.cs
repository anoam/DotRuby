using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private (RubyValue Receiver, RubySymbol Name)? pendingReflectiveMethodMissing;
    private DispatchMethodMissing? pendingDispatchMethodMissing;
    private bool publicMissingActive;
    private RubyMethodVisibility? publicMissingVisibility;
    private ExecutionFrame? publicSendFrame;

    private readonly record struct DispatchMethodMissing(RubyValue Receiver, RubySymbol Name,
        RubyMethodVisibility? DeniedVisibility, bool UsesPublicReason);

    private RubyValue ReflectiveSend(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy) =>
        ReflectiveSend(receiver, arguments, block, owner, sourceContext, definitionPolicy, publicOnly: false);

    private RubyValue PublicSend(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        // public_send leaves a native frame when the target is another native
        // method. A Ruby target or callback establishes its own caller frame.
        var previous = publicSendFrame;
        publicSendFrame = currentRubyFrame;
        try { return ReflectiveSend(receiver, arguments, block, owner, sourceContext, definitionPolicy, publicOnly: true); }
        finally { publicSendFrame = previous; }
    }

    private RubyValue ReflectiveSend(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy, bool publicOnly)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();

        // public_send enters a native frame with its attached block. Optimized
        // send and __send__ use the enclosing frame until they dispatch.
        var callerBlock = owner.Module.FrameBlocks.Current;
        if (arguments.IsEmpty || arguments.Length == 1 &&
            arguments[0].Reference is RubyHash { IsKeywordArguments: true, Count: 0 })
            throw CreateBinaryMessageError(argumentErrorClass, "no method name given", callerBlock);

        // vm_call_symbol captures the class before rb_check_id, but reads its live method table
        // after name conversion. Installing a first singleton class changes only later lookups.
        var capturedLookup = publicOnly ? null : GetLookupClass(receiver);
        var requested = arguments[0];
        var symbol = requested.Reference as RubySymbol;
        var text = symbol is null ? ReflectiveNameString(requested, callerBlock) : SymbolNameString(symbol);
        var sourceName = symbol?.EncodedName is null && (text.Encoding == utf8Encoding || text.AsciiOnly)
            ? text.Value : null;
        var context = new RubyCallContext(receiver, -1, AllowsPrivate: true,
            SourceContext: sourceContext, DefinitionPolicy: definitionPolicy);
        var lookup = capturedLookup ?? GetLookupClass(receiver);
        var target = sourceName is not null ? lookup.FindMethod(sourceName) : null;
        // rb_method_call_status permits a direct call to method_missing itself.
        if (target is { } resolved && (!publicOnly || resolved.IsPublic || sourceName == "method_missing"))
        {
            if (publicOnly && resolved.Method.HasSameImplementation(defaultMethodMissing))
                return InvokePublicDefaultMissing(receiver, arguments[1..], callerBlock);
            return receiver.SendResolvedMessage(this, sourceName!, resolved, arguments[1..], in context, block,
                nativeBinding: true);
        }

        // For a known ID the VM's ordinary missing path checks the receiver's current class.
        // For an unknown name vm_call_symbol goes directly to method_missing on the captured class.
        var knownId = sourceName is not null && staticIdentifiers.Contains(sourceName);
        var missingLookup = !publicOnly && knownId
            ? GetLookupClass(receiver) : lookup;
        var fallback = missingLookup.FindMethod("method_missing");
        var basicFallback = fallback is { } hook && hook.Method.HasSameImplementation(defaultMethodMissing);
        // The C missing dispatcher updates the reason that a later super reads.
        // The C entry's early unknown-ID error with a basic hook leaves that
        // reason alone. The VM's permissive send resets it even on that path.
        if ((publicOnly || publicMissingActive) && (!publicOnly || target is not null || knownId || !basicFallback))
            publicMissingVisibility = target?.Visibility;
        if (fallback is not { } missing)
            throw CreateDispatchMethodError(receiver, text, deniedVisibility: target?.Visibility);
        if (basicFallback)
        {
            // The C entry retains the original name object in NoMethodError
            // when rb_check_id cannot find an ID and no custom hook handles it.
            var originalName = publicOnly && target is null && !knownId && symbol is null
                ? requested : default;
            throw CreateDispatchMethodError(receiver, text, deniedVisibility: target?.Visibility, originalName: originalName);
        }

        symbol ??= InternDynamicSymbol(text);
        var forwarded = arguments.ToArray();
        forwarded[0] = symbol;
        if (publicOnly)
            return InvokeDispatchMethodMissing(receiver, symbol, target?.Visibility, missing, forwarded, in context,
                block, usesPublicReason: true);

        var previous = pendingReflectiveMethodMissing;
        pendingReflectiveMethodMissing = (receiver, symbol);
        try
        {
            return receiver.SendResolvedMessage(this, "method_missing", missing, forwarded, in context, block,
                nativeBinding: true);
        }
        finally
        {
            pendingReflectiveMethodMissing = previous;
        }
    }

    private RubyValue InvokeDispatchMethodMissing(RubyValue receiver, RubySymbol symbol,
        RubyMethodVisibility? deniedVisibility, ResolvedMethod missing, ReadOnlySpan<RubyValue> arguments,
        in RubyCallContext context, RubyBlock? block, bool usesPublicReason = false)
    {
        var previous = pendingDispatchMethodMissing;
        var wasPublicMissingActive = publicMissingActive;
        publicMissingActive |= usesPublicReason;
        pendingDispatchMethodMissing = new DispatchMethodMissing(receiver, symbol, deniedVisibility, usesPublicReason);
        try
        {
            return InvokeProtocolHook(missing, receiver, arguments, initializeArityError: true, block,
                context.SourceContext, context.DefinitionPolicy);
        }
        finally
        {
            publicMissingActive = wasPublicMissingActive;
            pendingDispatchMethodMissing = previous;
        }
    }

    private RubyValue InvokePublicDefaultMissing(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.IsEmpty)
            throw CreateBinaryMessageError(argumentErrorClass, "no method name given", block);
        if (arguments[0].Reference is not RubySymbol symbol)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"method name must be a Symbol but {arguments[0].GetClass(integerClass).Name} is given", block);
        throw CreateDispatchMethodError(receiver, SymbolNameString(symbol), deniedVisibility: publicMissingVisibility);
    }

    private RubyString ReflectiveNameString(RubyValue value, RubyBlock? callerBlock)
    {
        var text = CoerceReflectiveNameString(value, callerBlock);
        if (!text.ValidEncoding)
            throw CreateBinaryMessageError(encodingErrorClass,
                $"invalid symbol in encoding {text.Encoding.Name} :{RubyStringFormatter.Quote(text)}", callerBlock);
        return text;
    }

    private RubyString CoerceReflectiveNameString(RubyValue value, RubyBlock? callerBlock)
    {
        var converted = value.Reference is RubyString
            ? value
            : CheckNativeProtocol(value, "to_str", [], refreshDirectLookup: true, initializeArityError: true);
        if (converted.IsUnset || converted.HasSameIdentity(nil))
        {
            var message = InspectDiagnostic("", InspectValue(value), " is not a symbol nor a string");
            throw new RubyRaisedException(CreateException(typeErrorClass, [message], callerBlock), -1);
        }
        if (converted.Reference is not RubyString text)
            throw ConversionMismatch(value, "String", "to_str", converted, callerBlock);
        return text;
    }

    private RubyRaisedException CreateDispatchMethodError(RubyValue receiver, RubyString name, int offset = -1,
        RubyMethodVisibility? deniedVisibility = null, RubyValue originalName = default)
    {
        RubyString target = receiver.Reference switch
        {
            var value when value == nil => new RubyString(stringClass, usAsciiEncoding, "nil"),
            var value when value == rubyFalse => new RubyString(stringClass, usAsciiEncoding, "false"),
            var value when value == rubyTrue => new RubyString(stringClass, usAsciiEncoding, "true"),
            RubyClass type => new RubyString(stringClass, utf8Encoding, $"class {type.Name}"),
            RubyModule module => new RubyString(stringClass, utf8Encoding, $"module {module.Name}"),
            var value when value == main => new RubyString(stringClass, usAsciiEncoding, "main"),
            { SingletonClass: not null } => AnyObjectString(receiver),
            _ => new RubyString(stringClass, utf8Encoding, $"an instance of {receiver.GetClass(integerClass).Name}")
        };
        var prefix = deniedVisibility switch
        {
            RubyMethodVisibility.Private => "private method `",
            RubyMethodVisibility.Protected => "protected method `",
            _ => "undefined method `"
        };
        var methodName = name.Encoding.TryGetText(name.Bytes, out var spelling)
            ? spelling : RubyStringFormatter.Quote(name)[1..^1];
        var error = new RubyNameError(noMethodErrorClass, "", methodName, receiver.ToObject(integerClass))
            { RetainedMessage = FormatMessage(name) };
        if (deniedVisibility is RubyMethodVisibility.Private or RubyMethodVisibility.Protected)
        {
            error.RubyName = InternDynamicSymbol(name);
            error.RubyReceiver = receiver;
        }
        if (!originalName.IsUnset)
            error.DeferredMessage = () => FormatMessage(ObjectAsString(originalName, initializeArityError: true));
        return new RubyRaisedException(error, offset);

        RubyString FormatMessage(RubyString formattedName)
        {
            var message = new RubyString(stringClass, usAsciiEncoding, prefix);
            AppendBufferString(message, formattedName);
            AppendBytes(message, deniedVisibility is null ? "' for "u8 : "' called for "u8, message.Encoding);
            AppendBufferString(message, target);
            return message;
        }
    }
}
