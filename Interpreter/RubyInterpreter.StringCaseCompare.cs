namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringCaseCompare(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var right = OptionalCaseComparisonString(arguments[0]);
        if (right is null)
            return nil;
        var left = (RubyString)receiver.Reference!;
        if (!TryCaseComparisonEncoding(left, right, out var encoding))
            return nil;

        var a = left.Bytes;
        var b = right.Bytes;
        var singleByte = left.SingleByteOptimizable && right.SingleByteOptimizable;
        var i = 0;
        var j = 0;
        while (i < a.Length && j < b.Length)
        {
            int result, aw = 1, bw = 1;
            if (singleByte || (a[i] < 128 && b[j] < 128))
                result = FoldAscii(a[i]).CompareTo(FoldAscii(b[j]));
            else
            {
                // Native mbclen returns one for a malformed/truncated UTF-8
                // sequence. Compare a character's raw prefix, then its width.
                aw = StringCharacterWidth(a[i..], encoding);
                bw = StringCharacterWidth(b[j..], encoding);
                var width = Math.Min(aw, bw);
                result = a.Slice(i, width).SequenceCompareTo(b.Slice(j, width));
                if (result == 0)
                    result = aw.CompareTo(bw);
            }
            if (result != 0)
                return RubyValue.FromInteger(result < 0 ? -1 : 1, integerClass);
            i += aw;
            j += bw;
        }
        // CRuby uses the original byte lengths after walking either operand.
        return RubyValue.FromInteger(a.Length.CompareTo(b.Length), integerClass);
    }

    private RubyString? OptionalCaseComparisonString(RubyValue value)
    {
        if (value.Reference is not RubyString)
        {
            // rb_check_string_type accepts a missing conversion or a nil result.
            // An existing private conversion is called once; other results fail.
            if (GetLookupClass(value).FindMethod("to_str") is null)
                return null;
            var original = value;
            value = InvokeCoercionMessage(value, "to_str", []);
            if (value.Reference == nil)
                return null;
            if (value.Reference is not RubyString)
            {
                var className = original.GetClass(integerClass).Name;
                throw ClassTypeError(-1,
                    $"can't convert {className} to String ({className}#to_str gives {value.GetClass(integerClass).Name})");
            }
        }

        return (RubyString)value.Reference!;
    }

    private static bool TryCaseComparisonEncoding(RubyString left, RubyString right, out RubyEncoding encoding)
    {
        encoding = left.Encoding;
        if (encoding != right.Encoding && right.ByteSize != 0)
        {
            // Match rb_enc_compatible's empty cases and left-to-right coderange
            // observations. In particular, do not rescan a cached VALID/BROKEN.
            if (left.ByteSize == 0)
                encoding = right.AsciiOnly ? encoding : right.Encoding;
            else
            {
                var leftAscii = left.AsciiOnly;
                var rightAscii = right.AsciiOnly;
                if (!leftAscii && !rightAscii)
                    return false;
                if (leftAscii && !rightAscii)
                    encoding = right.Encoding;
            }
        }

        return true;
    }

    private static int FoldAscii(byte value) => value is >= (byte)'A' and <= (byte)'Z' ? value + 32 : value;
}
