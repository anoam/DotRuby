namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private ulong redefinedIntegerOperators;
    private (RubyMethod Method, int SplatCount)? pendingRestAllocation;
    private readonly record struct MethodInvocation(BytecodeMethod Method, AncestorEntry Owner, RubyBlock? Block, RubyValue[]? AnonymousRest, RubyHash? AnonymousKeywords);

    private RubyValue InvokeSuper(ExecutionFrame frame, ReadOnlySpan<RubyValue> arguments, bool forward, int offset,
        int? nativeSplatCount = null)
    {
        if (frame.Invocation is not { } call)
            throw new RubyRaisedException(new RubyException(noMethodErrorClass,
                new RubyString(stringClass, binaryEncoding, "super called outside of method")), offset);

        var receiver = frame.Self;
        var resolved = GetLookupClass(receiver).FindMethod(call.Method.Name, after: call.Owner)
            ?? throw CreateNameError(offset, noMethodErrorClass, call.Method.Name, receiver.ToObject(integerClass),
                $"super: no superclass method `{call.Method.Name}' for {Describe(receiver)}");
        if (!forward)
            return Invoke(arguments, nativeSplatCount);

        var parameters = call.Method.Parameters;
        var methodFrame = frame.MethodFrame;
        var rest = parameters.Rest is { } slot
            ? SplatValues(ReadLocal(methodFrame, slot))
            : call.AnonymousRest ?? [];
        var forwardedKeywords = ForwardKeywords(parameters, call.AnonymousKeywords, methodFrame, offset);
        var forwardedCount = parameters.Maximum + rest.Length + (forwardedKeywords is null ? 0 : 1);
        if (forwardedCount == 0)
            return Invoke([], parameters.HasRest ? 0 : null);

        var forwarded = new RubyValue[forwardedCount];
        var index = 0;
        foreach (var required in parameters.Required)
            forwarded[index++] = ReadLocal(methodFrame, required);
        foreach (var optional in parameters.Optional)
            forwarded[index++] = ReadLocal(methodFrame, optional.Slot);
        rest.CopyTo(forwarded, index);
        index += rest.Length;
        foreach (var trailing in parameters.Post)
            forwarded[index++] = ReadLocal(methodFrame, trailing);
        if (forwardedKeywords is not null)
            forwarded[index] = forwardedKeywords;
        return Invoke(forwarded, parameters.HasRest ? rest.Length + parameters.Post.Length : null);

        RubyValue Invoke(ReadOnlySpan<RubyValue> values, int? splatCount)
        {
            var previous = pendingRestAllocation;
            var previousMissing = pendingDispatchMethodMissing;
            pendingRestAllocation = splatCount is { } count ? (resolved.Method, count) : null;
            if (previousMissing is { } dispatch && receiver.HasSameIdentity(dispatch.Receiver) &&
                call.Method.Name == "method_missing" && resolved.Method.HasSameImplementation(defaultMethodMissing) &&
                !values.IsEmpty && values[0].Reference is RubySymbol symbol)
                pendingDispatchMethodMissing = dispatch with { Name = symbol };
            try { return resolved.Invoke(receiver, values, call.Block, frame.SourceContext, frame.DefinitionPolicy); }
            finally
            {
                pendingDispatchMethodMissing = previousMissing;
                pendingRestAllocation = previous;
            }
        }
    }

    private RubyArray? CoerceAssignmentArray(RubyValue value, int offset)
    {
        if (value.Reference is RubyArray array)
            return array;

        var conversion = GetLookupClass(value).FindMethod("to_ary");
        if (conversion is null)
            return null;

        var result = conversion.Value.Invoke(value, []);
        if (result.Reference == nil)
            return null;
        return result.Reference as RubyArray ?? throw ClassTypeError(offset, "to_ary must return Array");
    }

    private RubyValue[] SplatValues(RubyValue value) => value.Reference switch
    {
        RubyArray array => array.Elements.ToArray(),
        _ when value.Reference == nil => [],
        _ => [value]
    };

    private RubyValue[] ExpandSplat(RubyValue value, int offset)
    {
        if (value.Reference == nil || value.Reference is RubyArray)
            return SplatValues(value);

        var convert = GetLookupClass(value).FindMethod("to_a");
        if (convert is { } method)
        {
            var converted = method.Invoke(value, []);
            if (converted.Reference is RubyArray array)
                return array.Elements.ToArray();
            if (converted.Reference != nil)
                throw ClassTypeError(offset, "to_a must return Array");
        }

        return [value];
    }

    private RubyValue NewInstance(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var type = (RubyClass)receiver.Reference!;
        if (IsAncestor(type, exceptionClass))
            return CreateException(type, arguments, block);
        if (!type.SupportsOrdinaryAllocation)
            throw new RubyExecutionException($"Allocation for {type.Name} is unsupported.");

        if (IsAncestor(type, stringClass))
        {
            if (type.IsSingletonClass)
                throw CreateBinaryMessageError(typeErrorClass, "can't create instance of singleton class", block);
            var text = new RubyString(type, binaryEncoding, string.Empty);
            InvokeRangeMethod(text, "initialize", arguments, block, null, null, null, initializeArityError: true);
            return text;
        }

        if (IsAncestor(type, rangeClass))
        {
            if (type.IsSingletonClass)
                throw CreateBinaryMessageError(typeErrorClass, "can't create instance of singleton class", block);
            var range = RubyRange.Allocate(type, nil);
            InvokeRangeMethod(range, "initialize", arguments, block, null, null, null);
            return range;
        }

        RubyObject instance = IsAncestor(type, hashClass)
            ? new RubyHash(type, hashKeyMethods)
            : new RubyObject(type);
        type.FindMethod("initialize")!.Value.Invoke(instance, arguments, block);
        return instance;
    }

    private RubyValue DefineBytecodeMethod(BytecodeMethod method, ExecutionFrame frame)
    {
        var scope = frame.ConstantScope;
        var owner = scope?.Namespace ?? objectClass;
        var policy = frame.DefinitionPolicy is { } definition && definition.Owner == owner ? definition : null;
        var visibility = scope is null || method.Name == "initialize" ? RubyMethodVisibility.Private :
            policy?.Visibility ?? RubyMethodVisibility.Public;
        var moduleFunction = policy?.ModuleFunction == true;
        var parameters = method.Parameters;
        var hasOnlyRequiredParameters = parameters.Required.Length == parameters.Maximum && !parameters.HasRest &&
            parameters.Keywords.Length == 0 && !parameters.HasKeywordRest && !parameters.RejectKeywords;

        ExecutionFrame CreateCallFrame(RubyValue receiver, AncestorEntry entry, RubyBlock? block,
            RubyValue[]? anonymousRest = null, RubyHash? anonymousKeywords = null) =>
            new(receiver, method.Body.LocalCount, constantScope: scope,
                invocation: new MethodInvocation(method, entry, block, anonymousRest, anonymousKeywords),
                sourceContext: method.Body.SourceContext);

        RubyMethod? implementation = null;
        implementation = new RubyMethod(visibility, (receiver, arguments, block, entry, _, _) =>
        {
            var binding = pendingProtocolBinding;
            if (binding is { } requested && requested.Method.HasSameImplementation(implementation!))
                pendingProtocolBinding = null;
            else
                binding = null;
            int? nativeSplatCount = null;
            if (pendingRestAllocation is { } pending && pending.Method.HasSameImplementation(implementation!))
            {
                nativeSplatCount = pending.SplatCount;
                pendingRestAllocation = null;
            }
            RubyHash? suppliedKeywords = null;
            if (parameters.Keywords.Length != 0 || parameters.HasKeywordRest || parameters.RejectKeywords)
            {
                if (!arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } hash)
                {
                    suppliedKeywords = hash;
                    // Enumerator's saved keyword protocol is invocation state,
                    // not a permanent property of an aliased positional Hash.
                    if (ReferenceEquals(hash, pendingEnumeratorKeywords))
                    {
                        hash.ClearKeywordFlag();
                        pendingEnumeratorKeywords = null;
                    }
                    arguments = arguments[..^1];
                }
            }
            else
            {
                // vm_args duplicates a non-mutable keyword splat when a Ruby
                // method receives it positionally. The native Enumerable body
                // instead calls each positionally with the original Hash.
                if (!arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } hash &&
                    ReferenceEquals(hash, pendingEnumeratorKeywords))
                {
                    pendingEnumeratorKeywords = null;
                    hash.ClearKeywordFlag();
                    if (hash.Count == 0)
                        arguments = arguments[..^1];
                    else
                    {
                        var positional = arguments.ToArray();
                        positional[^1] = hash.Copy();
                        arguments = positional;
                    }
                }
                arguments = RubyMethod.StripKeywords(arguments);
            }
            if (arguments.Length < parameters.Minimum || (!parameters.HasRest && arguments.Length > parameters.Maximum))
            {
                var expected = parameters.HasRest ? $"{parameters.Minimum}+" :
                    parameters.Minimum == parameters.Maximum ? $"{parameters.Minimum}" :
                    $"{parameters.Minimum}..{parameters.Maximum}";
                var requiredKeywords = parameters.Keywords.Where(keyword => keyword.Default is null)
                    .Select(keyword => keyword.Name).ToArray();
                if (requiredKeywords.Length > 0)
                    expected += $"; required keyword{(requiredKeywords.Length == 1 ? "" : "s")}: {string.Join(", ", requiredKeywords)}";
                throw MethodBindingError($"wrong number of arguments (given {arguments.Length}, expected {expected})", binding);
            }

            if (hasOnlyRequiredParameters)
            {
                var requiredFrame = CreateCallFrame(receiver, entry, block);
                for (var i = 0; i < parameters.Required.Length; i++)
                    requiredFrame.Set(parameters.Required[i], arguments[i]);
                return ExecuteReturnBoundary(method.Body, requiredFrame);
            }

            var remainingKeywords = ValidateKeywords(parameters, suppliedKeywords, binding);
            var middle = arguments[parameters.Required.Length..(arguments.Length - parameters.Post.Length)];
            var optionalCount = Math.Min(parameters.Optional.Length, middle.Length);
            var rest = parameters.HasRest ? middle[optionalCount..].ToArray() : null;
            var callFrame = CreateCallFrame(receiver, entry, block, parameters.Rest is null ? rest : null,
                parameters.KeywordRest is null ? remainingKeywords : null);
            for (var i = 0; i < parameters.Required.Length; i++)
                callFrame.Set(parameters.Required[i], arguments[i]);
            for (var i = 0; i < parameters.Post.Length; i++)
                callFrame.Set(parameters.Post[i], arguments[arguments.Length - parameters.Post.Length + i]);
            if (parameters.Rest is { } restSlot)
                callFrame.Set(restSlot, new RubyArray(arrayClass, rest!).WithNativeCapacity(
                    nativeSplatCount ?? arguments.Length - parameters.Required.Length));

            if (parameters.KeywordRest is { } keywordRest)
                callFrame.Set(keywordRest, remainingKeywords!);
            foreach (var keyword in parameters.Keywords)
            {
                var value = suppliedKeywords?.Get(InternSymbol(keyword.Name)) ?? default;
                if (!value.IsUnset)
                    callFrame.Set(keyword.Slot, value);
            }

            callFrame.ReturnActive = true;
            try
            {
                for (var i = 0; i < parameters.Optional.Length; i++)
                {
                    var optional = parameters.Optional[i];
                    callFrame.Set(optional.Slot, i < optionalCount ? middle[i] : ExecuteBytecode(optional.Value, callFrame));
                }
                foreach (var keyword in parameters.Keywords)
                    if (callFrame.Get(keyword.Slot).IsUnset)
                        callFrame.Set(keyword.Slot, ExecuteBytecode(keyword.Default!, callFrame));

                return ExecuteBytecode(method.Body, callFrame);
            }
            catch (ReturnExit exit) when (exit.Target == callFrame)
            {
                return exit.Value;
            }
            finally
            {
                callFrame.ReturnActive = false;
            }
        }) { Arity = parameters.HasRest || parameters.Optional.Length > 0 ||
                (parameters.Keywords.Length > 0 || parameters.HasKeywordRest) && !parameters.Keywords.Any(k => k.Default is null)
            ? -(parameters.Minimum + (parameters.Keywords.Any(k => k.Default is null) ? 1 : 0)) - 1
            : parameters.Minimum + (parameters.Keywords.Length > 0 ? 1 : 0),
            FixedKeywords = parameters.Keywords.Length > 0 && !parameters.HasKeywordRest &&
                !parameters.RejectKeywords && !parameters.HasRest && parameters.Optional.Length == 0 &&
                parameters.Post.Length == 0
            ? InvokeFixedKeywords : null };
        owner.DefineMethod(method.Name, implementation);

        RubyValue? InvokeFixedKeywords(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
            string[] names, ReadOnlySpan<RubyValue> values, AncestorEntry entry)
        {
            if (arguments.Length != parameters.Required.Length)
                return null;
            foreach (var name in names)
            {
                var known = false;
                foreach (var keyword in parameters.Keywords)
                    if (keyword.Name == name)
                    {
                        known = true;
                        break;
                    }
                if (!known)
                    return null;
            }
            foreach (var keyword in parameters.Keywords)
                if (keyword.Default is null && Array.IndexOf(names, keyword.Name) < 0)
                    return null;

            var callFrame = CreateCallFrame(receiver, entry, null);
            for (var i = 0; i < parameters.Required.Length; i++)
                callFrame.Set(parameters.Required[i], arguments[i]);
            foreach (var keyword in parameters.Keywords)
            {
                var index = Array.LastIndexOf(names, keyword.Name);
                if (index >= 0)
                    callFrame.Set(keyword.Slot, values[index]);
            }
            callFrame.ReturnActive = true;
            try
            {
                foreach (var keyword in parameters.Keywords)
                    if (callFrame.Get(keyword.Slot).IsUnset)
                        callFrame.Set(keyword.Slot, ExecuteBytecode(keyword.Default!, callFrame));
                return ExecuteBytecode(method.Body, callFrame);
            }
            catch (ReturnExit exit) when (exit.Target == callFrame)
            {
                return exit.Value;
            }
            finally
            {
                callFrame.ReturnActive = false;
            }
        }

        if (moduleFunction)
        {
            var defined = owner.FindOwnMethod(method.Name)!;
            GetSingletonClass(owner, offset: -1).DefineMethod(method.Name, defined.WithVisibility(RubyMethodVisibility.Public));
        }

        // Each optimized operator resolves to an own method on Integer at bootstrap.
        MarkIntegerOperatorRedefined(owner, method.Name);

        return InternSymbol(method.Name);
    }

    private RubyValue ModuleFunction(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyMethodDefinitionPolicy? definitionPolicy)
    {
        if (receiver.Reference is RubyClass)
            throw arguments.IsEmpty
                ? CreateUndefinedVariableOrMethodError(receiver, "module_function", -1)
                : CreateUndefinedMethodError(receiver, "module_function", -1);
        if (receiver.Reference is not RubyModule module)
            throw CreateUndefinedVariableOrMethodError(receiver, "module_function", -1);

        if (arguments.IsEmpty)
        {
            if (definitionPolicy?.Owner != module)
                throw CreateUndefinedVariableOrMethodError(receiver, "module_function", -1);
            definitionPolicy.Visibility = RubyMethodVisibility.Private;
            definitionPolicy.ModuleFunction = true;
            return nil;
        }

        var snapshots = new List<(string Name, RubyMethod Method)>();
        foreach (var argument in arguments)
        {
            var name = argument.Reference switch
            {
                RubySymbol symbol => symbol.Name,
                RubyString text => text.Value,
                _ => throw ClassTypeError(-1, "method name must be a Symbol or String")
            };
            var resolved = module.FindMethod(name) ?? objectClass.FindMethod(name) ??
                throw CreateNameError(-1, nameErrorClass, name, receiver.ToObject(integerClass),
                    $"undefined method `{name}' for {Describe(receiver)}");
            if (!module.SetMethodVisibility(name, RubyMethodVisibility.Private))
                module.SetInheritedMethodVisibility(name, RubyMethodVisibility.Private);
            snapshots.Add((name, resolved.Method));
        }

        var singleton = GetSingletonClass(module, offset: -1);
        foreach (var snapshot in snapshots)
            singleton.DefineMethod(snapshot.Name, snapshot.Method.WithVisibility(RubyMethodVisibility.Public));
        return arguments.Length == 1 ? arguments[0] : new RubyArray(arrayClass, arguments.ToArray()).WithNativeCapacity(arguments.Length);
    }

    private void MarkIntegerOperatorRedefined(RubyModule owner, string name)
    {
        if (owner != integerClass)
            return;
        var opcode = GetBinaryOperator(name);
        if (opcode != Opcode.Send)
            redefinedIntegerOperators |= 1UL << (int)opcode;
    }

    internal RubyHash PackFixedKeywords(string[] names, ReadOnlySpan<RubyValue> values)
    {
        var hash = new RubyHash(hashClass, hashKeyMethods, InternSymbol(names[0]), values[0], keywords: true);
        for (var i = 1; i < names.Length; i++)
            hash.Set(InternSymbol(names[i]), values[i]);
        return hash;
    }

    private RubyRaisedException MethodBindingError(string text, (RubyMethod Method, RubyBlock? CallerBlock)? binding)
    {
        if (binding is not { } nativeCall)
            return ArgumentError(text);
        var encoding = System.Text.Ascii.IsValid(text) ? binaryEncoding : utf8Encoding;
        return new RubyRaisedException(CreateException(argumentErrorClass, [new RubyString(stringClass, encoding, text)],
            nativeCall.CallerBlock), -1);
    }

    private RubyHash? ValidateKeywords(MethodParameters parameters, RubyHash? supplied,
        (RubyMethod Method, RubyBlock? CallerBlock)? binding)
    {
        if (parameters.RejectKeywords && supplied is { Count: > 0 })
            throw MethodBindingError("no keywords accepted", binding);

        List<string>? missing = null;
        foreach (var keyword in parameters.Keywords)
            if (keyword.Default is null && (supplied?.Get(InternSymbol(keyword.Name)).IsUnset ?? true))
                (missing ??= []).Add($":{keyword.Name}");
        if (missing is not null)
            throw MethodBindingError(KeywordList("missing", missing), binding);

        if (parameters.HasKeywordRest && supplied is not null && parameters.Keywords.Length == 0)
            return supplied.Copy();
        RubyHash? remaining = parameters.HasKeywordRest ? new RubyHash(hashClass, hashKeyMethods) : null;
        if (supplied is null || supplied.Count == 0)
            return remaining;

        List<string>? unknown = null;
        foreach (var (key, value) in supplied.Entries)
        {
            if (key.Reference is RubySymbol symbol && parameters.Keywords.Any(keyword => keyword.Name == symbol.Name))
                continue;
            if (remaining is null)
                (unknown ??= []).Add(key.Reference is RubySymbol unknownSymbol
                    ? DescribeSymbol(unknownSymbol) : DescribeMatchValue(key));
            else
                remaining.Set(key, value);
        }
        if (unknown is not null)
            throw MethodBindingError(KeywordList("unknown", unknown), binding);
        return remaining;
    }

    private RubyHash? ForwardKeywords(MethodParameters parameters, RubyHash? anonymous, ExecutionFrame frame,
        int offset)
    {
        if (parameters.Keywords.Length == 0 && !parameters.HasKeywordRest)
            return null;

        var forwarded = new RubyHash(hashClass, hashKeyMethods, keywords: true);
        var rest = parameters.KeywordRest is { } slot ? ConvertToHash(ReadLocal(frame, slot), offset) : anonymous;
        if (rest is not null && parameters.Keywords.Length == 0)
            return rest.Copy(keywords: true);
        if (rest is not null)
            foreach (var (key, value) in rest.Entries)
                forwarded.Set(key, value);
        foreach (var keyword in parameters.Keywords)
            forwarded.Set(InternSymbol(keyword.Name), ReadLocal(frame, keyword.Slot));
        return forwarded;
    }

    private RubyRaisedException KeywordError(string message) =>
        new(new RubyException(argumentErrorClass, message), -1);

    private static string KeywordList(string reason, IReadOnlyCollection<string> names) =>
        $"{reason} keyword{(names.Count == 1 ? "" : "s")}: {string.Join(", ", names)}";

    private RubyValue ExecuteReturnBoundary(BytecodeProgram program, ExecutionFrame frame)
    {
        frame.ReturnActive = true;
        try
        {
            return ExecuteBytecode(program, frame);
        }
        catch (ReturnExit exit) when (exit.Target == frame)
        {
            return exit.Value;
        }
        finally
        {
            frame.ReturnActive = false;
        }
    }

    private RubyValue ReadInstanceVariable(RubyValue receiver, string name) =>
        ReadInstanceVariable(receiver, new InstanceVariableKey(name));

    private RubyValue ReadInstanceVariable(RubyValue receiver, InstanceVariableKey name)
    {
        var value = ReadInstanceVariableSlot(receiver, name);
        return value.IsUnset ? nil : value;
    }

    private void WriteInstanceVariable(RubyValue receiver, InstanceVariableKey name, RubyValue value, int offset) =>
        MutableInstanceVariableReceiver(receiver, null, offset).WriteInstanceVariableSlot(name, value);
}
