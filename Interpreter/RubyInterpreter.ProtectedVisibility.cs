namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ProtectMethods(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.IsEmpty)
        {
            if (definitionPolicy is not null)
            {
                definitionPolicy.Visibility = RubyMethodVisibility.Protected;
                definitionPolicy.ModuleFunction = false;
            }
            return nil;
        }

        var target = (RubyModule)receiver.Reference!;
        target.CheckSingletonMutable(methodTable: false);
        if (arguments.Length == 1 && CheckConversion(arguments[0], arrayClass, "to_ary",
                value => value.Reference is RubyArray, block).Reference is RubyArray names)
        {
            for (var i = 0; i < names.Count; i++)
                Protect(names.Elements[i]);
        }
        else
        {
            foreach (var argument in arguments)
                Protect(argument);
        }

        return arguments.Length == 1 ? arguments[0] :
            new RubyArray(arrayClass, arguments.ToArray()).WithNativeCapacity(arguments.Length);

        void Protect(RubyValue argument)
        {
            var symbol = argument.Reference as RubySymbol;
            var text = symbol is null ? ReflectiveNameString(argument, block) : SymbolNameString(symbol);
            var name = text.Encoding.TryGetText(text.Bytes, out var spelling)
                ? spelling : RubyStringFormatter.Quote(text)[1..^1];
            var method = symbol?.EncodedName is null && (text.Encoding == utf8Encoding || text.AsciiOnly)
                ? target.FindMethodAtOrigin(name) ?? (target is RubyClass ? null : objectClass.FindMethod(name)) : null;
            if (method is not { } found)
            {
                var kind = target is RubyClass ? "class" : "module";
                var message = $"undefined method `{name}' for {kind} `{target.Name}'";
                var error = CreateNameError(-1, nameErrorClass, name, target, message);
                error.Error.RetainedMessage = new RubyString(stringClass,
                    System.Text.Ascii.IsValid(message) ? usAsciiEncoding : utf8Encoding, message);
                throw error;
            }
            if (found.Visibility == RubyMethodVisibility.Protected)
                return;
            if (!target.SetOwnMethodVisibility(name, RubyMethodVisibility.Protected))
                target.SetInheritedMethodVisibility(name, RubyMethodVisibility.Protected);
            MarkIntegerOperatorRedefined(target, name);
        }
    }

    internal bool IsProtectedCaller(RubyValue caller, ResolvedMethod method) =>
        IsAncestor(GetLookupClass(caller), method.VisibilityOwner.Module);

    private bool IsDefinedProtectedCall(RubyValue caller, RubyValue receiver, ResolvedMethod method, DefinedCall call)
    {
        if (call.Receiver is null)
        {
            var hook = GetLookupClass(receiver).FindMethod("respond_to?");
            if (hook is not { } custom || custom.Method.HasSameImplementation(defaultRespondTo))
                return true;
            var arity = custom.Method.Arity;
            if (arity > 2)
                throw ArgumentError($"respond_to? must accept 1 or 2 arguments (requires {arity})");
            var symbol = InternSymbol(call.Name);
            return IsTruthy(InvokeProtocolHook(custom, receiver, arity == 1 ? [symbol] : [symbol, rubyTrue],
                initializeArityError: true));
        }

        // DEFINED_METHOD checks the underlying class for singleton methods.
        // The uncomplemented method entry of an included module has no class.
        var owner = method.VisibilityOwner.Module as RubyClass;
        while (owner is { IsSingletonClass: true })
            owner = owner.Superclass;
        return owner is not null && IsAncestor(GetLookupClass(caller), owner);
    }

    internal RubyValue InvokeDeniedProtected(RubyValue receiver, string name, ReadOnlySpan<RubyValue> arguments,
        in RubyCallContext context, RubyBlock? block)
    {
        if (publicMissingActive)
            publicMissingVisibility = RubyMethodVisibility.Protected;

        if (GetLookupClass(receiver).FindMethod("method_missing") is not { } missing ||
            missing.Method.HasSameImplementation(defaultMethodMissing))
            throw CreateDispatchMethodError(receiver, new RubyString(stringClass, utf8Encoding, name),
                context.Offset, RubyMethodVisibility.Protected);

        var symbol = InternSymbol(name);
        var forwarded = new RubyValue[arguments.Length + 1];
        forwarded[0] = symbol;
        arguments.CopyTo(forwarded.AsSpan(1));
        return InvokeDispatchMethodMissing(receiver, symbol, RubyMethodVisibility.Protected, missing, forwarded,
            in context, block);
    }
}
