using System.Buffers;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringCount(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.IsEmpty)
            throw ArgumentError(0, "1+");

        var text = (RubyString)receiver.Reference!;
        var pattern = CoerceString(arguments[0]);
        var encoding = CharacterSetEncoding(text, pattern);

        // rb_str_count checks the receiver's cached coderange only for this
        // one-byte path. Its byte scan can therefore differ from scalar decoding
        // after a callback changes the encoding selected by rb_enc_check.
        if (arguments.Length == 1 && pattern.ByteSize == 1 && text.ValidEncoding)
        {
            var character = ReadCharacterSetCodepoint(pattern.Bytes, encoding, out _);
            var result = 0;
            foreach (var value in text.Bytes)
                if (value == character) result++;
            return RubyValue.FromInteger(result, integerClass);
        }

        var matcher = new CharacterSetMatcher();
        matcher.Apply(ParseCharacterSet(pattern.Bytes, encoding), first: true);
        for (var i = 1; i < arguments.Length; i++)
        {
            pattern = CoerceString(arguments[i]);
            encoding = CharacterSetEncoding(text, pattern);
            matcher.Apply(ParseCharacterSet(pattern.Bytes, encoding), first: false);
        }

        // All callbacks have finished. The last compatibility result, rather
        // than the receiver tag or an earlier snapshot, controls native decoding.
        var bytes = text.Bytes;
        var count = 0;
        while (!bytes.IsEmpty)
        {
            var character = ReadCharacterSetCodepoint(bytes, encoding, out var width);
            if (matcher.Contains(character)) count++;
            bytes = bytes[width..];
        }
        return RubyValue.FromInteger(count, integerClass);
    }

    // All supported encodings are ASCII compatible. Keep native's empty-left
    // exception and coderange observation order, including stale saved states.
    private RubyEncoding CharacterSetEncoding(RubyString text, RubyString pattern)
    {
        if (text.Encoding == pattern.Encoding || pattern.IsEmpty) return text.Encoding;
        if (text.IsEmpty) return pattern.AsciiOnly ? text.Encoding : pattern.Encoding;
        var sourceAscii = text.AsciiOnly;
        var patternAscii = pattern.AsciiOnly;
        if (patternAscii) return text.Encoding;
        if (sourceAscii) return pattern.Encoding;
        throw new RubyRaisedException(new RubyException(encodingCompatibilityErrorClass,
            $"incompatible character encodings: {text.Encoding.Name} and {pattern.Encoding.Name}"), -1);
    }

    private CharacterSet ParseCharacterSet(ReadOnlySpan<byte> bytes, RubyEncoding encoding)
    {
        var complement = bytes.Length > 1 && bytes[0] == (byte)'^';
        if (complement) bytes = bytes[1..];
        var ranges = new List<(int Start, int End)>();
        while (!bytes.IsEmpty)
        {
            // Backslash escapes the next character; the range endpoint is read
            // literally, without applying a second escape (native trnext).
            if (bytes.Length > 1 && bytes[0] == (byte)'\\') bytes = bytes[1..];
            var start = ReadCharacterSetCodepoint(bytes, encoding, out var width);
            bytes = bytes[width..];
            var end = start;
            if (bytes.Length > 1 && bytes[0] == (byte)'-')
            {
                bytes = bytes[1..];
                end = ReadCharacterSetCodepoint(bytes, encoding, out width);
                bytes = bytes[width..];
                if (start > end)
                    throw ArgumentError(start < 128 && end < 128
                        ? $"invalid range \"{(char)start}-{(char)end}\" in string transliteration"
                        : "invalid range in string transliteration");
            }
            ranges.Add((start, end));
        }
        // Ranges need no expansion: unencodable holes cannot match a valid
        // decoded receiver codepoint. No tr replacement ordinals are implied.
        return new CharacterSet(complement, ranges);
    }

    private int ReadCharacterSetCodepoint(ReadOnlySpan<byte> bytes, RubyEncoding encoding, out int width)
    {
        width = 1;
        if (bytes[0] < 128 || encoding.Kind == RubyEncodingKind.Ascii8Bit) return bytes[0];
        if (encoding.Kind == RubyEncodingKind.Utf8 &&
            Rune.DecodeFromUtf8(bytes, out var rune, out width) == OperationStatus.Done) return rune.Value;
        throw ArgumentError($"invalid byte sequence in {encoding.Name}");
    }

    private sealed class CharacterSet(bool complement, List<(int Start, int End)> ranges)
    {
        internal bool Complement => complement;
        internal List<(int Start, int End)> HighRanges =>
            Normalize(ranges.Where(range => range.End >= 256)
                .Select(range => (Math.Max(256, range.Start), range.End)).ToList());

        internal bool Contains(int character)
        {
            foreach (var (start, end) in ranges)
                if (character >= start && character <= end) return !complement;
            return complement;
        }
    }

    // Mirror tr_setup_table/tr_find, including its observable high-codepoint
    // allocation rule. In particular, an ASCII-only complement followed by a
    // positive high set does not create the native positive table.
    private sealed class CharacterSetMatcher
    {
        private readonly bool[] low = Enumerable.Repeat(true, 256).ToArray();
        private bool highDefault;
        private List<(int Start, int End)>? positive, negative;

        internal void Apply(CharacterSet set, bool first)
        {
            if (first) highDefault = set.Complement;
            else if (!set.Complement) highDefault = false;
            for (var i = 0; i < low.Length; i++) low[i] &= set.Contains(i);

            var high = set.HighRanges;
            if (high.Count != 0 && (first || positive is not null || highDefault))
            {
                if (set.Complement)
                    negative = negative is null ? high : Normalize([.. negative, .. high]);
                else
                    positive = positive is null ? high : Intersect(positive, high);
            }
            else if (!set.Complement) positive = null;
        }

        internal bool Contains(int character)
        {
            if (character < 256) return low[character];
            var excluded = InRanges(negative, character);
            if (positive is not null)
            {
                if (InRanges(positive, character) && !excluded) return true;
            }
            else if (excluded) return false;
            return highDefault;
        }
    }

    private static bool InRanges(List<(int Start, int End)>? ranges, int character)
    {
        if (ranges is not null)
            foreach (var (start, end) in ranges)
            {
                if (character < start) break;
                if (character <= end) return true;
            }
        return false;
    }

    private static List<(int Start, int End)> Normalize(List<(int Start, int End)> ranges)
    {
        ranges.Sort((left, right) => left.Start.CompareTo(right.Start));
        var result = new List<(int Start, int End)>();
        foreach (var range in ranges)
        {
            if (result.Count != 0 && range.Start <= result[^1].End + 1)
                result[^1] = (result[^1].Start, Math.Max(result[^1].End, range.End));
            else result.Add(range);
        }
        return result;
    }

    private static List<(int Start, int End)> Intersect(List<(int Start, int End)> left,
        List<(int Start, int End)> right)
    {
        var result = new List<(int Start, int End)>();
        var i = 0;
        var j = 0;
        while (i < left.Count && j < right.Count)
        {
            var start = Math.Max(left[i].Start, right[j].Start);
            var end = Math.Min(left[i].End, right[j].End);
            if (start <= end) result.Add((start, end));
            if (left[i].End < right[j].End) i++;
            else j++;
        }
        return result;
    }
}
