namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringSlice(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        var text = (RubyString)receiver.Reference!;
        long start, length;
        var allowEmpty = arguments.Length == 2;
        if (arguments.Length == 2)
        {
            // Explicit CRuby 3.3.5 order: finish both conversions before bounds.
            start = StringByteIndex(arguments[0]);
            length = StringByteIndex(arguments[1]);
        }
        else if (arguments[0].Reference is RubyString needle)
        {
            // String selectors are actual Strings, not StringValue coercions.
            // On success native aref duplicates the selector, including its tag.
            var encoding = CompatibleStringEncoding(text, needle);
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
                    return stringClass.CreateBytes(search.ToArray(), needle.Encoding);
            }
            return nil;
        }
        else if (arguments[0].Reference is RubyRange range)
        {
            // Range normalization captures length before either endpoint runs.
            var size = CountStringCharacters(text);
            start = range.Start.Reference == nil ? 0 : StringByteIndex(range.Start);
            var end = range.End.Reference == nil ? -1 : StringByteIndex(range.End);
            if (start < 0)
                start += size;
            if (start < 0 || start > size)
                return nil;
            if (end < 0)
                end += size;
            // Current CRuby saturates the inclusive LONG_MAX endpoint, then
            // clamps to captured length before a nonnegative subtraction.
            if ((!range.ExcludesEnd || range.End.Reference == nil) && end < long.MaxValue)
                end++;
            end = Math.Min(end, size);
            length = end > start ? end - start : 0;
            allowEmpty = true;
        }
        else
        {
            start = StringByteIndex(arguments[0]);
            length = 1;
        }

        return SliceStringCharacters(text, start, length, allowEmpty);
    }

    private RubyValue SliceStringCharacters(RubyString text, long start, long length, bool allowEmpty)
    {
        if (length < 0)
            return nil;
        var bytes = text.Bytes;
        var encoding = text.Encoding;
        // Current CRuby 3.3.14/3.4.13 permits its backward shortcut only
        // for valid strings. Forward scanning gives the same valid result and
        // preserves per-byte malformed UTF-8 semantics without touching caches.
        var singleByte = text.SingleByteOptimizable;
        var count = CountStringCharacters(text);
        if (start < 0)
            start += count;
        if (start < 0 || start > count)
            return nil;
        length = Math.Min(length, count - start);
        if (length == 0 && !allowEmpty)
            return nil;
        var begin = StringSubstringOffset(bytes, start, text);
        var end = begin + StringSubstringOffset(bytes[begin..], length, text);
        var result = stringClass.CreateBytes(bytes[begin..end].ToArray(), encoding);
        result.CopySubstringCodeRangeFrom(text);
        return result;
    }
}
