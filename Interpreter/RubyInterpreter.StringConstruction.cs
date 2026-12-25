namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private const int StringInitializeMinimumCapacity = 63;

    private RubyValue NewString(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (receiver.Reference != stringClass)
            return NewInstance(receiver, arguments, block);

        arguments = ScanStringConstructionArguments(arguments, block, out var encodingOption, out var capacityOption);
        if (encodingOption.IsUnset && capacityOption.IsUnset)
            return NewInstance(receiver, arguments, block);

        var source = arguments.IsEmpty ? null : StrictToString(arguments[0], block);
        var encoding = encodingOption.IsUnset ? source?.Encoding ?? binaryEncoding : StringConstructorEncoding(encodingOption, block);
        var result = new RubyString(stringClass, encoding, string.Empty);
        if (capacityOption.IsUnset)
        {
            if (source is not null)
            {
                result.ReplaceFrom(source);
                result.SetConstructionEncoding(encoding);
            }
        }
        else
        {
            // NUM2LONG may change the source after the destination tag has been selected.
            var capacity = ConvertToNativeLong(capacityOption, block);
            result.InitializeBuffer(null, StringBufferCapacity(capacity, source, block));
            if (source is not null)
                AppendBufferString(result, source);
        }
        return result;
    }

    private RubyValue InitializeString(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        arguments = ScanStringConstructionArguments(arguments, block, out var encodingOption, out var capacityOption);
        var text = (RubyString)receiver.Reference!;
        var encoding = IsStringInitializeOption(encodingOption) ? StringConstructorEncoding(encodingOption, block) : null;
        if (IsStringInitializeOption(capacityOption))
        {
            var capacity = Math.Max(StringInitializeMinimumCapacity, ConvertToNativeLong(capacityOption, block));
            var source = arguments.IsEmpty ? null : StrictToString(arguments[0], block);
            if (text.IsFrozen)
                throw FrozenWriteError(text, block, -1);
            text.InitializeBuffer(source, StringBufferCapacity(capacity, source, block));
        }
        else if (!arguments.IsEmpty)
        {
            if (text.IsFrozen)
                throw FrozenWriteError(text, block, -1);
            var source = StrictToString(arguments[0], block);
            // rb_str_replace checks again when discarding the old storage after to_str.
            if (text.IsFrozen)
                throw FrozenWriteError(text, block, -1);
            text.ReplaceFrom(source);
        }

        if (encoding is not null)
        {
            if (text.IsFrozen)
                throw FrozenWriteError(text, block, -1);
            text.SetConstructionEncoding(encoding);
        }
        return receiver;
    }

    private bool IsStringInitializeOption(RubyValue value) => !value.IsUnset && value.Reference != nil;

    private int StringBufferCapacity(long capacity, RubyString? source, RubyBlock? block)
    {
        capacity = Math.Max(capacity, source?.ByteSize ?? 0);
        if (capacity > Array.MaxLength)
            throw CreateBinaryMessageError(rangeErrorClass, "string capacity exceeds supported limit", block);
        return (int)capacity;
    }

    private RubyEncoding StringConstructorEncoding(RubyValue value, RubyBlock? block)
    {
        if (value.Reference is RubyEncoding encoding)
            return encoding;
        var name = StrictToString(value, block);
        if (name.Bytes.Contains((byte)0))
            throw CreateBinaryMessageError(argumentErrorClass, "invalid encoding name (NUL byte)", block);
        var resolved = FindStringEncoding(name);
        if (resolved is not null)
            return resolved;
        var message = InspectDiagnostic("unknown encoding name - ", ObjectAsString(value, initializeArityError: true));
        throw new RubyRaisedException(CreateException(argumentErrorClass, [message], block), -1);
    }

    private ReadOnlySpan<RubyValue> ScanStringConstructionArguments(ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        out RubyValue encoding, out RubyValue capacity)
    {
        encoding = default;
        capacity = default;
        RubyHash? keywords = null;
        if (!arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } hash)
        {
            keywords = hash;
            arguments = arguments[..^1];
        }
        if (arguments.Length > 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 0..1)", block);
        if (keywords is null)
            return arguments;

        List<RubyValue>? unknown = null;
        foreach (var (key, value) in keywords.Entries)
        {
            switch (key.Reference)
            {
                case RubySymbol { Name: "encoding" }:
                    encoding = value;
                    break;
                case RubySymbol { Name: "capacity" }:
                    capacity = value;
                    break;
                default:
                    (unknown ??= []).Add(key);
                    break;
            }
        }
        if (unknown is not null)
            throw UnknownStringConstructorKeywords(unknown, block);
        return arguments;
    }

    private RubyRaisedException UnknownStringConstructorKeywords(List<RubyValue> keys, RubyBlock? block)
    {
        // rb_keyword_error_new snapshots the keys, then invokes their current inspect methods.
        var prefix = keys.Count == 1 ? "unknown keyword: " : "unknown keywords: ";
        var message = new RubyString(stringClass, binaryEncoding, prefix);
        for (var index = 0; index < keys.Count; index++)
        {
            if (index != 0)
                AppendBytes(message, ", "u8, message.Encoding);
            AppendStringBytes(message, InspectValue(keys[index]));
        }
        return new RubyRaisedException(CreateException(argumentErrorClass, [message], block), -1);
    }
}
