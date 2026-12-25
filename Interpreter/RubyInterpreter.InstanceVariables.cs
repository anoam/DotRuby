namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly HashSet<InstanceVariableKey> binarySymbolIds = [];
    // Frozen inspection is recursive per Ruby operation. A nested call to
    // the other reflective method has its own inspection frame.
    private readonly HashSet<RubyObject> inspectingFrozenIvarSets = new(ReferenceEqualityComparer.Instance);
    private readonly HashSet<RubyObject> inspectingFrozenIvarRemovals = new(ReferenceEqualityComparer.Instance);

    private RubyValue InstanceVariableGet(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var value = QueryInstanceVariable(receiver, arguments, block);
        return value.IsUnset ? nil : value;
    }

    private RubyValue InstanceVariableDefined(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        Boolean(!QueryInstanceVariable(receiver, arguments, block).IsUnset);

    private RubyValue InstanceVariables(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);

        var names = new RubyArray(arrayClass, []);
        if (receiver.Reference is not { } instance)
            return names;

        foreach (var key in instance.SnapshotInstanceVariableNames())
        {
            if (!key.Name.StartsWith('@'))
                continue;

            var symbol = key.IsBinary
                ? InternDynamicSymbol(new RubyString(stringClass, binaryEncoding,
                    System.Text.Encoding.Latin1.GetBytes(key.Name)))
                : InternSymbol(key.Name);
            names.Append(symbol);
        }
        return names;
    }

    private RubyValue QueryInstanceVariable(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);

        var name = CheckInstanceVariableName(receiver, arguments[0], block, out _);
        return ReadInstanceVariableSlot(receiver, name);
    }

    private RubyValue InstanceVariableSet(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 2)
            throw FixedArgumentError(arguments.Length, 2, block);
        var name = CheckInstanceVariableName(receiver, arguments[0], block, out _);
        // rb_ivar_set sees an interned ID even when it rejects a frozen receiver.
        if (name.IsBinary)
            binarySymbolIds.Add(name);
        else
            staticIdentifiers.Add(name.Name);
        MutableInstanceVariableReceiver(receiver, block, offset: -1, inspectingFrozenIvarSets)
            .WriteInstanceVariableSlot(name, arguments[1]);
        return arguments[1];
    }

    private RubyValue RemoveInstanceVariable(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);
        var name = CheckInstanceVariableName(receiver, arguments[0], block, out var diagnosticName);
        var value = MutableInstanceVariableReceiver(receiver, block, offset: -1, inspectingFrozenIvarRemovals)
            .RemoveInstanceVariableSlot(name);
        return value.IsUnset ? throw InstanceVariableNameError(receiver, diagnosticName, missing: true) : value;
    }

    private RubyObject MutableInstanceVariableReceiver(RubyValue receiver, RubyBlock? block, int offset,
        HashSet<RubyObject>? reflectiveInspection = null)
    {
        var instance = receiver.Reference;
        // The native guard checks the internal state, including heap numeric
        // values, independently of any Ruby override of frozen?.
        var scalar = instance is null or RubyInteger or RubySymbol ||
            instance == nil || instance == rubyTrue || instance == rubyFalse;
        if (reflectiveInspection is null && scalar)
        {
            var type = receiver.GetClass(integerClass).Name;
            var text = receiver.IsInteger ? receiver.Integer.ToString(System.Globalization.CultureInfo.InvariantCulture)
                : Describe(receiver);
            var error = new RubyException(frozenErrorClass, $"can't modify frozen {type}: {text}");
            error.WriteInstanceVariable("receiver", receiver);
            throw new RubyRaisedException(error, offset);
        }
        if (scalar || instance is RubyFloat or RubyRational or
            RubyRange { IsFrozen: true } or RubyString { IsFrozen: true } or RubyArray { IsFrozen: true } or
            RubyHash { IsFrozen: true } or { IsExplicitlyFrozen: true })
            throw FrozenObjectError(receiver, block, offset, reflectiveInspection ?? inspectingFrozenWrites);
        if (instance is RubyClass singleton)
            singleton.CheckSingletonMutable(methodTable: false);
        return instance!;
    }

    private InstanceVariableKey CheckInstanceVariableName(RubyValue receiver, RubyValue argument, RubyBlock? block,
        out RubyValue diagnosticName)
    {
        var symbol = argument.Reference as RubySymbol;
        var text = symbol is null ? CoerceReflectiveNameString(argument, block) : SymbolNameString(symbol);
        if (symbol is null && !text.ValidEncoding)
        {
            var message = InspectDiagnostic($"invalid symbol in encoding {text.Encoding.Name} :", InspectValue(text));
            throw new RubyRaisedException(CreateException(encodingErrorClass, [message], block), -1);
        }

        var key = InstanceVariableKey.FromBytes(text.Bytes, text.Encoding.Kind);
        // rb_check_id replaces an unpinned Symbol with its frozen backing
        // String. NameError retains the converted Ruby value and its identity.
        diagnosticName = text;
        if (symbol is not null)
        {
            var pinned = key.IsBinary ? binarySymbolIds.Contains(key) : staticIdentifiers.Contains(symbol.Name);
            diagnosticName = pinned ? (RubyValue)symbol : SymbolBackingName(symbol, text);
        }
        if (!IsInstanceVariableName(text.Bytes))
            throw InstanceVariableNameError(receiver, diagnosticName, missing: false);
        return key;
    }

    private static RubyString SymbolBackingName(RubySymbol symbol, RubyString text) =>
        symbol.BackingName ??= text.IsFrozen ? text : text.Snapshot(frozen: true, copyBorrowed: true);

    private RubyRaisedException InstanceVariableNameError(RubyValue receiver, RubyValue diagnosticName, bool missing)
    {
        var text = diagnosticName.Reference is RubySymbol symbol ? SymbolNameString(symbol) : (RubyString)diagnosticName.Reference!;
        var spelling = text.Encoding.TryGetText(text.Bytes, out var name)
            ? name : RubyStringFormatter.Quote(text)[1..^1];
        var error = new RubyNameError(nameErrorClass, "", spelling, receiver.ToObject(integerClass))
        {
            RubyName = diagnosticName,
            RubyReceiver = receiver,
            RetainedMessage = FormatInstanceVariableNameError(text, missing),
            DeferredMessage = () => FormatInstanceVariableNameError(
                ObjectAsString(diagnosticName, initializeArityError: true), missing)
        };
        return new RubyRaisedException(error, -1);
    }

    private static bool IsInstanceVariableName(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 2 || bytes[0] != (byte)'@' || !IsInstanceNameLetter(bytes[1]))
            return false;
        foreach (var character in bytes[2..])
            if (!IsInstanceNameLetter(character) && character is not (>= (byte)'0' and <= (byte)'9'))
                return false;
        return true;
    }

    // The coderange check precedes the identifier scan. Every byte of a
    // valid non-ASCII character passes MRI's is_identchar predicate.
    private static bool IsInstanceNameLetter(byte character) =>
        character is (>= (byte)'a' and <= (byte)'z') or (>= (byte)'A' and <= (byte)'Z') or (byte)'_' or >= 128;

    private RubyString FormatInstanceVariableNameError(RubyString name, bool missing)
    {
        var message = new RubyString(stringClass, usAsciiEncoding, missing ? "instance variable " : "`");
        AppendBufferString(message, name);
        AppendBytes(message, missing ? " not defined"u8 : "' is not allowed as an instance variable name"u8,
            message.Encoding);
        return message;
    }

    private static RubyValue ReadInstanceVariableSlot(RubyValue receiver, InstanceVariableKey name) =>
        receiver.Reference?.ReadInstanceVariableSlot(name) ?? default;
}
