namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringSliceBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");
        var text = (RubyString)receiver.Reference!;
        // Native slice! prepares the receiver before any selector callbacks,
        // including cases that will return nil or an empty String.
        EnsureStringMutable(text);
        text.ClearSliceCodeRange();

        long start, length;
        var allowEmpty = arguments.Length == 2;
        if (arguments.Length == 2)
        {
            start = StringByteIndex(arguments[0]);
            length = StringByteIndex(arguments[1]);
        }
        else if (arguments[0].Reference is RubyString needle)
        {
            var encoding = CompatibleStringEncoding(text, needle);
            if (text.Encoding != needle.Encoding && !text.IsEmpty && !needle.IsEmpty)
                text.ObserveSliceCharacterCount();
            if (!needle.ValidEncoding)
                return nil;
            var bytes = text.Bytes;
            var search = needle.Bytes;
            for (var position = 0; position <= bytes.Length - search.Length; position++)
            {
                var relative = bytes[position..].IndexOf(search);
                if (relative < 0)
                    break;
                position += relative;
                if (IsStringBoundary(bytes, position, encoding))
                {
                    // Duplicate the actual selector before removing bytes; it
                    // can be the receiver and has its own result encoding tag.
                    var result = stringClass.CreateBytes(search.ToArray(), needle.Encoding);
                    RemoveStringSliceBytes(text, position, search.Length);
                    return result;
                }
            }
            return nil;
        }
        else if (arguments[0].Reference is RubyRange range)
        {
            // Capture only the Range normalization size before callbacks.
            // Byte positions and result tag are resolved from the live receiver.
            text.ObserveSliceCharacterCount();
            var size = CountStringCharacters(text);
            start = range.Start.Reference == nil ? 0 : StringByteIndex(range.Start);
            var end = range.End.Reference == nil ? -1 : StringByteIndex(range.End);
            if (start < 0)
                start += size;
            if (start < 0 || start > size)
                return nil;
            if (end < 0)
                end += size;
            if ((!range.ExcludesEnd || range.End.Reference == nil) && end < long.MaxValue)
                end++;
            end = Math.Min(end, size);
            length = end > start ? end - start : 0;
            allowEmpty = true;
        }
        else
        {
            // CRuby evaluates str_strlen while probing Range for non-Fixnum
            // selectors, before invoking their numeric conversion.
            if (!arguments[0].IsSmallInteger)
                text.ObserveSliceCharacterCount();
            start = StringByteIndex(arguments[0]);
            length = 1;
        }

        if (length < 0)
            return nil;
        var current = text.Bytes;
        var tag = text.Encoding;
        if (start != long.MinValue && (start < 0 || (length == 0 && start <= current.Length)))
            text.ObserveSliceCharacterCount();
        var count = CountStringCharacters(text);
        if (start < 0)
            start += count;
        if (start < 0 || start > count)
            return nil;
        length = Math.Min(length, count - start);
        if (length == 0 && !allowEmpty)
            return nil;
        var begin = StringSubstringOffset(current, start, text);
        var finish = begin + StringSubstringOffset(current[begin..], length, text);
        var selected = stringClass.CreateBytes(current[begin..finish].ToArray(), tag);
        selected.CopySubstringCodeRangeFrom(text);
        RemoveStringSliceBytes(text, begin, finish - begin);
        return selected;
    }

    private void RemoveStringSliceBytes(RubyString text, int begin, int length)
    {
        if (length == 0)
            return;
        // CRuby's prefix path calls rb_str_drop_bytes, which rechecks frozen.
        // Its nonprefix memmove does not recheck after to_int froze the receiver.
        if (begin == 0)
            EnsureStringMutable(text);
        var current = text.Bytes;
        var remaining = new byte[current.Length - length];
        current[..begin].CopyTo(remaining);
        current[(begin + length)..].CopyTo(remaining.AsSpan(begin));
        text.ReplaceSliceBytes(remaining, interior: begin != 0);
    }
}
