namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringDelete(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        // Native duplicates before conversion: callbacks can change the original
        // receiver, but compatibility and scanning belong to this fresh base copy.
        var source = (RubyString)receiver.Reference!;
        var copy = new RubyString(stringClass, source.Encoding, source.Bytes.ToArray());
        copy.CopyCodeRangeFrom(source);
        StringDeleteBang(copy, arguments);
        return copy;
    }

    private RubyValue StringDeleteBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var text = (RubyString)receiver.Reference!;
        // Unlike count, native delete! skips everything for an initially empty
        // receiver, including arity, selector conversion and the frozen check.
        if (text.IsEmpty) return nil;
        if (arguments.IsEmpty) throw ArgumentError(0, "1+");

        var matcher = new CharacterSetMatcher();
        var encoding = text.Encoding;
        for (var i = 0; i < arguments.Length; i++)
        {
            var pattern = CoerceString(arguments[i]);
            encoding = CharacterSetEncoding(text, pattern);
            matcher.Apply(ParseCharacterSet(pattern.Bytes, encoding), first: i == 0);
        }

        EnsureStringMutable(text);
        text.ClearSliceCodeRange();
        var bytes = text.Bytes.ToArray();
        var read = 0;
        var write = 0;
        var changed = false;
        var ascii = true;
        try
        {
            while (read < bytes.Length)
            {
                var character = ReadCharacterSetCodepoint(bytes.AsSpan(read), encoding, out var width);
                if (matcher.Contains(character)) changed = true;
                else
                {
                    // Native compacts in place. A later decode error retains
                    // this prefix and the original logical byte length.
                    bytes.AsSpan(read, width).CopyTo(bytes.AsSpan(write));
                    write += width;
                    if (character >= 128) ascii = false;
                }
                read += width;
            }
        }
        catch (RubyRaisedException)
        {
            text.ReplaceCaseBytes(bytes, preserveCodeRange: true);
            throw;
        }
        text.ReplaceCharacterSetBytes(bytes.AsSpan(0, write).ToArray(), ascii);
        return changed ? receiver : nil;
    }
}
