namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringSqueeze(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        // Native duplicates before selector callbacks and does not dispatch dup
        // or squeeze! on either the receiver or the fresh base String.
        var source = (RubyString)receiver.Reference!;
        var copy = new RubyString(stringClass, source.Encoding, source.Bytes.ToArray());
        copy.CopyCodeRangeFrom(source);
        StringSqueezeBang(copy, arguments);
        return copy;
    }

    private RubyValue StringSqueezeBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var text = (RubyString)receiver.Reference!;
        // Capture before callbacks. Compatibility observes live tags/coderanges,
        // but only selectors can turn this captured byte path off.
        var singleByte = text.SingleByteOptimizable;
        var encoding = text.Encoding;
        var matcher = new CharacterSetMatcher();
        for (var i = 0; i < arguments.Length; i++)
        {
            var pattern = CoerceString(arguments[i]);
            encoding = CharacterSetEncoding(text, pattern);
            if (singleByte && !pattern.SingleByteOptimizable) singleByte = false;
            matcher.Apply(ParseCharacterSet(pattern.Bytes, encoding), first: i == 0);
        }

        // Unlike delete!, empty receivers still convert selectors and check
        // frozen state. keep_cr clears BROKEN without computing a new range.
        EnsureStringMutable(text);
        text.ClearSliceCodeRange();
        if (text.IsEmpty) return nil;
        var bytes = text.Bytes.ToArray();
        var read = 0;
        var write = 0;
        var previous = -1;
        try
        {
            while (read < bytes.Length)
            {
                var width = 1;
                var character = singleByte ? bytes[read] :
                    ReadCharacterSetCodepoint(bytes.AsSpan(read), encoding, out width);
                if (character != previous || (!arguments.IsEmpty && !matcher.Contains(character)))
                {
                    bytes.AsSpan(read, width).CopyTo(bytes.AsSpan(write));
                    previous = character;
                    write += width;
                }
                read += width;
            }
        }
        catch (RubyRaisedException)
        {
            // Native has already written the compacted prefix, but does not
            // commit its shorter length if later character decoding fails.
            text.ReplaceCaseBytes(bytes, preserveCodeRange: true);
            throw;
        }
        var changed = write != bytes.Length;
        text.ReplaceCaseBytes(bytes.AsSpan(0, write).ToArray(), preserveCodeRange: true);
        return changed ? receiver : nil;
    }
}
