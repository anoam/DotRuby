using System.Globalization;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringToFloat(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        var bytes = ((RubyString)receiver.Reference!).Bytes;
        var nul = bytes.IndexOf((byte)0);
        if (nul >= 0) bytes = bytes[..nul];
        while (!bytes.IsEmpty && FloatAsciiSpace(bytes[0])) bytes = bytes[1..];
        if (bytes.Length >= 2 && bytes[0] == '0' && bytes[1] is (byte)'x' or (byte)'X')
            return new RubyFloat(floatClass, 0.0);

        var number = ParseNativeFloatPrefix(bytes, out var end);
        if (end == 0 || end == bytes.Length) return new RubyFloat(floatClass, number);

        // rb_cstr_to_dbl(false), object.c: a tail (including whitespace) retries
        // through DBL_DIG*4 significand bytes and a 70-byte total scratch buffer.
        // This is observable even without underscores; do not parse an unlimited
        // cleaned decimal instead. Neither pass observes encoding/coderange caches.
        Span<byte> scratch = stackalloc byte[70];
        var p = 0;
        var n = 0;
        var limit = 60;
        byte previous = 0;
        var dotSeen = false;
        if (At(bytes, p) is (byte)'+' or (byte)'-') previous = scratch[n++] = bytes[p++];
        if (At(bytes, p) == '0')
        {
            previous = scratch[n++] = (byte)'0';
            while (At(bytes, ++p) == '0') { }
        }
        while (p < end && n < limit) previous = scratch[n++] = bytes[p++];
        while (At(bytes, p) != 0)
        {
            if (bytes[p] == '_')
            {
                if (n == 0 || !FloatAsciiDigit(previous) || !FloatAsciiDigit(At(bytes, ++p))) break;
            }
            previous = bytes[p++];
            if (limit == 60 && previous is (byte)'e' or (byte)'E' or (byte)'p' or (byte)'P')
            {
                limit = 69;
                scratch[n++] = previous;
                if (At(bytes, p) is (byte)'+' or (byte)'-') previous = scratch[n++] = bytes[p++];
                if (At(bytes, p) == '0')
                {
                    previous = scratch[n++] = (byte)'0';
                    while (At(bytes, ++p) == '0') { }
                }
                continue;
            }
            if (FloatAsciiSpace(previous))
            {
                while (FloatAsciiSpace(At(bytes, p))) p++;
                if (At(bytes, p) != 0) break;
            }
            else if (previous == '.')
            {
                if (dotSeen) break;
                dotSeen = true;
            }
            else if (!FloatAsciiDigit(previous)) break;
            if (n < limit) scratch[n++] = previous;
        }
        number = ParseNativeFloatPrefix(scratch[..n], out _);
        return new RubyFloat(floatClass, number);
    }

    private static byte At(ReadOnlySpan<byte> bytes, int index) => index < bytes.Length ? bytes[index] : (byte)0;
    private static bool FloatAsciiDigit(byte value) => value is >= (byte)'0' and <= (byte)'9';
    private static bool FloatAsciiSpace(byte value) => value is (byte)' ' or >= 9 and <= 13;
    private static int FloatHexDigit(byte value) => value is >= (byte)'0' and <= (byte)'9' ? value - '0' :
        value is >= (byte)'a' and <= (byte)'f' ? value - 'a' + 10 :
        value is >= (byte)'A' and <= (byte)'F' ? value - 'A' + 10 : -1;

    private static double ParseNativeFloatPrefix(ReadOnlySpan<byte> bytes, out int end)
    {
        var p = 0;
        while (FloatAsciiSpace(At(bytes, p))) p++;
        var negative = At(bytes, p) == '-';
        if (At(bytes, p) is (byte)'+' or (byte)'-') p++;
        if (At(bytes, p) == '0' && At(bytes, p + 1) is (byte)'x' or (byte)'X')
            return ParseNativeHexFloat(bytes, p + 2, negative, out end);

        var start = p;
        while (At(bytes, p) == '0') p++;
        var significantStart = p;
        while (FloatAsciiDigit(At(bytes, p))) p++;
        var integerEnd = p;
        var digits = p - significantStart;
        var fractionEnd = p;
        if (At(bytes, p) == '.' && FloatAsciiDigit(At(bytes, p + 1)))
        {
            p++;
            var pendingZeros = 0;
            while (FloatAsciiDigit(At(bytes, p)))
            {
                pendingZeros++;
                // ruby_strtod caps fractional significant digits after 60;
                // a run of zeros ending in a nonzero digit can cross that cap.
                if (digits <= 60 && bytes[p] != '0')
                {
                    digits = digits == 0 ? 1 : digits + pendingZeros;
                    pendingZeros = 0;
                    fractionEnd = p + 1;
                }
                p++;
            }
        }
        if (integerEnd == start && p == integerEnd)
        {
            end = 0;
            return 0.0; // Native invalid input discards a leading minus.
        }

        var exponent = 0;
        if (At(bytes, p) is (byte)'e' or (byte)'E')
        {
            var exponentStart = p++;
            var exponentNegative = At(bytes, p) == '-';
            if (At(bytes, p) is (byte)'+' or (byte)'-') p++;
            if (!FloatAsciiDigit(At(bytes, p))) p = exponentStart;
            else
            {
                while (FloatAsciiDigit(At(bytes, p)))
                    exponent = Math.Min(19999, exponent * 10 + bytes[p++] - '0');
                if (exponentNegative) exponent = -exponent;
            }
        }
        end = p;
        if (digits == 0) return negative ? -0.0 : 0.0;

        // The host sees only a native-lexed ASCII decimal, with the native
        // fractional cap and exponent saturation already applied. .NET 9's
        // decimal conversion rounds binary64 to nearest, ties to even.
        var token = new StringBuilder();
        if (negative) token.Append('-');
        if (integerEnd == start) token.Append('0');
        else token.Append(Encoding.ASCII.GetString(bytes[start..integerEnd]));
        if (fractionEnd > integerEnd) token.Append(Encoding.ASCII.GetString(bytes[integerEnd..fractionEnd]));
        token.Append('e').Append(exponent.ToString(CultureInfo.InvariantCulture));
        return double.Parse(token.ToString(), NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint |
            NumberStyles.AllowExponent, CultureInfo.InvariantCulture);
    }

    private static double ParseNativeHexFloat(ReadOnlySpan<byte> bytes, int p, bool negative, out int end)
    {
        // ruby_strtod's hex branch accumulates in double, rather than rounding
        // an arbitrary-precision hexadecimal rational. Preserve its arithmetic.
        end = 0;
        if (FloatHexDigit(At(bytes, p)) < 0) return 0.0;
        var power = -4;
        while (At(bytes, p) == '0') p++;
        var value = 0.0;
        var weight = 1.0;
        while (FloatHexDigit(At(bytes, p)) is var digit && digit >= 0)
        {
            value += weight * digit;
            power += 4;
            weight /= 16;
            p++;
        }
        var fraction = At(bytes, p) == '.';
        if (fraction)
        {
            p++;
            if (FloatHexDigit(At(bytes, p)) < 0) return 0.0;
            if (power < 0)
                while (At(bytes, p) == '0') { p++; power -= 4; }
            while (FloatHexDigit(At(bytes, p)) is var digit && digit >= 0)
            {
                value += weight * digit;
                weight /= 16;
                p++;
                if (weight != 0.0) continue;
                while (FloatHexDigit(At(bytes, p)) >= 0) p++;
                break;
            }
        }
        if (At(bytes, p) is (byte)'p' or (byte)'P')
        {
            p++;
            var sign = At(bytes, p) == '-' ? -1 : 1;
            if (At(bytes, p) is (byte)'+' or (byte)'-') p++;
            if (!FloatAsciiDigit(At(bytes, p))) return 0.0;
            var exponent = 0;
            while (FloatAsciiDigit(At(bytes, p)))
            {
                exponent = exponent * 10 + bytes[p++] - '0';
                if (exponent + sign * power <= 2095) continue;
                while (FloatAsciiDigit(At(bytes, p))) p++;
                break;
            }
            power += exponent * sign;
        }
        else if (fraction) return 0.0;
        end = p;
        value = Math.ScaleB(value, power);
        return negative ? -value : value;
    }
}
