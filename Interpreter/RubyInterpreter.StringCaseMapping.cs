using System.Buffers;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private enum CaseMappingKind { Lower, Upper, Capitalize, Swap }
    private enum CaseMappingOption { Default, Ascii, Fold, Turkic }

    private CaseMappingOption ParseCaseMappingOptions(ReadOnlySpan<RubyValue> arguments, bool upper)
    {
        if (arguments.IsEmpty)
            return CaseMappingOption.Default;
        if (arguments.Length > 2)
            throw ArgumentError("too many options");
        var first = (arguments[0].Reference as RubySymbol)?.Name;
        if (first is "turkic" or "lithuanian")
        {
            if (arguments.Length == 2 && (arguments[1].Reference as RubySymbol)?.Name !=
                (first == "turkic" ? "lithuanian" : "turkic"))
                throw ArgumentError("invalid second option");
            return first == "turkic" || arguments.Length == 2 ? CaseMappingOption.Turkic : CaseMappingOption.Default;
        }
        if (arguments.Length > 1)
            throw ArgumentError("too many options");
        return first switch
        {
            "ascii" => CaseMappingOption.Ascii,
            "fold" => upper ? throw ArgumentError("option :fold only allowed for downcasing") : CaseMappingOption.Fold,
            _ => throw ArgumentError("invalid option")
        };
    }

    private RubyValue MapCaseString(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool bang, CaseMappingKind kind)
    {
        var option = ParseCaseMappingOptions(arguments, upper: kind != CaseMappingKind.Lower);
        var text = (RubyString)receiver.Reference!;
        if (bang)
        {
            EnsureStringMutable(text);
            // Native str_modify_keep_cr clears BROKEN even before validation fails.
            text.ClearSliceCodeRange();
        }
        // Native capitalize aliases empty receivers and has no seven-bit shortcut.
        if (kind == CaseMappingKind.Capitalize && text.ByteSize == 0)
            return bang ? nil : receiver;
        var single = (kind is CaseMappingKind.Lower or CaseMappingKind.Upper) && (option == CaseMappingOption.Ascii ||
            option != CaseMappingOption.Turkic && text.HasSevenBitCodeRange);
        var asciiValidated = (kind is CaseMappingKind.Capitalize or CaseMappingKind.Swap) && option == CaseMappingOption.Ascii;
        var bytes = asciiValidated ? MapValidatedAsciiBytes(text, bang, kind) : MapCaseBytes(text, option, single, kind);
        if (bang)
        {
            var changed = !text.Bytes.SequenceEqual(bytes);
            // Generic native casemap replaces even unchanged results; ASCII path
            // keeps native coderange. Replacement also preserves borrowed/COW bytes.
            text.ReplaceCaseBytes(bytes, preserveCodeRange: single || asciiValidated || text.ByteSize == 0);
            return changed ? receiver : nil;
        }
        var result = new RubyString(stringClass, text.Encoding, bytes);
        if (!single && text.ByteSize == 0)
            result.CopyCodeRangeFrom(text);
        return result;
    }

    private byte[] MapValidatedAsciiBytes(RubyString text, bool bang, CaseMappingKind kind)
    {
        var result = text.Bytes.ToArray();
        var offset = 0;
        while (offset < result.Length)
        {
            var consumed = 1;
            var valid = text.Encoding.Kind switch
            {
                RubyEncodingKind.Utf8 => Rune.DecodeFromUtf8(result.AsSpan(offset), out _, out consumed) == OperationStatus.Done,
                RubyEncodingKind.UsAscii => result[offset] < 0x80,
                _ => true
            };
            if (!valid)
            {
                // Native :ascii writes in place. Keep the visited prefix even on
                // error; replacement protects borrowed arrays and COW snapshots.
                if (bang && !text.Bytes.SequenceEqual(result))
                    text.ReplaceCaseBytes(result, preserveCodeRange: true);
                throw ArgumentError("input string invalid");
            }
            if (consumed == 1)
                result[offset] = kind == CaseMappingKind.Swap ? SwapAscii(result[offset]) : offset == 0
                    ? result[offset] is >= (byte)'a' and <= (byte)'z' ? (byte)(result[offset] - 32) : result[offset]
                    : (byte)FoldAscii(result[offset]);
            offset += consumed;
        }
        return result;
    }

    private static byte SwapAscii(byte value) => value is >= (byte)'a' and <= (byte)'z'
        ? (byte)(value - 32) : (byte)FoldAscii(value);

    private byte[] MapCaseBytes(RubyString text, CaseMappingOption option, bool single, CaseMappingKind kind)
    {
        var bytes = text.Bytes;
        if (single || text.Encoding.Kind != RubyEncodingKind.Utf8)
        {
            var result = bytes.ToArray();
            for (var i = 0; i < result.Length; i++)
                result[i] = kind == CaseMappingKind.Swap ? SwapAscii(result[i]) :
                    kind == CaseMappingKind.Upper || kind == CaseMappingKind.Capitalize && i == 0
                    ? result[i] is >= (byte)'a' and <= (byte)'z' ? (byte)(result[i] - 32) : result[i]
                    : (byte)FoldAscii(result[i]);
            return result;
        }
        var output = new ArrayBufferWriter<byte>();
        var first = true;
        while (!bytes.IsEmpty)
        {
            if (Rune.DecodeFromUtf8(bytes, out var scalar, out var consumed) != OperationStatus.Done)
                throw ArgumentError("input string invalid");
            var title = kind == CaseMappingKind.Capitalize && first;
            var upper = kind == CaseMappingKind.Upper || title;
            var swap = kind == CaseMappingKind.Swap;
            ReadOnlySpan<byte> mapping = (upper || swap) && option == CaseMappingOption.Turkic && scalar.Value == 0x69 ? [0xC4, 0xB0] :
                (!upper || swap) && option == CaseMappingOption.Turkic && scalar.Value == 0x49 ? [0xC4, 0xB1] :
                (!upper || swap) && option == CaseMappingOption.Turkic && scalar.Value == 0x130 ? [0x69] :
                swap ? UnicodeSwapcase.Mapping(scalar.Value) :
                title ? UnicodeTitlecase.Mapping(scalar.Value) :
                upper ? UnicodeUpcase.Mapping(scalar.Value) :
                option == CaseMappingOption.Fold ? UnicodeCaseFold.Mapping(scalar.Value) : UnicodeDowncase.Mapping(scalar.Value);
            output.Write(mapping.IsEmpty ? bytes[..consumed] : mapping);
            bytes = bytes[consumed..];
            first = false;
        }
        return output.WrittenSpan.ToArray();
    }
}
