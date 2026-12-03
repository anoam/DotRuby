using System.Globalization;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private static string DescribeSymbol(RubySymbol symbol) => symbol.EncodedName is { } encoded
        ? ":" + RubyStringFormatter.Quote(encoded) : DescribeSymbol(symbol.Name);

    // Shared Symbol display for keyword errors, Hash values and pattern errors.
    // Symbol names currently store Unicode text; no Ruby callbacks are invoked.
    private static string DescribeSymbol(string name)
    {
        if (IsBareSymbol(name))
            return $":{name}";

        var result = new StringBuilder(":\"");
        for (var i = 0; i < name.Length; i++)
        {
            var c = name[i];
            var escape = c switch
            {
                '"' => "\\\"", '\\' => "\\\\", '\a' => "\\a", '\b' => "\\b",
                '\t' => "\\t", '\n' => "\\n", '\v' => "\\v", '\f' => "\\f",
                '\r' => "\\r", '\u001b' => "\\e",
                '#' when i + 1 < name.Length && name[i + 1] is '{' or '@' or '$' => "\\#",
                _ => null
            };
            if (escape is not null)
                result.Append(escape);
            else if (c < ' ' || c == '\u007f')
                result.Append($"\\x{(int)c:X2}");
            else if (char.IsControl(c) || char.GetUnicodeCategory(name, i) is
                     UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned)
            {
                var codepoint = char.ConvertToUtf32(name, i);
                result.Append(codepoint <= 0xffff ? $"\\u{codepoint:X4}" : $"\\u{{{codepoint:X}}}");
                if (codepoint > 0xffff)
                    i++;
            }
            else
                result.Append(c);
        }
        return result.Append('"').ToString();
    }

    private static bool IsBareSymbol(string name)
    {
        if (name.Length == 0)
            return false;
        for (var i = 0; i < name.Length; i++)
            if ((char.IsControl(name[i]) && name[i] != '\u0085') || char.GetUnicodeCategory(name, i) is
                UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.OtherNotAssigned)
                return false;
        if (name is "+" or "-" or "*" or "**" or "/" or "%" or "&" or "|" or "^" or "~" or "!" or
            "<" or ">" or "<<" or ">>" or "<=" or ">=" or "<=>" or "==" or "===" or "!=" or
            "=~" or "!~" or "[]" or "[]=" or "+@" or "-@" or "`")
            return true;

        var start = 0;
        var end = name.Length;
        if (name[0] == '$')
        {
            if (end == 2 && "~*$?!@/\\;,.=:<>\"&`'+0".Contains(name[1]))
                return true;
            if (end > 1 && name[1] is >= '1' and <= '9')
                return name.AsSpan(2).IndexOfAnyExceptInRange('0', '9') < 0;
            if (end > 2 && name[1] == '-')
                return Rune.TryGetRuneAt(name, 2, out var option) &&
                    option.Utf16SequenceLength + 2 == end && IsNameCharacter(name[2]);
            start = 1;
        }
        else if (name[0] == '@')
            start = end > 1 && name[1] == '@' ? 2 : 1;
        else if (name[^1] is '!' or '?' or '=')
            end--;

        if (start >= end || !IsNameCharacter(name[start]) || char.IsAsciiDigit(name[start]))
            return false;
        for (var i = start + 1; i < end; i++)
            if (!IsNameCharacter(name[i]))
                return false;
        return true;

        // Ruby permits every non-ASCII UTF-8 character in an identifier,
        // including symbols and characters outside Unicode letter categories.
        static bool IsNameCharacter(char c) => char.IsAsciiLetterOrDigit(c) || c == '_' || c >= 0x80;
    }
}
