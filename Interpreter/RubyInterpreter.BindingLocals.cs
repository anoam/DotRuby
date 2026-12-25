using System.Buffers;
using System.Globalization;
using System.Text;
using static DotRuby.Interpreter.ExecutionPlan;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue BindingLocalVariables(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);

        var result = new RubyArray(arrayClass, []);
        var scope = ((RubyBinding)receiver.Reference!).Environment.Locals;
        if (scope is null)
            return result;

        var seen = new HashSet<InstanceVariableKey>();
        foreach (var (name, encoding) in scope.EnumerateLocalNames())
        {
            var bytes = Encoding.Latin1.GetBytes(name);
            if (!IsBindingLocalName(bytes, encoding))
                continue;
            var key = InstanceVariableKey.FromBytes(bytes, encoding);
            if (seen.Add(key))
                result.Append(PinLocalName(new RubyString(stringClass, EncodingFor(encoding), bytes), key));
        }
        return result;
    }

    private RubyValue BindingLocalVariableDefined(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);

        var binding = (RubyBinding)receiver.Reference!;
        var name = CheckBindingLocalName(binding, arguments[0], block, out _);
        return Boolean(FindBindingLocal(binding.Environment.Locals, name) is not null);
    }

    private RubyValue BindingLocalVariableGet(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);

        var binding = (RubyBinding)receiver.Reference!;
        var name = CheckBindingLocalName(binding, arguments[0], block, out var diagnosticName);
        var environment = binding.Environment;
        var slot = FindBindingLocal(environment.Locals, name);
        return slot is { } local ? ReadLocal(environment.Frame, local)
            : throw BindingLocalNameError(binding, diagnosticName, missing: true);
    }

    private RubyValue BindingLocalVariableSet(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 2)
            throw FixedArgumentError(arguments.Length, 2, block);

        var binding = (RubyBinding)receiver.Reference!;
        var name = CheckBindingLocalName(binding, arguments[0], block, out _);
        var environment = binding.Environment;
        var slot = FindBindingLocal(environment.Locals, name);
        if (slot is { } local)
            return environment.Frame.Set(local, arguments[1]);

        PinLocalName(name, InstanceVariableKey.FromBytes(name.Bytes, name.Encoding.Kind));
        var scope = new LocalScope([Encoding.Latin1.GetString(name.Bytes)], environment.Locals, name.Encoding.Kind);
        var frame = new ExecutionFrame(environment.Frame.Self, 1, environment.Frame)
            { BlockBoundary = binding.CapturedBlock };
        frame.Set(new LocalSlot(0, 0), arguments[1]);
        binding.Environment = new BindingEnvironment(frame, scope);
        return arguments[1];
    }

    private static LocalSlot? FindBindingLocal(LocalScope? scope, RubyString name) =>
        scope?.FindLocal(Encoding.Latin1.GetString(name.Bytes), name.Encoding.Kind);

    private RubyString CheckBindingLocalName(RubyBinding binding, RubyValue argument, RubyBlock? block,
        out RubyValue diagnosticName)
    {
        var symbol = argument.Reference as RubySymbol;
        var text = symbol is null ? CoerceReflectiveNameString(argument, block) : SymbolNameString(symbol);
        if (!text.ValidEncoding)
        {
            var message = InspectDiagnostic($"invalid symbol in encoding {text.Encoding.Name} :", InspectValue(text));
            throw new RubyRaisedException(CreateException(encodingErrorClass, [message], block), -1);
        }

        var key = InstanceVariableKey.FromBytes(text.Bytes, text.Encoding.Kind);
        var known = key.IsBinary ? binarySymbolIds.Contains(key) : staticIdentifiers.Contains(key.Name);
        diagnosticName = known ? (RubyValue)(symbol ?? InternDynamicSymbol(text))
            : symbol is not null ? SymbolBackingName(symbol, text) : text;
        if (!IsBindingLocalName(text.Bytes, text.Encoding.Kind))
            throw BindingLocalNameError(binding, diagnosticName, missing: false);
        return text;
    }

    private RubySymbol PinLocalName(RubyString text, InstanceVariableKey key)
    {
        if (!key.IsBinary)
            return InternSymbol(key.Name);
        binarySymbolIds.Add(key);
        return InternDynamicSymbol(text);
    }

    private static bool IsBindingLocalName(ReadOnlySpan<byte> bytes, RubyEncodingKind encoding)
    {
        if (bytes.IsEmpty || !IsInstanceNameLetter(bytes[0]) || bytes[0] is >= (byte)'A' and <= (byte)'Z')
            return false;
        if (bytes[0] >= 128 && encoding == RubyEncodingKind.Utf8)
        {
            if (Rune.DecodeFromUtf8(bytes, out var first, out _) != OperationStatus.Done)
                return false;
            // MRI also checks titlecase and Unicode's Other_Uppercase property.
            if (Rune.GetUnicodeCategory(first) is UnicodeCategory.UppercaseLetter or UnicodeCategory.TitlecaseLetter ||
                first.Value is >= 0x2160 and <= 0x216F or >= 0x24B6 and <= 0x24CF or
                    >= 0x1F130 and <= 0x1F149 or >= 0x1F150 and <= 0x1F169 or >= 0x1F170 and <= 0x1F189)
                return false;
        }
        foreach (var character in bytes[1..])
            if (!IsInstanceNameLetter(character) && character is not (>= (byte)'0' and <= (byte)'9'))
                return false;
        return true;
    }

    private RubyRaisedException BindingLocalNameError(RubyBinding binding, RubyValue name, bool missing)
    {
        var text = name.Reference is RubySymbol symbol ? SymbolNameString(symbol) : (RubyString)name.Reference!;
        var spelling = text.Encoding.TryGetText(text.Bytes, out var decoded)
            ? decoded : RubyStringFormatter.Quote(text)[1..^1];
        var error = new RubyNameError(nameErrorClass, "", spelling, binding)
        {
            RubyName = name,
            RubyReceiver = binding,
            RetainedMessage = Format(text, AnyObjectString(binding)),
            DeferredMessage = DeferredMessage
        };
        return new RubyRaisedException(error, -1);

        RubyString DeferredMessage()
        {
            RubyString receiver;
            try { receiver = InspectValue(binding); }
            catch (RubyRaisedException) { receiver = AnyObjectString(binding); }
            return Format(ObjectAsString(name, initializeArityError: true), receiver);
        }

        RubyString Format(RubyString formattedName, RubyString receiver)
        {
            var message = new RubyString(stringClass, usAsciiEncoding, missing ? "local variable `" : "wrong local variable name `");
            AppendBufferString(message, formattedName);
            AppendBytes(message, missing ? "' is not defined for "u8 : "' for "u8, message.Encoding);
            AppendBufferString(message, receiver);
            return message;
        }
    }
}
