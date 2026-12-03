using System.Buffers;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringTranslate(RubyString text, ReadOnlySpan<RubyValue> arguments, bool mutate, bool squeeze = false)
    {
        if (arguments.Length != 2) throw ArgumentError(arguments.Length, "2");
        if (!mutate)
        {
            // Native str_duplicate precedes user callbacks and allocates a
            // mutable base String even for empty/frozen/subclass receivers.
            var copy = new RubyString(stringClass, text.Encoding, text.Bytes.ToArray());
            copy.CopyCodeRangeFrom(text);
            StringTranslate(copy, arguments, mutate: true, squeeze: squeeze);
            return copy;
        }

        var singleByte = text.SingleByteOptimizable;
        var from = CoerceString(arguments[0]);
        var to = CoerceString(arguments[1]);
        if (text.IsEmpty) return nil;
        if (to.IsEmpty) return StringDeleteBang(text, [from]);

        var range = text.CachedCodeRange;
        var inputEncoding = CharacterSetEncoding(text, from);
        var replacementEncoding = CharacterSetEncoding(text, to);
        var encoding = inputEncoding == replacementEncoding ? inputEncoding : CharacterSetEncoding(from, to);
        var complement = from.ByteSize > 1 && from.Bytes[0] == '^';
        var source = new TranslationIterator(this, from.Bytes[(complement ? 1 : 0)..], encoding);
        var replacement = new TranslationIterator(this, to.Bytes, encoding);
        var table = new int[256];
        Array.Fill(table, -1);
        Dictionary<int, int>? high = null;
        var last = 0;
        if (complement)
        {
            Array.Fill(table, 1);
            while (source.Next() is var character && character >= 0)
            {
                if (character < 256) table[character] = -1;
                else (high ??= [])[character] = -1;
            }
            while (replacement.Next() >= 0) { }
            last = replacement.Current;
            for (var i = 0; i < table.Length; i++)
                if (table[i] >= 0) table[i] = last;
        }
        else
        {
            // Consume exactly one replacement for each source yield. The
            // unused replacement suffix must never be parsed or validated.
            while (source.Next() is var character && character >= 0)
            {
                var value = replacement.Next();
                if (value < 0) value = replacement.Current;
                if (character < 256)
                {
                    table[character] = value;
                    if (TranslationWidth(value, encoding) != 1) singleByte = false;
                }
                else (high ??= [])[character] = value;
            }
        }

        if (range == RubyString.CodeRange.Valid) range = RubyString.CodeRange.SevenBit;
        EnsureStringMutable(text);
        text.ClearSliceCodeRange();
        var changed = false;
        byte[] result;
        if (!squeeze && (encoding.Kind != RubyEncodingKind.Utf8 || (singleByte && high is null)))
        {
            result = text.Bytes.ToArray();
            for (var i = 0; i < result.Length; i++)
            {
                var character = (int)result[i];
                if (table[character] >= 0)
                {
                    result[i] = (byte)table[character];
                    changed = true;
                    // Native complement byte mode observes the original byte.
                    if (!complement) character = table[character];
                }
                Observe(character);
            }
        }
        else
        {
            var output = new ArrayBufferWriter<byte>(text.ByteSize);
            var bytes = text.Bytes;
            var previous = -1;
            while (!bytes.IsEmpty)
            {
                var character = ReadCharacterSetCodepoint(bytes, inputEncoding, out var width);
                var value = character < 256 ? table[character] :
                    high is not null && high.TryGetValue(character, out var mapped) ? mapped :
                    complement && (!squeeze || high is not null) ? last : -1;
                if (value >= 0)
                {
                    character = value;
                    if (squeeze && previous == value)
                    {
                        Observe(character);
                        bytes = bytes[width..];
                        continue;
                    }
                    previous = value;
                    changed = true;
                }
                else previous = -1;
                var before = output.WrittenCount;
                var outputWidth = TranslationWidth(character, encoding);
                if (outputWidth > Array.MaxLength - before) throw ArgumentError("argument too big");
                if (encoding.Kind == RubyEncodingKind.Utf8)
                {
                    WriteTranslationUtf8(character, output.GetSpan(outputWidth));
                    output.Advance(outputWidth);
                }
                else
                {
                    output.GetSpan(1)[0] = (byte)character;
                    output.Advance(1);
                }
                if (value < 0 && encoding != inputEncoding &&
                    (squeeze
                        // Native sflag advances its input pointer before this
                        // comparison; all supported cross-tag widths are one.
                        ? (bytes.Length > width ? bytes[width] : 0) != output.WrittenSpan[before]
                        : !bytes[..width].SequenceEqual(output.WrittenSpan[before..]))) changed = true;
                Observe(character);
                bytes = bytes[width..];
            }
            result = output.WrittenSpan.ToArray();
        }
        if (changed) text.FinishTranslation(result, encoding, range);
        else text.ReplaceCaseBytes(result, preserveCodeRange: true);
        return changed ? text : nil;

        void Observe(int character)
        {
            if (range == RubyString.CodeRange.SevenBit && character >= 128) range = RubyString.CodeRange.Valid;
        }
    }

    private static int TranslationWidth(int character, RubyEncoding encoding) =>
        encoding.Kind != RubyEncodingKind.Utf8 || character < 0x80 ? 1 : character < 0x800 ? 2 : character < 0x10000 ? 3 : 4;

    private static void WriteTranslationUtf8(int character, Span<byte> output)
    {
        // Onig's native code_to_mbclen/mbcput accepts generated surrogate
        // codepoints, although its input decoder rejects their byte sequences.
        var width = character < 0x80 ? 1 : character < 0x800 ? 2 : character < 0x10000 ? 3 : 4;
        if (width == 1) { output[0] = (byte)character; return; }
        for (var i = width - 1; i > 0; i--) { output[i] = (byte)(0x80 | (character & 0x3F)); character >>= 6; }
        output[0] = (byte)((width == 2 ? 0xC0 : width == 3 ? 0xE0 : 0xF0) | character);
    }

    // A resumable native trnext, deliberately separate from membership ranges:
    // duplicate/order/ordinal information and lazy suffix errors matter here.
    private ref struct TranslationIterator(RubyInterpreter runtime, ReadOnlySpan<byte> bytes, RubyEncoding encoding)
    {
        private ReadOnlySpan<byte> remaining = bytes;
        private bool generating;
        private int maximum;
        internal int Current { get; private set; }

        internal int Next()
        {
            if (generating)
            {
                Current++;
                if (Current >= maximum) generating = false;
                return Current;
            }
            if (remaining.IsEmpty) return -1;
            if (remaining.Length > 1 && remaining[0] == '\\') remaining = remaining[1..];
            Current = runtime.ReadCharacterSetCodepoint(remaining, encoding, out var width);
            remaining = remaining[width..];
            if (remaining.Length > 1 && remaining[0] == '-')
            {
                remaining = remaining[1..];
                maximum = runtime.ReadCharacterSetCodepoint(remaining, encoding, out width);
                remaining = remaining[width..];
                if (Current > maximum)
                    throw runtime.ArgumentError(Current < 128 && maximum < 128
                        ? $"invalid range \"{(char)Current}-{(char)maximum}\" in string transliteration"
                        : "invalid range in string transliteration");
                generating = Current < maximum;
            }
            return Current;
        }
    }
}
