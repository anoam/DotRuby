using System.Buffers;
using System.Globalization;
using System.Text;

namespace DotRuby.Interpreter;

internal static class RubyStringFormatter
{
    // dump is ASCII-only and differs from inspect for controls and Unicode.
    internal static string Dump(RubyString value)
    {
        var bytes = value.Bytes;
        var result = new StringBuilder("\"");
        for (var i = 0; i < bytes.Length; i++)
        {
            var b = bytes[i];
            var escape = b switch
            {
                (byte)'"' => "\\\"", (byte)'\\' => "\\\\", 7 => "\\a", 8 => "\\b",
                9 => "\\t", 10 => "\\n", 11 => "\\v", 12 => "\\f", 13 => "\\r", 27 => "\\e",
                (byte)'#' when i + 1 < bytes.Length && bytes[i + 1] is (byte)'{' or (byte)'@' or (byte)'$' => "\\#",
                _ => null
            };
            if (escape is not null)
                result.Append(escape);
            else if (b is < 32 or 127)
                result.Append($"\\x{b:X2}");
            else if (b < 128)
                result.Append((char)b);
            else if (value.Encoding.Kind == RubyEncodingKind.Utf8 &&
                     Rune.DecodeFromUtf8(bytes[i..], out var rune, out var consumed) == OperationStatus.Done)
            {
                result.Append(rune.Value <= 0xffff ? $"\\u{rune.Value:X4}" : $"\\u{{{rune.Value:X}}}");
                i += consumed - 1;
            }
            else
                result.Append($"\\x{b:X2}");
        }
        return result.Append('"').ToString();
    }

    internal static bool IsPrintable(RubyString text)
    {
        if (!text.Encoding.TryGetText(text.Bytes, out var value)) return false;
        foreach (var rune in value.EnumerateRunes())
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.LineSeparator
                or UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned)
                return false;
        return true;
    }

    // rb_str_escape has no quotes and preserves printable ASCII, including
    // double quote and backslash. Invalid bytes always use hexadecimal escapes.
    internal static string Escape(RubyString text)
    {
        var bytes = text.Bytes;
        var result = new StringBuilder(bytes.Length);
        for (var i = 0; i < bytes.Length; i++)
        {
            var b = bytes[i];
            switch (b)
            {
                case 0: result.Append("\\0"); break;
                case 7: result.Append("\\a"); break;
                case 8: result.Append("\\b"); break;
                case 9: result.Append("\\t"); break;
                case 10: result.Append("\\n"); break;
                case 11: result.Append("\\v"); break;
                case 12: result.Append("\\f"); break;
                case 13: result.Append("\\r"); break;
                case 27: result.Append("\\e"); break;
                case 127: result.Append("\\c?"); break;
                case >= 32 and <= 126: result.Append((char)b); break;
                default:
                    if (text.Encoding.Kind == RubyEncodingKind.Utf8 &&
                        Rune.DecodeFromUtf8(bytes[i..], out var rune, out var consumed) == OperationStatus.Done)
                    {
                        result.Append(rune.Value <= 0xffff ? $"\\u{rune.Value:X4}" : $"\\u{{{rune.Value:X}}}");
                        i += consumed - 1;
                    }
                    else
                        result.Append($"\\x{b:X2}");
                    break;
            }
        }
        return result.ToString();
    }

    // Read the bytes directly: Value cannot represent invalid UTF-8 or binary
    // strings. This formatter never sends Ruby inspect/to_s messages.
    internal static string Quote(RubyString value)
    {
        var bytes = value.Bytes;
        var result = new StringBuilder("\"");
        for (var i = 0; i < bytes.Length; i++)
        {
            var b = bytes[i];
            var escape = b switch
            {
                (byte)'"' => "\\\"", (byte)'\\' => "\\\\", 7 => "\\a", 8 => "\\b",
                9 => "\\t", 10 => "\\n", 11 => "\\v", 12 => "\\f", 13 => "\\r", 27 => "\\e",
                (byte)'#' when i + 1 < bytes.Length && bytes[i + 1] is (byte)'{' or (byte)'@' or (byte)'$' => "\\#",
                _ => null
            };
            if (escape is not null)
                result.Append(escape);
            else if (b is < 32 or 127)
            {
                if (value.Encoding.Kind == RubyEncodingKind.Utf8)
                    result.Append($"\\u{b:X4}");
                else
                    AppendByte(b);
            }
            else if (b < 128)
                result.Append((char)b);
            else if (value.Encoding.Kind == RubyEncodingKind.Utf8 &&
                     Rune.DecodeFromUtf8(bytes[i..], out var rune, out var consumed) == OperationStatus.Done)
            {
                if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.LineSeparator or
                    UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned)
                    result.Append(rune.Value <= 0xffff ? $"\\u{rune.Value:X4}" : $"\\u{{{rune.Value:X}}}");
                else
                    result.Append(rune.ToString());
                i += consumed - 1;
            }
            else
                AppendByte(b);
        }
        return result.Append('"').ToString();

        void AppendByte(byte b) => result.Append($"\\x{b:X2}");
    }
}
