using System.Globalization;
using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringToInteger(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "0..1");
        var radix = arguments.IsEmpty ? 10 : NarrowToNativeInt(StringByteIndex(arguments[0]));
        if (radix < 0) throw ArgumentError($"invalid radix {radix}");
        return ParseStringInteger((RubyString)receiver.Reference!, radix);
    }

    // NUM2INT first converts to a signed long, then checks the C int range.
    private int NarrowToNativeInt(long number, RubyBlock? block = null, bool initializeError = false)
    {
        if (number < int.MinValue || number > int.MaxValue)
        {
            var message = $"integer {number.ToString(CultureInfo.InvariantCulture)} too {(number < 0 ? "small" : "big")} to convert to `int'";
            throw initializeError ? CreateBinaryMessageError(rangeErrorClass, message, block)
                : new RubyRaisedException(new RubyException(rangeErrorClass, message), -1);
        }
        return (int)number;
    }

    private RubyValue IntegerToString(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "0..1");
        var radix = arguments.IsEmpty ? 10 : NarrowToNativeInt(ConvertToNativeLong(arguments[0], checkConversionProtocol: true));
        if (radix is < 2 or > 36) throw ArgumentError($"invalid radix {radix}");
        var value = receiver.Integer;
        if (radix == 10)
            return stringClass.CreateAsciiString([], value.ToString(CultureInfo.InvariantCulture));

        const string digits = "0123456789abcdefghijklmnopqrstuvwxyz";
        var magnitude = BigInteger.Abs(value);
        var reversed = new List<char>();
        do
        {
            magnitude = BigInteger.DivRem(magnitude, radix, out var digit);
            reversed.Add(digits[(int)digit]);
        } while (!magnitude.IsZero);
        if (value.Sign < 0)
            reversed.Add('-');
        reversed.Reverse();
        return stringClass.CreateAsciiString([], new string(reversed.ToArray()));
    }

    private RubyValue StringHex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        return ParseStringInteger((RubyString)receiver.Reference!, 16);
    }

    private RubyValue StringOct(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        return ParseStringInteger((RubyString)receiver.Reference!, -8);
    }

    private RubyValue ParseStringInteger(RubyString text, int radix)
    {
        // rb_int_parse_cstr(false): raw logical bytes, no encoding/coderange
        // queries, ASCII spaces/digits, optional sign and matching radix prefix.
        var bytes = text.Bytes;
        var p = 0;
        // Native ADV exits before positive-radix validation when the last
        // logical byte is consumed as whitespace or a sign (empty differs).
        while (FloatAsciiSpace(At(bytes, p)))
            if (++p == bytes.Length) return RubyValue.FromInteger(0, integerClass);
        var negative = At(bytes, p) == '-';
        if (At(bytes, p) is (byte)'+' or (byte)'-')
            if (++p == bytes.Length) return RubyValue.FromInteger(0, integerClass);
        var prefix = At(bytes, p) == '0' ? At(bytes, p + 1) switch
        {
            (byte)'b' or (byte)'B' => 2,
            (byte)'o' or (byte)'O' => 8,
            (byte)'d' or (byte)'D' => 10,
            (byte)'x' or (byte)'X' => 16,
            _ => 0
        } : 0;
        if (radix <= 0)
        {
            if (At(bytes, p) == '0' && p + 1 < bytes.Length)
                radix = prefix != 0 ? prefix : 8;
            else radix = radix < -1 ? -radix : 10;
            if (prefix != 0) p += 2;
        }
        else if (prefix == radix) p += 2;
        if (radix is < 2 or > 36) throw ArgumentError($"invalid radix {radix}");

        var result = BigInteger.Zero;
        var digitSeen = false;
        while (p < bytes.Length)
        {
            var digit = IntegerAsciiDigit(bytes[p]);
            if (digit >= 0 && digit < radix)
            {
                result = result * radix + digit;
                digitSeen = true;
                p++;
            }
            else if (bytes[p] == '_' && digitSeen && IntegerAsciiDigit(At(bytes, p + 1)) is var next && next >= 0 && next < radix)
                p++;
            else break;
        }
        return RubyValue.FromInteger(negative ? -result : result, integerClass);
    }

    private static int IntegerAsciiDigit(byte value) => value is >= (byte)'0' and <= (byte)'9' ? value - '0' :
        value is >= (byte)'a' and <= (byte)'z' ? value - 'a' + 10 :
        value is >= (byte)'A' and <= (byte)'Z' ? value - 'A' + 10 : -1;
}
