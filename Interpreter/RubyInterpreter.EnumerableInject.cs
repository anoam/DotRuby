namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod nativeArrayEach;
    private readonly RubyMethod nativeIntegerPlus;
    private readonly Dictionary<string, RubySymbol> injectEncodedSymbols = new(StringComparer.Ordinal);

    private RubyValue EnumerableInject(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 2 || block is null && arguments.IsEmpty)
            throw ArgumentError(arguments.Length, block is null ? "1..2" : "0..2");

        RubyValue memo = arguments.IsEmpty ? default : arguments[0];
        RubyValue op = default;
        var operatorMode = arguments.Length == 2 || block is null;
        if (operatorMode)
        {
            // rb_warning precedes rb_check_id, even for empty enumerables.
            if (arguments.Length == 2 && block is not null &&
                globals.TryGetValue("$VERBOSE", out var verbose) && IsTruthy(verbose) && HasDefinedFetchWarningHook())
                InvokeEnumerableProtocol(warningModule, "warn", [new RubyString(stringClass, binaryEncoding,
                    (sourceContext?.Path is { } path ? path + ": " : "") + "warning: given block not used\n")], null);
            op = CheckInjectOperator(arguments[^1]);
            if (arguments.Length == 1) memo = default;
            if (op.Reference is RubySymbol symbol && receiver.Reference is RubyArray array &&
                GetLookupClass(receiver).FindMethod("each") is { } each && each.Method.HasSameImplementation(nativeArrayEach))
                return ArrayInjectOperator(array, memo, symbol.Name);
        }

        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            if (memo.IsUnset) memo = entry;
            else
            {
                // The assignment must happen after user code returns: a nested
                // or retained callback observes the previous live memo.
                memo = operatorMode ? InvokeInjectOperator(memo, op, entry) : block!([memo, entry]);
            }
            return nil;
        });
        return memo.IsUnset ? nil : memo;
    }

    private RubyValue CheckInjectOperator(RubyValue value)
    {
        // rb_check_id replaces an unpinned Symbol by its String, preserves an
        // unknown String's identity, and pins known names to a static Symbol.
        if (value.Reference is RubySymbol symbol)
        {
            if (symbol.EncodedName is { } encoded) return encoded;
            return staticIdentifiers.Contains(symbol.Name) ? value : new RubyString(stringClass, symbol.Name);
        }
        var original = value;
        if (value.Reference is not RubyString)
        {
            value = CheckNativeProtocol(value, "to_str", []);
            if (value.IsUnset || value.HasSameIdentity(nil))
                throw ClassTypeError(-1, $"{Describe(original)} is not a symbol nor a string");
            if (value.Reference is not RubyString)
                throw ClassTypeError(-1, $"can't convert {original.GetClass(integerClass).Name} to String ({original.GetClass(integerClass).Name}#to_str gives {value.GetClass(integerClass).Name})");
        }
        var text = (RubyString)value.Reference!;
        if (!text.ValidEncoding)
            throw new RubyRaisedException(new RubyException(encodingErrorClass,
                $"invalid symbol in encoding {text.Encoding.Name} :{RubyStringFormatter.Quote(text)}"), -1);
        // Method keys in this runtime are UTF8 source identifiers. A native
        // binary nonASCII name is a distinct symbol even if its bytes encode
        // a UTF8 spelling already present in the method table.
        if (text.Encoding.Kind != RubyEncodingKind.Utf8 && !text.AsciiOnly) return value;
        return staticIdentifiers.Contains(text.Value) ? InternSymbol(text.Value) : value;
    }

    private RubyValue InvokeInjectOperator(RubyValue memo, RubyValue op, RubyValue entry)
    {
        if (op.Reference is RubySymbol symbol) return InvokeInjectMessage(memo, symbol.Name, entry, false);
        // rb_f_send repeats rb_check_id on the saved converted String. A live
        // mutation can turn an unknown name into a private, known method.
        var current = CheckInjectOperator(op);
        if (current.Reference is RubyString text && text.Encoding.Kind != RubyEncodingKind.Utf8 && !text.AsciiOnly)
        {
            var key = "\uD800inject:" + ((int)text.Encoding.Kind) + ":" + Convert.ToHexString(text.Bytes);
            if (!injectEncodedSymbols.TryGetValue(key, out var encoded))
            {
                encoded = new RubySymbol(symbolClass, key)
                { EncodedName = new RubyString(stringClass, text.Encoding, text.Bytes.ToArray()) };
                injectEncodedSymbols.Add(key, encoded);
            }
            var missing = GetLookupClass(memo).FindMethod("method_missing");
            if (missing is { } hook && !hook.Method.HasSameImplementation(defaultMethodMissing))
                return hook.Invoke(memo, [encoded, entry], null);
            throw CreateUndefinedMethodError(memo, key, -1);
        }
        var name = current.Reference is RubySymbol known ? known.Name : ((RubyString)current.Reference!).Value;
        return InvokeInjectMessage(memo, name, entry, true);
    }

    private RubyValue InvokeInjectMessage(RubyValue receiver, string name, RubyValue entry, bool allowsPrivate)
    {
        var lookup = GetLookupClass(receiver);
        var method = lookup.FindMethod(name);
        if (method is { } resolved && (allowsPrivate || resolved.IsPublic))
            return resolved.Invoke(receiver, [entry], null);
        if (method is { Visibility: RubyMethodVisibility.Protected })
            return InvokeDeniedProtected(receiver, name, [entry], new RubyCallContext(receiver, -1), block: null);
        var missing = lookup.FindMethod("method_missing");
        if (missing is { } hook && !hook.Method.HasSameImplementation(defaultMethodMissing))
            return hook.Invoke(receiver, [InternDynamicSymbol(name), entry], null);
        throw method is { IsPrivate: true } ? CreatePrivateMethodError(receiver, name, -1) : CreateUndefinedMethodError(receiver, name, -1);
    }

    private RubyValue ArrayInjectOperator(RubyArray array, RubyValue memo, string name)
    {
        if (array.Count == 0) return memo.IsUnset ? nil : memo;
        var index = 0;
        if (memo.IsUnset)
        {
            memo = array[index++];
            if (array.Count == 1) return memo;
        }
        // Native tests the basic Integer method BEFORE custom respond_to?.
        // Effects in that hook may change the live array or redefine +, but a
        // true answer keeps the selected arithmetic loop for this invocation.
        if (name == "+" && memo.IsInteger && integerClass.FindMethod("+") is { } plus &&
            plus.Method.HasSameImplementation(nativeIntegerPlus) && InjectIntegerResponds(memo))
        {
            long pending = 0;
            for (; index < array.Count; index++)
            {
                var entry = array[index];
                if (entry.IsSmallInteger)
                {
                    // Both operands are Fixable before this addition, so their
                    // signed 63-bit sum fits long. Flush at native FIXABLE's
                    // boundary rather than at CLR long overflow.
                    pending += entry.SmallInteger;
                    if (pending is < -(1L << 62) or > (1L << 62) - 1)
                    {
                        memo = RubyValue.FromInteger(pending + memo.Integer, integerClass);
                        pending = 0;
                    }
                }
                else if (entry.IsInteger)
                {
                    // rb_big_plus(entry, memo) allocates even when memo is 0.
                    memo = RubyValue.FromInteger(entry.Integer + memo.Integer, integerClass);
                }
                else break;
            }
            // Zero pending skips arithmetic entirely, preserving a captured
            // Bignum's identity. This is observable after cancellation too.
            if (pending != 0)
                memo = RubyValue.FromInteger(pending + memo.Integer, integerClass);
        }
        // RARRAY_LEN and each slot are read afresh, including callback changes.
        for (; index < array.Count; index++)
            memo = InvokeInjectMessage(memo, name, array[index], false);
        return memo;
    }

    private bool InjectIntegerResponds(RubyValue memo)
    {
        if (GetLookupClass(memo).FindMethod("respond_to?") is { } hook &&
            !hook.Method.HasSameImplementation(defaultRespondTo))
            return IsTruthy(hook.Invoke(memo, [InternSymbol("+")], null));
        // The default native response also observes respond_to_missing? when
        // a private + is hidden; a truthy hook can select arithmetic anyway.
        return IsTruthy(ObjectRespondTo(memo, [InternSymbol("+")]));
    }
}
