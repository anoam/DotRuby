namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashFetch(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        // Native warning precedes lookup, including hits and key callbacks.
        if (block is not null && arguments.Length == 2 && HasDefinedFetchWarningHook())
        {
            var prefix = sourceContext?.Path is { } path ? path + ": " : "";
            InvokeCoercionMessage(warningModule, "warn", [new RubyString(stringClass, binaryEncoding,
                prefix + "warning: block supersedes default value argument\n")]);
        }

        var key = arguments[0];
        if (((RubyHash)receiver.Reference!).TryGet(key, out var value))
            return value;
        if (block is not null)
            return block([key]);
        if (arguments.Length == 2)
            return arguments[1];

        RubyString description;
        try { description = InspectValue(key); }
        // hash.c protects rb_inspect from every Ruby nonlocal exit.
        catch (Exception exit) when (exit is RubyRaisedException or ThrowExit or ReturnExit or
            BlockBreak or LoopExit or LambdaExit or RetryExit or EnumerableIterationStop)
        {
            description = AnyObjectString(key);
        }
        var error = new RubyException(keyErrorClass, InspectDiagnostic("key not found: ", EllipsizeFetchKey(description)));
        error.WriteInstanceVariable("key", key);
        error.WriteInstanceVariable("receiver", receiver);
        throw new RubyRaisedException(error, -1);
    }

    private RubyString EllipsizeFetchKey(RubyString text)
    {
        const int limit = 65;
        var bytes = text.Bytes;
        if (bytes.Length <= limit)
            return text;
        var offset = 0;
        for (var index = 0; index < limit && offset < bytes.Length; index++)
            offset += StringCharacterWidth(bytes[offset..], text.Encoding);
        if (offset == bytes.Length)
            return text;
        // rb_enc_step_back adjusts to the previous UTF-8 lead byte even for
        // a malformed run of continuations.
        for (var index = 0; index < 3 && offset > 0; index++)
        {
            offset--;
            if (text.Encoding == utf8Encoding)
                while (offset > 0 && (bytes[offset] & 0xC0) == 0x80)
                    offset--;
        }
        var result = stringClass.CreateBytes(bytes[..offset].ToArray(), text.Encoding);
        AppendBytes(result, "..."u8, result.Encoding);
        return result;
    }

    private RubyValue KeyErrorAttribute(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, string name)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var value = receiver.Reference!.ReadInstanceVariable(name);
        return !value.IsUnset ? value : throw ArgumentError($"no {name} is available");
    }

    private RubyValue InitializeKeyError(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        RubyHash? keywords = null;
        if (!arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } hash)
        {
            keywords = hash;
            arguments = arguments[..^1];
        }
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        // rb_call_super follows the live ancestor chain, including overrides on
        // IndexError/Exception and included/prepended methods.
        var initialize = GetLookupClass(receiver).FindMethod("initialize", after: owner)!;
        initialize.Value.Invoke(receiver, arguments, block, sourceContext, definitionPolicy);
        if (keywords is null)
            return receiver;
        var unknown = keywords.Entries.Where(entry => entry.Key.Reference is not RubySymbol symbol ||
            symbol.Name is not ("key" or "receiver")).Select(entry => DescribeMatchValue(entry.Key)).ToList();
        if (unknown.Count != 0)
            throw KeywordError(KeywordList("unknown", unknown));
        foreach (var (key, value) in keywords.Entries)
            receiver.Reference!.WriteInstanceVariable(((RubySymbol)key.Reference!).Name, value);
        return receiver;
    }
}
