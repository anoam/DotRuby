namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringByteSearch(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        bool reverse)
    {
        if (arguments.Length is not (1 or 2))
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1..2)", block);

        var text = (RubyString)receiver.Reference!;
        // Both directions use the byte length after a possibly mutating to_int.
        var offset = arguments.Length == 2 ? ConvertToNativeLong(arguments[1], block) : reverse ? text.ByteSize : 0;
        var length = text.ByteSize;
        if (offset < 0) offset += length;
        if (offset < 0 || (!reverse && offset > length)) return nil;

        var start = (int)Math.Min(offset, length);
        if (!IsStringLeftBoundary(text.Bytes, start, text.Encoding))
            throw CreateBinaryMessageError(indexErrorClass,
                $"offset {start} does not land on character boundary", block);

        // StringValue can replace or retag the receiver. Keep the accepted byte
        // offset, but check compatibility and remaining space on the live strings.
        var needle = StrictToString(arguments[0], block);
        if (!TryCompatibleStringEncoding(text, needle, out var encoding))
            throw CreateBinaryMessageError(encodingCompatibilityErrorClass,
                $"incompatible character encodings: {text.Encoding.Name} and {needle.Encoding.Name}", block);
        if (!needle.ValidEncoding) return nil;

        var position = reverse
            ? FindLastByteSequence(text.Bytes, needle.Bytes, start, encoding)
            : FindByteSequence(text.Bytes, needle.Bytes, start, encoding);
        return position < 0 ? nil : RubyValue.FromInteger(position, integerClass);
    }

    private static int FindByteSequence(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> pattern, int start,
        RubyEncoding encoding)
    {
        // strseq_core adjusts each hit from the current search start. A stored
        // seven-bit coderange can make a continuation byte a valid pattern.
        while (start <= bytes.Length - pattern.Length)
        {
            var remaining = bytes[start..];
            var hit = remaining.IndexOf(pattern);
            if (hit < 0) break;
            var adjusted = AdjustStringRightBoundary(remaining, hit, encoding);
            if (adjusted == hit) return start + hit;
            start += adjusted;
        }
        return -1;
    }

    private static int FindLastByteSequence(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> pattern, int start,
        RubyEncoding encoding)
    {
        var last = Math.Min(start, bytes.Length - pattern.Length);
        if (pattern.IsEmpty) return last;

        // CRuby str_rindex searches for the first byte, then checks the rest.
        // A hit inside a UTF-8 character skips its entire run, including the
        // adjusted head, even for malformed runs beginning at byte zero.
        while (last >= 0)
        {
            var hit = bytes[..(last + 1)].LastIndexOf(pattern[0]);
            if (hit < 0) break;
            var adjusted = AdjustStringLeftBoundary(bytes, hit, encoding);
            if (adjusted == hit && bytes[hit..].StartsWith(pattern)) return hit;
            last = adjusted - 1;
        }
        return -1;
    }
}
