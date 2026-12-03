namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringElementWrite(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (2 or 3))
            throw ArgumentError(arguments.Length, "2..3");
        var text = (RubyString)receiver.Reference!;
        long start, length;
        if (arguments.Length == 3)
        {
            // The pinned CRuby binary evaluates these C call arguments right
            // to left. This setter order deliberately differs from slice.
            length = StringByteIndex(arguments[1]);
            start = StringByteIndex(arguments[0]);
        }
        else if (arguments[0].Reference is RubyString needle)
        {
            var encoding = CompatibleStringEncoding(text, needle);
            var position = -1;
            if (needle.ValidEncoding)
            {
                var bytes = text.Bytes;
                var search = needle.Bytes;
                for (var offset = 0; offset <= bytes.Length - search.Length; offset++)
                {
                    var relative = bytes[offset..].IndexOf(search);
                    if (relative < 0) break;
                    offset += relative;
                    if (IsStringBoundary(bytes, offset, encoding)) { position = offset; break; }
                }
            }
            if (position < 0)
                throw new RubyRaisedException(new RubyException(indexErrorClass, "string not matched"), -1);
            start = CountStringCharacters(text.Bytes[..position], text.Encoding);
            needle.ObserveSliceCharacterCount();
            length = CountStringCharacters(needle.Bytes, needle.Encoding);
        }
        else if (arguments[0].Reference is RubyRange range)
        {
            text.ObserveSliceCharacterCount();
            var size = CountStringCharacters(text);
            start = range.Start.Reference == nil ? 0 : StringByteIndex(range.Start);
            var end = range.End.Reference == nil ? -1 : StringByteIndex(range.End);
            if (start < 0) start += size;
            if (start < 0 || start > size)
                throw new RubyRaisedException(new RubyException(rangeErrorClass,
                    $"{StringWriteRangeInspect(range)} out of range"), -1);
            if (end < 0) end += size;
            if ((!range.ExcludesEnd || range.End.Reference == nil) && end < long.MaxValue) end++;
            end = Math.Min(end, size);
            length = end > start ? end - start : 0;
        }
        else
        {
            if (!arguments[0].IsSmallInteger) text.ObserveSliceCharacterCount();
            start = StringByteIndex(arguments[0]);
            length = 1;
        }
        UpdateStringCharacters(text, start, length, arguments[^1]);
        return arguments[^1];
    }

    private string StringWriteRangeInspect(RubyRange range)
    {
        if (range.LookupClass.FindMethod("inspect") is { } inspect)
            return ConvertToString(inspect.Invoke(range, [])).Value;
        string Endpoint(RubyValue value)
        {
            if (value.Reference == nil) return "";
            if (GetLookupClass(value).FindMethod("inspect") is { } method)
                return ConvertToString(method.Invoke(value, [])).Value;
            if (value.IsInteger) return value.Integer.ToString(System.Globalization.CultureInfo.InvariantCulture);
            return ConvertToString(value).Value;
        }
        return Endpoint(range.Start) + (range.ExcludesEnd ? "..." : "..") + Endpoint(range.End);
    }

    private void UpdateStringCharacters(RubyString text, long start, long length, RubyValue value)
    {
        // rb_str_update captures this before StringValue, even when that Ruby
        // callback replaces/retags the receiver with multibyte contents.
        var singleByte = text.SingleByteOptimizable;
        if (length < 0)
            throw new RubyRaisedException(new RubyException(indexErrorClass, $"negative length {length}"), -1);
        var source = CoerceString(value);
        var encoding = CompatibleStringEncoding(text, source);
        text.ObserveSliceCharacterCount();
        var current = text.Bytes;
        var count = CountStringCharacters(text, encoding);
        if (start > count || (start < 0 && start < -count))
            throw new RubyRaisedException(new RubyException(indexErrorClass, $"index {start} out of string"), -1);
        if (start < 0) start += count;
        length = Math.Min(length, count - start);
        var begin = 0;
        if (singleByte) begin = (int)Math.Min(start, current.Length);
        else for (long i = 0; i < start && begin < current.Length; i++)
            begin += StringCharacterWidth(current[begin..], encoding);
        var finish = begin;
        if (singleByte) finish += (int)Math.Min(length, current.Length - begin);
        else for (long i = 0; i < length && finish < current.Length; i++)
            finish += StringCharacterWidth(current[finish..], encoding);
        EnsureStringMutable(text);
        var replacement = source.Bytes;
        var remaining = current.Length - (finish - begin);
        if (replacement.Length > Array.MaxLength - remaining)
            throw ArgumentError("argument too big");
        var bytes = new byte[remaining + replacement.Length];
        current[..begin].CopyTo(bytes);
        replacement.CopyTo(bytes.AsSpan(begin));
        current[finish..].CopyTo(bytes.AsSpan(begin + replacement.Length));
        text.ReplaceElementBytes(bytes, encoding, source, begin == 0 && replacement.IsEmpty);
    }
}
