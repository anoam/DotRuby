using System.Buffers;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringCaseEqual(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var right = OptionalCaseComparisonString(arguments[0]);
        if (right is null)
            return nil;
        var left = (RubyString)receiver.Reference!;
        if (!TryCompatibleStringEncoding(left, right, out _))
            return nil;

        // Native downcase(:fold) validates/maps each complete operand in order,
        // even if their first characters already differ. Never call Ruby helpers.
        var a = FoldCaseBytes(left);
        var b = FoldCaseBytes(right);
        return a.AsSpan().SequenceEqual(b) ? rubyTrue : rubyFalse;
    }

    private byte[] FoldCaseBytes(RubyString text)
    {
        var bytes = text.Bytes;
        if (text.Encoding.Kind != RubyEncodingKind.Utf8)
        {
            // Both single-byte encodings use native ASCII-only case mapping;
            // even invalid US-ASCII high bytes pass through unchanged.
            var result = bytes.ToArray();
            for (var i = 0; i < result.Length; i++)
                result[i] = (byte)FoldAscii(result[i]);
            return result;
        }
        var output = new ArrayBufferWriter<byte>();
        while (!bytes.IsEmpty)
        {
            if (Rune.DecodeFromUtf8(bytes, out var scalar, out var consumed) != OperationStatus.Done)
                throw ArgumentError("input string invalid");
            var mapping = UnicodeCaseFold.Mapping(scalar.Value);
            output.Write(mapping.IsEmpty ? bytes[..consumed] : mapping);
            bytes = bytes[consumed..];
        }
        return output.WrittenSpan.ToArray();
    }
}
