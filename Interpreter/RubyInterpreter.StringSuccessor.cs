using System.Buffers;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private enum SuccessorCharacterType { Other, Letter, Digit }

    private RubyValue StringSuccessor(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var source = (RubyString)receiver.Reference!;
        var encoding = source.Encoding;
        var bytes = source.Bytes.ToArray();
        var copy = stringClass.CreateBytes(bytes, encoding);
        // Native takes the substring coderange before editing the copied bytes.
        // An early return can keep that range (e.g. a known 7bit 0x7f in BINARY).
        copy.CopySubstringCodeRangeFrom(source);
        if (bytes.Length == 0)
            return copy;

        var carry = 1;
        var carryPosition = 0;
        var carryWidth = 0;
        var crossedOther = false;
        for (var p = bytes.Length; p > 0;)
        {
            p = PreviousSuccessorPosition(bytes, p, encoding.Kind);
            if (crossedOther && carryWidth > 0)
            {
                var previous = AsciiSuccessorType(bytes[carryPosition]);
                var beforeGap = AsciiSuccessorType(bytes[p]);
                if (previous != SuccessorCharacterType.Other && beforeGap != SuccessorCharacterType.Other &&
                    previous != beforeGap)
                    break;
            }
            var width = ReadSuccessorCharacter(bytes.AsSpan(p), encoding.Kind, out var scalar);
            if (width == 0)
                continue;

            var type = SuccessorType(scalar, encoding.Kind);
            var candidate = scalar;
            if (type != SuccessorCharacterType.Other)
            {
                // Native allows a single gap, as between Greek capital rho and sigma.
                for (var i = 0; i < 2 && MoveSuccessorCharacter(ref candidate, width, encoding.Kind, 1); i++)
                {
                    if (SuccessorType(candidate, encoding.Kind) == type)
                    {
                        WriteSuccessorCharacter(bytes.AsSpan(p), encoding.Kind, candidate);
                        return copy;
                    }
                }

                candidate = scalar;
                var first = scalar;
                while (MoveSuccessorCharacter(ref candidate, width, encoding.Kind, -1) &&
                    SuccessorType(candidate, encoding.Kind) == type)
                    first = candidate;
                if (first != scalar)
                {
                    WriteSuccessorCharacter(bytes.AsSpan(p), encoding.Kind, first);
                    carryPosition = p;
                    carryWidth = width;
                    carry = type == SuccessorCharacterType.Digit ? first + 1 : first;
                    crossedOther = false;
                    continue;
                }
            }
            crossedOther = true;
        }

        var wrappedAlphanumeric = carryWidth > 0;
        if (!wrappedAlphanumeric)
        {
            for (var p = bytes.Length; p > 0;)
            {
                p = PreviousSuccessorPosition(bytes, p, encoding.Kind);
                var width = ReadSuccessorCharacter(bytes.AsSpan(p), encoding.Kind, out var scalar);
                if (width == 0)
                    continue;
                if (MoveSuccessorCharacter(ref scalar, width, encoding.Kind, 1))
                {
                    WriteSuccessorCharacter(bytes.AsSpan(p), encoding.Kind, scalar);
                    return copy;
                }
                WriteSuccessorCharacter(bytes.AsSpan(p), encoding.Kind, FirstSuccessorScalar(width));
                carryPosition = p;
            }
            carryWidth = 1;
        }

        if (bytes.Length > Array.MaxLength - carryWidth)
            throw ArgumentError("argument too big");
        var result = new byte[bytes.Length + carryWidth];
        bytes.AsSpan(0, carryPosition).CopyTo(result);
        WriteSuccessorCharacter(result.AsSpan(carryPosition), encoding.Kind, carry);
        bytes.AsSpan(carryPosition).CopyTo(result.AsSpan(carryPosition + carryWidth));
        var expanded = stringClass.CreateBytes(result, encoding);
        if (wrappedAlphanumeric)
            expanded.CopyCodeRangeFrom(copy);
        expanded.CacheLiteralCodeRange();
        return expanded;
    }

    private static int PreviousSuccessorPosition(ReadOnlySpan<byte> bytes, int position, RubyEncodingKind encoding)
    {
        position--;
        if (encoding == RubyEncodingKind.Utf8)
            while (position > 0 && (bytes[position] & 0xC0) == 0x80)
                position--;
        return position;
    }

    private static int ReadSuccessorCharacter(ReadOnlySpan<byte> bytes, RubyEncodingKind encoding, out int scalar)
    {
        if (encoding == RubyEncodingKind.Utf8)
        {
            var status = Rune.DecodeFromUtf8(bytes, out var character, out var width);
            scalar = character.Value;
            return status == OperationStatus.Done ? width : 0;
        }
        scalar = bytes[0];
        return encoding == RubyEncodingKind.UsAscii && scalar > 0x7F ? 0 : 1;
    }

    private static void WriteSuccessorCharacter(Span<byte> destination, RubyEncodingKind encoding, int scalar)
    {
        if (encoding == RubyEncodingKind.Utf8)
            new Rune(scalar).EncodeToUtf8(destination);
        else
            destination[0] = (byte)scalar;
    }

    private static SuccessorCharacterType AsciiSuccessorType(int value) => value switch
    {
        >= '0' and <= '9' => SuccessorCharacterType.Digit,
        >= 'a' and <= 'z' or >= 'A' and <= 'Z' => SuccessorCharacterType.Letter,
        _ => SuccessorCharacterType.Other
    };

    private static SuccessorCharacterType SuccessorType(int scalar, RubyEncodingKind encoding)
    {
        if (scalar < 0x80 || encoding != RubyEncodingKind.Utf8)
            return AsciiSuccessorType(scalar);
        if (UnicodeSuccessorClasses.IsDigit(scalar))
            return SuccessorCharacterType.Digit;
        return UnicodeSuccessorClasses.IsAlpha(scalar) ? SuccessorCharacterType.Letter : SuccessorCharacterType.Other;
    }

    // For the three supported encodings, byte-wise increment to the next valid
    // sequence is scalar order within a fixed width, excluding UTF-8 surrogates.
    private static bool MoveSuccessorCharacter(ref int scalar, int width, RubyEncodingKind encoding, int direction)
    {
        var next = scalar + direction;
        if (next is >= 0xD800 and <= 0xDFFF)
            next = direction > 0 ? 0xE000 : 0xD7FF;
        var last = width switch
        {
            1 => encoding == RubyEncodingKind.Ascii8Bit ? 0xFF : 0x7F,
            2 => 0x7FF,
            3 => 0xFFFF,
            _ => 0x10FFFF
        };
        if (next < FirstSuccessorScalar(width) || next > last)
            return false;
        scalar = next;
        return true;
    }

    private static int FirstSuccessorScalar(int width) => width switch
    {
        1 => 0,
        2 => 0x80,
        3 => 0x800,
        _ => 0x10000
    };
}
