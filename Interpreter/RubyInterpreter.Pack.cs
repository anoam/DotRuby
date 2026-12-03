using System.Buffers.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue PackBase64(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var width = ReadBase64Width(arguments[0]);
        var array = (RubyArray)receiver.Reference!;
        if (array.Count == 0)
            throw ArgumentError("too few arguments");

        var input = CoerceString(array[0]).Bytes;
        if (input.IsEmpty)
            return stringClass.CreateBytes([], usAsciiEncoding);

        var lineWidth = width < 3 ? 45 : width - width % 3;
        var chunkSize = (int)Math.Min(width == 0 ? input.Length : lineWidth, input.Length);
        var lineCount = width == 0 ? 0 : (input.Length - 1) / chunkSize + 1;
        var output = new byte[checked(Base64.GetMaxEncodedToUtf8Length(input.Length) + lineCount)];
        var destination = output.AsSpan();

        while (!input.IsEmpty)
        {
            var count = Math.Min(chunkSize, input.Length);
            Base64.EncodeToUtf8(input[..count], destination, out _, out var written);
            if (width != 0)
                destination[written++] = (byte)'\n';
            input = input[count..];
            destination = destination[written..];
        }

        return stringClass.CreateBytes(output, usAsciiEncoding);
    }

    private RubyValue UnpackBase64(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var strict = ReadBase64Width(arguments[0]) == 0;
        var input = ((RubyString)receiver.Reference!).Bytes;
        var output = new byte[input.Length / 4 * 3 + input.Length % 4 * 3 / 4];
        var written = 0;
        var remainingBits = 0;
        var accumulator = 0;
        for (var index = 0; index < input.Length; index++)
        {
            var octet = input[index];
            var digit = Base64Digit(octet);
            if (digit < 0)
            {
                var canPad = remainingBits is 2 or 4;
                if (!strict)
                {
                    if (octet == '=' && canPad)
                        break;
                    continue;
                }

                var padding = remainingBits == 4 ? "=="u8 : "="u8;
                if (!canPad || !input[index..].SequenceEqual(padding) ||
                    (accumulator & ((1 << remainingBits) - 1)) != 0)
                    throw ArgumentError("invalid base64");

                remainingBits = 0;
                break;
            }

            accumulator = (accumulator << 6) | digit;
            remainingBits += 6;
            if (remainingBits >= 8)
            {
                remainingBits -= 8;
                output[written++] = (byte)(accumulator >> remainingBits);
            }
        }

        if (strict && remainingBits != 0)
            throw ArgumentError("invalid base64");

        Array.Resize(ref output, written);
        return stringClass.CreateBytes(output, binaryEncoding);
    }

    private static int Base64Digit(byte value) => value switch
    {
        >= (byte)'A' and <= (byte)'Z' => value - 'A',
        >= (byte)'a' and <= (byte)'z' => value - 'a' + 26,
        >= (byte)'0' and <= (byte)'9' => value - '0' + 52,
        (byte)'+' => 62,
        (byte)'/' => 63,
        _ => -1
    };

    private long ReadBase64Width(RubyValue argument)
    {
        var format = CoerceString(argument).Bytes;
        if (format.SequenceEqual("m"u8) || format.SequenceEqual("m*"u8))
            return 45;

        if (format.Length < 2 || format[0] != 'm' ||
            format[1..].ContainsAnyExceptInRange((byte)'0', (byte)'9'))
            throw ArgumentError("unsupported pack format");

        long width = 0;
        foreach (var octet in format[1..])
        {
            var digit = octet - '0';
            if (width > (long.MaxValue - digit) / 10)
                throw new RubyRaisedException(new RubyException(rangeErrorClass, "pack length too big"), -1);
            width = width * 10 + digit;
        }

        return width;
    }

}
