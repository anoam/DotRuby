using System.Buffers;
using System.Numerics;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private void InitializeStringOperations()
    {
        nativeStringComparison = new RubyMethod(false, StringCompare);
        stringClass.DefineMethod("<=>", nativeStringComparison);
        stringClass.DefineMethod("to_s", new RubyMethod(false, StringToString));
        stringClass.DefineMethod("to_str", new RubyMethod(false, StringToString));
        stringClass.DefineMethod("succ", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? StringSuccessor((RubyString)receiver.Reference!) : throw ArgumentError(arguments.Length, "0")));
        stringClass.DefineMethod("next", new RubyMethod(false, (receiver, arguments, block) =>
            arguments.IsEmpty ? StringSuccessor((RubyString)receiver.Reference!)
                : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        DefineStringSuccessorBang("succ!");
        DefineStringSuccessorBang("next!");
        stringClass.DefineMethod("to_f", new RubyMethod(false, StringToFloat));
        stringClass.DefineMethod("to_i", new RubyMethod(false, StringToInteger));
        stringClass.DefineMethod("to_r", new RubyMethod(false, StringToRational) { Arity = 0 });
        stringClass.DefineMethod("hex", new RubyMethod(false, StringHex));
        stringClass.DefineMethod("oct", new RubyMethod(false, StringOct));
        stringClass.DefineMethod("force_encoding", new RubyMethod(false, StringForceEncoding));
        stringClass.DefineMethod("getbyte", new RubyMethod(false, StringGetByte));
        stringClass.DefineMethod("ord", new RubyMethod(false, StringOrd));
        stringClass.DefineMethod("chr", new RubyMethod(false, StringChr));
        stringClass.DefineMethod("setbyte", new RubyMethod(false, StringSetByte));
        stringClass.DefineMethod("replace", new RubyMethod(false, StringReplace));
        stringClass.DefineMethod("clear", new RubyMethod(false, StringClear));
        stringClass.DefineMethod("concat", new RubyMethod(false, StringConcat));
        stringClass.DefineMethod("prepend", new RubyMethod(false, StringPrepend));
        stringClass.DefineMethod("insert", new RubyMethod(false, StringInsert));
        stringClass.DefineMethod("<<", new RubyMethod(false, StringAppend));
        stringClass.DefineMethod("+", new RubyMethod(false, StringPlus));
        stringClass.DefineMethod("*", new RubyMethod(false, StringRepeat));
        stringClass.DefineMethod("byteslice", new RubyMethod(false, StringByteSlice));
        stringClass.DefineMethod("slice", new RubyMethod(false, StringSlice));
        stringClass.DefineMethod("slice!", new RubyMethod(false, StringSliceBang));
        stringClass.DefineMethod("[]", new RubyMethod(false, StringSlice));
        stringClass.DefineMethod("[]=", new RubyMethod(false, StringElementWrite));
        stringClass.DefineMethod("dump", new RubyMethod(false, (receiver, arguments) =>
        {
            if (!arguments.IsEmpty)
                throw ArgumentError(arguments.Length, "0");
            var text = (RubyString)receiver.Reference!;
            return stringClass.CreateBytes(Encoding.ASCII.GetBytes(RubyStringFormatter.Dump(text)), text.Encoding);
        }));
        stringClass.DefineMethod("inspect", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty
                ? stringClass.CreateString([], RubyStringFormatter.Quote((RubyString)receiver.Reference!))
                : throw ArgumentError(arguments.Length, "0")));
        stringClass.DefineMethod("chomp", new RubyMethod(false, StringChomp));
        stringClass.DefineMethod("chomp!", new RubyMethod(false, StringChompBang));
        stringClass.DefineMethod("chop", new RubyMethod(false, StringChop));
        stringClass.DefineMethod("chop!", new RubyMethod(false, StringChopBang));
        stringClass.DefineMethod("lstrip", new RubyMethod(false, StringLeftStrip));
        stringClass.DefineMethod("lstrip!", new RubyMethod(false, StringLeftStripBang));
        stringClass.DefineMethod("rstrip", new RubyMethod(false, StringRightStrip));
        stringClass.DefineMethod("rstrip!", new RubyMethod(false, StringRightStripBang));
        stringClass.DefineMethod("strip", new RubyMethod(false, StringStrip));
        stringClass.DefineMethod("strip!", new RubyMethod(false, StringStripBang));
        stringClass.DefineMethod("delete_prefix", new RubyMethod(false, StringDeletePrefix));
        stringClass.DefineMethod("delete_prefix!", new RubyMethod(false, StringDeletePrefixBang));
        stringClass.DefineMethod("delete_suffix", new RubyMethod(false, StringDeleteSuffix));
        stringClass.DefineMethod("delete_suffix!", new RubyMethod(false, StringDeleteSuffixBang));
        stringClass.DefineMethod("reverse", new RubyMethod(false, StringReverse));
        stringClass.DefineMethod("reverse!", new RubyMethod(false, StringReverseBang));
        stringClass.DefineMethod("end_with?", new RubyMethod(false, StringEndsWith));
        stringClass.DefineMethod("start_with?", new RubyMethod(false, StringStartsWith));
        stringClass.DefineMethod("ljust", new RubyMethod(false, StringLeftJustify));
        stringClass.DefineMethod("rjust", new RubyMethod(false, StringRightJustify));
        stringClass.DefineMethod("center", new RubyMethod(false, StringCenter));
        stringClass.DefineMethod("include?", new RubyMethod(false, StringIncludes));
        stringClass.DefineMethod("count", new RubyMethod(false, StringCount));
        stringClass.DefineMethod("delete", new RubyMethod(false, StringDelete));
        stringClass.DefineMethod("delete!", new RubyMethod(false, StringDeleteBang));
        stringClass.DefineMethod("squeeze", new RubyMethod(false, StringSqueeze));
        stringClass.DefineMethod("squeeze!", new RubyMethod(false, StringSqueezeBang));
        stringClass.DefineMethod("casecmp", new RubyMethod(false, StringCaseCompare));
        stringClass.DefineMethod("casecmp?", new RubyMethod(false, StringCaseEqual));
        stringClass.DefineMethod("capitalize", new RubyMethod(false, StringCapitalize));
        stringClass.DefineMethod("capitalize!", new RubyMethod(false, StringCapitalizeBang));
        stringClass.DefineMethod("swapcase", new RubyMethod(false, StringSwapcase));
        stringClass.DefineMethod("swapcase!", new RubyMethod(false, StringSwapcaseBang));
        stringClass.DefineMethod("upcase", new RubyMethod(false, StringUpcase));
        stringClass.DefineMethod("upcase!", new RubyMethod(false, StringUpcaseBang));
        stringClass.DefineMethod("downcase", new RubyMethod(false, StringDowncase));
        stringClass.DefineMethod("downcase!", new RubyMethod(false, StringDowncaseBang));
        stringClass.DefineMethod("index", new RubyMethod(false, StringIndex));
        stringClass.DefineMethod("rindex", new RubyMethod(false, StringReverseIndex));
        stringClass.DefineMethod("byteindex", new RubyMethod(false, (receiver, arguments, block) =>
            StringByteSearch(receiver, arguments, block, reverse: false)) { Arity = -1 });
        stringClass.DefineMethod("byterindex", new RubyMethod(false, (receiver, arguments, block) =>
            StringByteSearch(receiver, arguments, block, reverse: true)) { Arity = -1 });
        stringClass.DefineMethod("partition", new RubyMethod(false, StringPartition));
        stringClass.DefineMethod("rpartition", new RubyMethod(false, StringReversePartition));
        stringClass.DefineMethod("tr", new RubyMethod(false, (receiver, arguments) =>
            StringTranslate((RubyString)receiver.Reference!, arguments, mutate: false)));
        stringClass.DefineMethod("tr!", new RubyMethod(false, (receiver, arguments) =>
            StringTranslate((RubyString)receiver.Reference!, arguments, mutate: true)));
        stringClass.DefineMethod("tr_s", new RubyMethod(false, (receiver, arguments) =>
            StringTranslate((RubyString)receiver.Reference!, arguments, mutate: false, squeeze: true)));
        stringClass.DefineMethod("tr_s!", new RubyMethod(false, (receiver, arguments) =>
            StringTranslate((RubyString)receiver.Reference!, arguments, mutate: true, squeeze: true)));
        stringClass.DefineMethod("split", new RubyMethod(false, StringSplit));
    }

    private RubyValue StringToString(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        // Singleton methods do not change the nominal String class. True
        // subclasses yield a mutable base String with a COW byte snapshot.
        return text.Class == stringClass ? receiver : text.Retag(stringClass, text.Encoding);
    }

    private RubyValue StringChr(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        return SliceStringCharacters(text, 0, 1, allowEmpty: true);
    }

    private RubyValue StringOrd(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        var bytes = text.Bytes;
        if (bytes.IsEmpty)
            throw new RubyRaisedException(new RubyException(argumentErrorClass, "empty string"), -1);

        // Only the first character must be valid; an invalid tail is irrelevant.
        int value;
        if (text.Encoding.Kind == RubyEncodingKind.Utf8)
        {
            if (Rune.DecodeFromUtf8(bytes, out var character, out _) != OperationStatus.Done)
                throw new RubyRaisedException(new RubyException(argumentErrorClass,
                    $"invalid byte sequence in {text.Encoding.Name}"), -1);
            value = character.Value;
        }
        else
        {
            if (text.Encoding.Kind == RubyEncodingKind.UsAscii && bytes[0] > 0x7f)
                throw new RubyRaisedException(new RubyException(argumentErrorClass,
                    $"invalid byte sequence in {text.Encoding.Name}"), -1);
            value = bytes[0];
        }
        return RubyValue.FromInteger(value, integerClass);
    }

    private RubyValue StringGetByte(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var index = StringByteIndex(arguments[0]);
        // Coercion can mutate the receiver. Observe its bytes only afterwards.
        var bytes = ((RubyString)receiver.Reference!).Bytes;
        if (index < 0)
            index += bytes.Length;
        return index >= 0 && index < bytes.Length ? RubyValue.FromInteger(bytes[(int)index], integerClass) : nil;
    }

    private RubyValue StringSetByte(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 2)
            throw ArgumentError(arguments.Length, "2");

        var originalIndex = StringByteIndex(arguments[0]);
        var text = (RubyString)receiver.Reference!;
        var index = originalIndex < 0 ? originalIndex + text.ByteSize : originalIndex;
        if (index < 0 || index >= text.ByteSize)
            throw new RubyRaisedException(new RubyException(indexErrorClass, $"index {originalIndex} out of string"), -1);

        var value = StringByteValue(arguments[1]);
        // CRuby checks frozen state after both conversions, even for an unchanged byte.
        if (text.IsFrozen)
            throw new RubyRaisedException(new RubyException(frozenErrorClass,
                $"can't modify frozen String: {RubyStringFormatter.Quote(text)}"), -1);

        // Value conversion may shrink/retag the receiver. The offset was already
        // normalized and validated; an offset now past the end has no visible byte.
        var bytes = text.Bytes.ToArray();
        if (index < bytes.Length)
            bytes[(int)index] = value;
        text.ReplaceBytes(bytes, text.Encoding);
        return arguments[1];
    }

    private RubyValue StringReplace(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var text = (RubyString)receiver.Reference!;
        EnsureReplaceMutable();
        var source = CoerceString(arguments[0]);
        // A coercion callback can freeze or mutate either string. Recheck the
        // receiver before observing the final source bytes and encoding.
        EnsureReplaceMutable();
        text.ReplaceFrom(source);
        return receiver;

        void EnsureReplaceMutable()
        {
            if (text.IsFrozen)
                throw new RubyRaisedException(new RubyException(frozenErrorClass,
                    $"can't modify frozen String: {RubyStringFormatter.Quote(text)}"), -1);
        }
    }

    private RubyValue StringClear(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        if (text.IsFrozen)
            throw new RubyRaisedException(new RubyException(frozenErrorClass,
                $"can't modify frozen String: {RubyStringFormatter.Quote(text)}"), -1);

        text.ReplaceBytes([], text.Encoding);
        return receiver;
    }

    private RubyValue StringPlus(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var source = CoerceString(arguments[0]);
        // to_str may mutate or retag either operand. Read their current state
        // only after conversion, and give the result its own exact byte array.
        var text = (RubyString)receiver.Reference!;
        var encoding = CompatibleStringEncoding(text, source);
        var left = text.Bytes;
        var right = source.Bytes;
        if (right.Length > Array.MaxLength - left.Length)
            throw ArgumentError("argument too big");
        var bytes = new byte[left.Length + right.Length];
        left.CopyTo(bytes);
        right.CopyTo(bytes.AsSpan(left.Length));
        var result = stringClass.CreateBytes(bytes, encoding);
        result.CopyConcatenatedCodeRange(text, source);
        return result;
    }

    private RubyValue StringRepeat(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var count = StringByteIndex(arguments[0]);
        if (count < 0)
            throw ArgumentError("negative argument");

        // NUM2LONG/to_int may mutate or retag the receiver. Observe its
        // logical bytes and encoding only after conversion has completed.
        var text = (RubyString)receiver.Reference!;
        if (count == 0 || text.IsEmpty)
            return stringClass.CreateBytes([], text.Encoding);
        var source = text.Bytes;
        if (count > Array.MaxLength / source.Length)
            throw ArgumentError("argument too big");

        var bytes = new byte[(int)count * source.Length];
        source.CopyTo(bytes);
        var filled = source.Length;
        while (filled < bytes.Length)
        {
            var length = Math.Min(filled, bytes.Length - filled);
            bytes.AsSpan(0, length).CopyTo(bytes.AsSpan(filled));
            filled += length;
        }
        var result = stringClass.CreateBytes(bytes, text.Encoding);
        if (count == 1)
            result.CopyCodeRangeFrom(text);
        return result;
    }

    private RubyValue StringConcat(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var text = (RubyString)receiver.Reference!;
        EnsureAppendMutable(text);
        if (arguments.Length == 1)
            AppendStringValue(text, arguments[0]);
        else if (arguments.Length > 1)
        {
            // CRuby stages multiple operands separately. Self operands observe
            // the live receiver at their turn; callbacks keep their mutations,
            // but a later failure does not commit any staged append bytes.
            var pending = stringClass.CreateBytes([], text.Encoding);
            foreach (var argument in arguments)
                AppendStringValue(pending, argument);
            AppendStringBytes(text, pending);
        }
        return receiver;
    }

    private RubyValue StringPrepend(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var text = (RubyString)receiver.Reference!;
        EnsureAppendMutable(text);
        if (arguments.IsEmpty)
            return receiver;

        RubyString prefix;
        if (arguments.Length == 1)
            prefix = CoerceString(arguments[0]);
        else
        {
            // Stage the prefix in argument order. Earlier operands are copied
            // before later callbacks; self operands observe the live receiver.
            prefix = stringClass.CreateBytes([], text.Encoding);
            foreach (var argument in arguments)
                AppendStringBytes(prefix, CoerceString(argument));
        }

        // Callbacks may mutate/retag/freeze the receiver. Combine the staged
        // prefix with its current logical bytes only after conversion succeeds.
        var encoding = CompatibleStringEncoding(text, prefix);
        EnsureAppendMutable(text);
        var leading = prefix.Bytes;
        var current = text.Bytes;
        if (leading.Length > Array.MaxLength - current.Length)
            throw ArgumentError("argument too big");
        var bytes = new byte[leading.Length + current.Length];
        leading.CopyTo(bytes);
        current.CopyTo(bytes.AsSpan(leading.Length));
        text.ReplaceBytes(bytes, encoding);
        return receiver;
    }

    private RubyValue StringInsert(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 2)
            throw ArgumentError(arguments.Length, "2");

        var position = StringByteIndex(arguments[0]);
        var text = (RubyString)receiver.Reference!;
        if (position == -1)
        {
            // Native append accepts StringValue, without concat's Integer path.
            AppendStringBytes(text, CoerceString(arguments[1]));
            return receiver;
        }
        if (position < 0)
            position++;

        // CRuby snapshots this optimization after NUM2LONG but before
        // StringValue. A callback can replace ASCII bytes with multibyte text.
        var singleByte = text.SingleByteOptimizable;
        var source = CoerceString(arguments[1]);
        var encoding = CompatibleStringEncoding(text, source);
        var current = text.Bytes;
        var length = CountStringCharacters(text, encoding);
        if (position > length || position < -length)
            throw new RubyRaisedException(new RubyException(indexErrorClass, $"index {position} out of string"), -1);
        if (position < 0)
            position += length;
        EnsureAppendMutable(text);

        var offset = 0;
        if (singleByte)
            offset = (int)position;
        else
            for (long character = 0; character < position && offset < current.Length; character++)
                offset += StringCharacterWidth(current[offset..], encoding);

        var insertion = source.Bytes;
        if (insertion.Length > Array.MaxLength - current.Length)
            throw ArgumentError("argument too big");
        var bytes = new byte[current.Length + insertion.Length];
        current[..offset].CopyTo(bytes);
        insertion.CopyTo(bytes.AsSpan(offset));
        current[offset..].CopyTo(bytes.AsSpan(offset + insertion.Length));
        text.ReplaceElementBytes(bytes, encoding, source, dropPrefix: false);
        return receiver;
    }

    private RubyValue StringAppend(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        // Unlike concat, << converts and checks compatibility/range before
        // rejecting a frozen receiver.
        AppendStringValue((RubyString)receiver.Reference!, arguments[0]);
        return receiver;
    }

    private void AppendStringValue(RubyString text, RubyValue argument)
    {
        if (!argument.IsInteger)
        {
            AppendStringBytes(text, CoerceString(argument));
            return;
        }

        // CRuby rejects heap Integers here, including 2**62 on 64-bit builds.
        if (!argument.IsSmallInteger)
            throw StringAppendRangeError("bignum out of char range");
        var value = argument.SmallInteger;

        var encoding = text.Encoding;
        byte[] bytes;
        if (encoding.Kind == RubyEncodingKind.Utf8)
        {
            if (value >= 0xd800 && value <= 0xdfff || value == uint.MaxValue || value == uint.MaxValue - 1)
                throw StringAppendRangeError($"invalid codepoint 0x{(uint)value:X} in UTF-8");
            if (value < 0 || value > 0x10ffff)
                throw StringAppendRangeError($"{value} out of char range");
            Span<byte> buffer = stackalloc byte[4];
            var count = new Rune((int)value).EncodeToUtf8(buffer);
            bytes = buffer[..count].ToArray();
        }
        else
        {
            if (value < 0 || value > 255)
                throw StringAppendRangeError($"{value} out of char range");
            bytes = [(byte)value];
            if (encoding.Kind == RubyEncodingKind.UsAscii && value >= 128)
                encoding = binaryEncoding;
        }

        EnsureAppendMutable(text);
        AppendBytes(text, bytes, encoding);
    }

    private void AppendBufferString(RubyString result, RubyString source)
    {
        // rb_str_buf_append treats an empty destination as 7bit in its generic
        // path even when it carries a stale VALID coderange. Its ASCII fast
        // path retains the destination's tag without inspecting its bytes.
        var encoding = result.Encoding;
        if (!source.AsciiOnly && source.Encoding != encoding)
        {
            if (result.IsEmpty || result.AsciiOnly)
                encoding = source.Encoding;
            else
                throw new RubyRaisedException(new RubyException(encodingCompatibilityErrorClass,
                    $"incompatible character encodings: {encoding.Name} and {source.Encoding.Name}"), -1);
        }
        if (source.ByteSize > Array.MaxLength - result.ByteSize)
            throw ArgumentError("argument too big");
        result.AppendString(source, encoding);
    }

    private void AppendStringBytes(RubyString text, RubyString source)
    {
        var encoding = CompatibleStringEncoding(text, source);
        EnsureAppendMutable(text);
        if (source.ByteSize > Array.MaxLength - text.ByteSize)
            throw ArgumentError("argument too big");
        text.AppendString(source, encoding);
    }

    private void AppendBytes(RubyString text, ReadOnlySpan<byte> suffix, RubyEncoding encoding)
    {
        var original = text.Bytes;
        if (suffix.Length > Array.MaxLength - original.Length)
            throw ArgumentError("argument too big");
        text.AppendBytes(suffix, encoding);
    }

    private RubyRaisedException StringAppendRangeError(string message) =>
        new(new RubyException(rangeErrorClass, message), -1);

    private void EnsureAppendMutable(RubyString text)
    {
        if (text.IsFrozen)
            throw new RubyRaisedException(new RubyException(frozenErrorClass,
                $"can't modify frozen String: {RubyStringFormatter.Quote(text)}"), -1);
    }

    private RubyValue StringByteSlice(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        var text = (RubyString)receiver.Reference!;
        long start, length;
        var allowEmpty = arguments.Length == 2;
        if (arguments.Length == 2)
        {
            start = StringByteIndex(arguments[0]);
            length = StringByteIndex(arguments[1]);
        }
        else if (arguments[0].Reference is RubyRange range)
        {
            // Range normalization uses the byte size before either endpoint's
            // callback; slicing itself observes the final bytes and encoding.
            var size = text.ByteSize;
            start = range.Start.Reference == nil ? 0 : StringByteIndex(range.Start);
            var end = range.End.Reference == nil ? -1 : StringByteIndex(range.End);
            if (start < 0)
                start += size;
            if (start < 0 || start > size)
                return nil;
            if (end < 0)
                end += size;
            // CRuby's signed-long inclusive endpoint can wrap at LONG_MAX.
            if (!range.ExcludesEnd || range.End.Reference == nil)
                end = unchecked(end + 1);
            end = Math.Min(end, size);
            length = Math.Max(unchecked(end - start), 0);
            allowEmpty = true;
        }
        else
        {
            start = StringByteIndex(arguments[0]);
            length = 1;
        }

        var bytes = text.Bytes;
        if (start > bytes.Length || length < 0)
            return nil;
        if (start < 0)
            start += bytes.Length;
        if (start < 0)
            return nil;
        length = Math.Min(length, bytes.Length - start);
        if (length == 0 && !allowEmpty)
            return nil;
        return text.ByteSlice(stringClass, (int)start, (int)length);
    }

    private byte StringByteValue(RubyValue argument)
    {
        BigInteger value;
        if (argument.IsInteger)
            value = argument.Integer;
        else
        {
            var name = argument.GetClass(integerClass).Name;
            if (GetLookupClass(argument).FindMethod("to_int") is null)
            {
                var display = argument.Reference == nil ? "nil" : argument.Reference == rubyTrue ? "true" :
                    argument.Reference == rubyFalse ? "false" : name;
                throw ClassTypeError(-1, $"no implicit conversion of {display} into Integer");
            }
            var converted = InvokeCoercionMessage(argument, "to_int", []);
            if (!converted.IsInteger)
                throw ClassTypeError(-1, $"can't convert {name} to Integer ({name}#to_int gives {converted.GetClass(integerClass).Name})");
            value = converted.Integer;
        }
        return (byte)(value & 255);
    }

    private long StringByteIndex(RubyValue argument) =>
        ConvertToNativeLong(argument, checkConversionProtocol: false);

    private long ConvertToNativeLong(RubyValue argument, bool checkConversionProtocol)
    {
        if (argument.IsSmallInteger)
            return argument.SmallInteger;

        if (!argument.IsInteger && argument.Reference is not RubyFloat)
        {
            var name = argument.GetClass(integerClass).Name;
            var converted = default(RubyValue);
            if (checkConversionProtocol)
            {
                if (argument.Reference != nil)
                    converted = CheckNativeProtocol(argument, "to_int", [], refreshDirectLookup: true);
            }
            else if (GetLookupClass(argument).FindMethod("to_int") is not null)
                converted = InvokeCoercionMessage(argument, "to_int", []);
            if (converted.IsUnset)
            {
                var display = argument.Reference == rubyTrue ? "true" : argument.Reference == rubyFalse ? "false" : name;
                throw ClassTypeError(-1, argument.Reference == nil ? "no implicit conversion from nil to integer" :
                    $"no implicit conversion of {display} into Integer");
            }
            if (!converted.IsInteger)
                throw ClassTypeError(-1, $"can't convert {name} to Integer ({name}#to_int gives {converted.GetClass(integerClass).Name})");
            argument = converted;
        }
        return NumericToNativeLong(argument, null, initializeError: false);
    }

    // NUM2LONG treats nil and Float specially before attempting rb_to_int.
    private long ConvertToNativeLong(RubyValue argument, RubyBlock? block)
    {
        if (argument.Reference == nil)
            throw CreateBinaryMessageError(typeErrorClass, "no implicit conversion from nil to integer", block);
        if (argument.Reference is not RubyFloat)
            argument = StrictToInteger(argument, block);
        return NumericToNativeLong(argument, block, initializeError: true);
    }

    private long NumericToNativeLong(RubyValue number, RubyBlock? block, bool initializeError)
    {
        if (number.IsSmallInteger) return number.SmallInteger;
        string message;
        if (number.Reference is RubyFloat floating)
        {
            var value = floating.Value;
            if (value >= -9223372036854775808d && value < 9223372036854775808d)
                return (long)value;
            var display = double.IsPositiveInfinity(value) ? "Inf" : double.IsNegativeInfinity(value) ? "-Inf" :
                value.ToString("G10", System.Globalization.CultureInfo.InvariantCulture).Replace('E', 'e');
            message = $"float {display} out of range of integer";
        }
        else
        {
            var index = number.Integer;
            if (index >= long.MinValue && index <= long.MaxValue)
                return (long)index;
            message = "bignum too big to convert into `long'";
        }
        throw initializeError ? CreateBinaryMessageError(rangeErrorClass, message, block)
            : new RubyRaisedException(new RubyException(rangeErrorClass, message), -1);
    }

    private RubyValue StringFreeze(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        var text = (RubyString)receiver.Reference!;
        if (!text.IsFrozen)
        {
            text.Freeze();
            if (text.SingletonClass is { } singleton)
                GuardFrozenSingleton(text, singleton, -1);
        }
        return receiver;
    }

    private RubyValue StringForceEncoding(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var text = (RubyString)receiver.Reference!;
        // Even an unchanged tag on a frozen String must fail before coercion.
        EnsureStringMutable(text);

        var encoding = arguments[0].Reference as RubyEncoding;
        if (encoding is null)
        {
            var name = CoerceString(arguments[0]);
            if (name.Bytes.Contains((byte)0))
                throw ArgumentError("invalid encoding name (NUL byte)");

            encoding = FindStringEncoding(name);
            if (encoding is null)
            {
                // CRuby formats the original argument after an unsuccessful
                // lookup, so an object's to_s is observable only on this path.
                var original = ConvertToString(arguments[0]);
                var display = original.Encoding.TryGetText(original.Bytes, out var value)
                    ? value : RubyStringFormatter.Quote(original)[1..^1];
                throw ArgumentError($"unknown encoding name - {display}");
            }
        }

        // to_str can freeze self. MRI calls rb_enc_associate_index only
        // when the resolved encoding differs from the current tag.
        if (text.Encoding != encoding)
        {
            EnsureStringMutable(text);
            text.ChangeEncoding(encoding);
        }
        return receiver;
    }

    private RubyEncoding? FindStringEncoding(RubyString name)
    {
        // Keep unknown byte names out of the host text projection.
        var asciiName = RubyString.IsAscii(name.Bytes) ? Encoding.ASCII.GetString(name.Bytes) : null;
        return asciiName?.ToUpperInvariant() switch
        {
            "UTF-8" or "CP65001" or "EXTERNAL" or "LOCALE" or "FILESYSTEM" => utf8Encoding,
            "US-ASCII" or "ASCII" or "ANSI_X3.4-1968" or "646" => usAsciiEncoding,
            "ASCII-8BIT" or "BINARY" or "INTERNAL" => binaryEncoding,
            _ => null
        };
    }

    private RubyValue StringStrip(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        var start = StringLeftStripStart(text);
        var end = StringRightStripLength(text);
        return CreateStringSubsequence(text, text.Bytes[start..Math.Max(start, end)], entire: start == 0 && end == text.ByteSize);
    }

    private RubyValue StringStripBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        EnsureStringMutable(text);
        text.ClearSliceCodeRange();
        // Prefix validation must precede full validation, but neither scan may
        // mutate: a malformed tail must leave leading whitespace intact.
        var start = StringLeftStripStart(text);
        var end = StringRightStripLength(text);
        if (start == 0 && end == text.ByteSize)
            return nil;

        text.ReplaceCaseBytes(text.Bytes[start..Math.Max(start, end)].ToArray(), preserveCodeRange: true);
        return receiver;
    }

    private RubyValue StringRightStrip(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        var length = StringRightStripLength(text);
        return CreateStringSubsequence(text, text.Bytes[..length], entire: length == text.ByteSize);
    }

    private RubyValue StringRightStripBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        EnsureStringMutable(text);
        text.ClearSliceCodeRange();
        var length = StringRightStripLength(text);
        if (length == text.ByteSize)
            return nil;

        text.ReplaceCaseBytes(text.Bytes[..length].ToArray(), preserveCodeRange: true);
        return receiver;
    }

    private int StringRightStripLength(RubyString text)
    {
        var bytes = text.Bytes;
        // Unlike lstrip's visited-prefix check and chop's unvalidated backward
        // grouping, CRuby rstrip rejects invalid encoding anywhere in the string.
        if (!text.ValidEncoding)
            throw new RubyRaisedException(new RubyException(encodingCompatibilityErrorClass,
                $"invalid byte sequence in {text.Encoding.Name}"), -1);

        var length = bytes.Length;
        while (length > 0)
        {
            var start = text.SingleByteOptimizable ? length - 1 : PreviousStringChopBoundary(bytes, length, text.Encoding);
            var value = text.SingleByteOptimizable ? bytes[start] : ReadCharacterSetCodepoint(bytes[start..length], text.Encoding, out _);
            if (value != 0 && value != 0x20 && (value < 0x09 || value > 0x0d))
                break;
            length = start;
        }
        return length;
    }

    private RubyValue StringLeftStrip(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        var start = StringLeftStripStart(text);
        var result = stringClass.CreateBytes(text.Bytes[start..].ToArray(), text.Encoding);
        if (start == 0) result.CopyCodeRangeFrom(text);
        else result.CopySubstringCodeRangeFrom(text);
        return result;
    }

    private RubyValue StringLeftStripBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        EnsureStringMutable(text);
        text.ClearSliceCodeRange();
        var start = StringLeftStripStart(text);
        if (start == 0)
            return nil;

        text.ReplaceCaseBytes(text.Bytes[start..].ToArray(), preserveCodeRange: true);
        return receiver;
    }

    private int StringLeftStripStart(RubyString text)
    {
        var bytes = text.Bytes;
        var start = 0;
        while (start < bytes.Length)
        {
            // CRuby validates only the visited UTF-8 prefix, including the first
            // nonspace scalar. Single-byte US-ASCII permits high bytes here.
            if (!text.SingleByteOptimizable && text.Encoding.Kind == RubyEncodingKind.Utf8 && bytes[start] >= 0x80 &&
                Rune.DecodeFromUtf8(bytes[start..], out _, out _) != OperationStatus.Done)
                throw ArgumentError($"invalid byte sequence in {text.Encoding.Name}");

            var value = bytes[start];
            if (value != 0 && value != 0x20 && (value < 0x09 || value > 0x0d))
                break;
            start++;
        }
        return start;
    }

    private RubyValue StringChop(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        return CreateStringSubsequence(text, text.Bytes[..StringChopLength(text)], entire: false);
    }

    private RubyValue StringChopBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        EnsureStringMutable(text);
        if (text.IsEmpty)
            return nil;

        text.ReplaceCaseBytes(text.Bytes[..StringChopLength(text)].ToArray(), preserveCodeRange: text.HasSevenBitCodeRange);
        return receiver;
    }

    private static int StringChopLength(RubyString text)
    {
        var bytes = text.Bytes;
        if (bytes.IsEmpty)
            return 0;

        // CRuby's previous-character boundary scans backwards across UTF-8
        // continuation bytes even for malformed/truncated groups. This differs
        // from the forward valid-scalar grouping used by chr and reverse.
        var length = PreviousStringChopBoundary(bytes, bytes.Length, text.Encoding);
        if (bytes[length] == '\n' && length > 0)
        {
            var previous = PreviousStringChopBoundary(bytes, length, text.Encoding);
            if (bytes[previous] == '\r')
                length = previous;
        }
        return length;
    }

    private static int PreviousStringChopBoundary(ReadOnlySpan<byte> bytes, int end, RubyEncoding encoding)
    {
        var start = end - 1;
        if (encoding.Kind == RubyEncodingKind.Utf8)
            while (start > 0 && (bytes[start] & 0xc0) == 0x80)
                start--;
        return start;
    }

    private RubyValue StringChomp(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        // CRuby converts even for an empty receiver. Conversion may mutate or
        // retag the source; the result uses its state only after the callback.
        var separator = arguments.IsEmpty ? globals["$/"] : arguments[0];
        var disabled = separator.Reference == nil;
        var suffix = disabled ? null : CoerceString(separator);
        var text = (RubyString)receiver.Reference!;
        var length = disabled ? text.ByteSize : StringChompLength(text, suffix);
        return stringClass.CreateBytes(text.Bytes[..length].ToArray(), text.Encoding);
    }

    private RubyValue StringChompBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        var text = (RubyString)receiver.Reference!;
        EnsureStringMutable(text);
        if (text.ByteSize == 0)
            return nil;

        var separator = arguments.IsEmpty ? globals["$/"] : arguments[0];
        if (separator.Reference == nil)
            return nil;

        var suffix = CoerceString(separator);
        var length = StringChompLength(text, suffix);
        if (length == text.ByteSize)
            return nil;

        // A matching separator can freeze the receiver during to_str. CRuby
        // rechecks only when the operation would actually remove bytes.
        EnsureStringMutable(text);
        text.ReplaceBytes(text.Bytes[..length].ToArray(), text.Encoding);
        return receiver;
    }

    private int StringChompLength(RubyString text, RubyString? suffix)
    {
        var bytes = text.Bytes;
        var ending = suffix is null ? "\n"u8 : suffix.Bytes;
        var length = bytes.Length;
        if (ending.SequenceEqual("\n"u8))
        {
            if (length > 0 && bytes[length - 1] == '\n')
                length--;
            if (length > 0 && bytes[length - 1] == '\r')
                length--;
        }
        else if (ending.IsEmpty)
        {
            while (length > 0 && bytes[length - 1] == '\n')
            {
                length--;
                if (length > 0 && bytes[length - 1] == '\r')
                    length--;
            }
        }
        else if (ending.Length <= bytes.Length)
        {
            var encoding = CompatibleStringEncoding(text, suffix!);
            if (suffix!.ValidEncoding && EndsAtCharacterBoundary(bytes, ending, encoding))
                length -= ending.Length;
        }
        return length;
    }

    private RubyValue StringDeletePrefix(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var text = (RubyString)receiver.Reference!;
        var length = StringDeletePrefixLength(text, arguments[0]);
        return CreateStringSubsequence(text, text.Bytes[length..], entire: length == 0);
    }

    private RubyValue StringDeletePrefixBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var text = (RubyString)receiver.Reference!;
        EnsureStringMutable(text);
        var length = StringDeletePrefixLength(text, arguments[0]);
        if (length == 0)
            return nil;

        // Conversion may freeze the source; only a matching, nonempty prefix
        // causes CRuby to check again before changing bytes.
        EnsureStringMutable(text);
        text.ReplaceBytes(text.Bytes[length..].ToArray(), text.Encoding);
        return receiver;
    }

    private int StringDeletePrefixLength(RubyString text, RubyValue argument)
    {
        // CRuby retains this pre-conversion encoding for the broken-prefix
        // boundary path. A valid prefix instead checks the current encodings.
        var encoding = text.Encoding;
        var prefix = CoerceString(argument);
        var brokenPrefix = !prefix.ValidEncoding;
        if (!brokenPrefix)
            encoding = CompatibleStringEncoding(text, prefix);

        var length = prefix.ByteSize;
        var bytes = text.Bytes;
        if (length == 0 || !bytes.StartsWith(prefix.Bytes))
            return 0;

        // All supported encodings are ASCII compatible. Broken prefixes skip
        // compatibility checking, but cannot be removed from a valid source.
        if (brokenPrefix && (text.ValidEncoding || !IsStringRightBoundary(bytes, length, encoding)))
            return 0;
        return length;
    }

    private RubyValue StringDeleteSuffix(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var text = (RubyString)receiver.Reference!;
        var length = StringDeleteSuffixLength(text, arguments[0]);
        return CreateStringSubsequence(text, text.Bytes[..(text.ByteSize - length)], entire: length == 0);
    }

    private RubyValue StringDeleteSuffixBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var text = (RubyString)receiver.Reference!;
        EnsureStringMutable(text);
        var length = StringDeleteSuffixLength(text, arguments[0]);
        if (length == 0)
            return nil;

        // As in CRuby, a callback-frozen source is checked again only when
        // the suffix matches and a nonempty removal will take place.
        EnsureStringMutable(text);
        text.ReplaceCaseBytes(text.Bytes[..(text.ByteSize - length)].ToArray(), preserveCodeRange: text.HasSevenBitCodeRange);
        return receiver;
    }

    private int StringDeleteSuffixLength(RubyString text, RubyValue argument)
    {
        var suffix = CoerceString(argument);
        // Broken suffixes never match and skip compatibility checking. Valid
        // suffixes check current tags before even empty/long suffix shortcuts.
        if (!suffix.ValidEncoding)
            return 0;
        var encoding = CompatibleStringEncoding(text, suffix);
        var length = suffix.ByteSize;
        return length != 0 && length <= text.ByteSize &&
            EndsAtCharacterBoundary(text.Bytes, suffix.Bytes, encoding) ? length : 0;
    }

    private RubyValue StringReverse(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        var result = stringClass.CreateBytes(text.IsEmpty ? [] : ReverseStringBytes(text), text.Encoding);
        if (text.ByteSize <= 1 || text.CachedCodeRange is RubyString.CodeRange.SevenBit or RubyString.CodeRange.Valid)
            result.CopyCodeRangeFrom(text);
        return result;
    }

    private RubyValue StringReverseBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        var text = (RubyString)receiver.Reference!;
        EnsureStringMutable(text);
        if (!text.IsEmpty)
        {
            var result = ReverseStringBytes(text);
            text.ClearSliceCodeRange();
            text.ReplaceCaseBytes(result, preserveCodeRange: true);
        }
        return receiver;
    }

    private static byte[] ReverseStringBytes(RubyString text)
    {
        var bytes = text.Bytes;
        var result = new byte[bytes.Length];
        var remaining = result.Length;
        // CRuby walks forward by valid UTF-8 scalar width, or one byte for
        // malformed/truncated sequences. Other supported encodings use bytes.
        while (!bytes.IsEmpty)
        {
            var width = text.SingleByteOptimizable ? 1 : StringCharacterWidth(bytes, text.Encoding);
            remaining -= width;
            bytes[..width].CopyTo(result.AsSpan(remaining));
            bytes = bytes[width..];
        }
        return result;
    }

    private RubyValue StringStartsWith(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var text = (RubyString)receiver.Reference!;
        foreach (var argument in arguments)
        {
            var prefix = CoerceString(argument);
            // to_str may change either string, including the receiver's encoding.
            var encoding = CompatibleStringEncoding(text, prefix);
            var bytes = text.Bytes;
            if (bytes.StartsWith(prefix.Bytes) && IsStringRightBoundary(bytes, prefix.ByteSize, encoding))
                return rubyTrue;
        }

        return rubyFalse;
    }

    private static bool IsStringRightBoundary(ReadOnlySpan<byte> bytes, int position, RubyEncoding encoding) =>
        AdjustStringRightBoundary(bytes, position, encoding) == position;

    private static bool IsStringLeftBoundary(ReadOnlySpan<byte> bytes, int position, RubyEncoding encoding) =>
        encoding.Kind != RubyEncodingKind.Utf8 || position == 0 || position == bytes.Length ||
        (bytes[position] & 0xc0) != 0x80;

    private static int AdjustStringLeftBoundary(ReadOnlySpan<byte> bytes, int position, RubyEncoding encoding)
    {
        while (!IsStringLeftBoundary(bytes, position, encoding))
            position--;
        return position;
    }

    private static int AdjustStringRightBoundary(ReadOnlySpan<byte> bytes, int position, RubyEncoding encoding)
    {
        var start = AdjustStringLeftBoundary(bytes, position, encoding);
        if (start == position)
            return position;

        // CRuby adjusts left to the preceding non-continuation byte, then right
        // by its character width. Invalid bytes advance one; truncated UTF-8
        // advances to the end. This differs from suffix boundary checking.
        var status = Rune.DecodeFromUtf8(bytes[start..], out _, out var width);
        width = status == OperationStatus.NeedMoreData ? bytes.Length - start :
            status == OperationStatus.Done ? width : 1;
        return start + width;
    }

    private RubyValue StringEndsWith(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var text = (RubyString)receiver.Reference!;
        foreach (var argument in arguments)
        {
            var suffix = CoerceString(argument);
            var encoding = CompatibleStringEncoding(text, suffix);
            if (EndsAtCharacterBoundary(text.Bytes, suffix.Bytes, encoding))
                return rubyTrue;
        }

        return rubyFalse;
    }

    private RubyValue StringIncludes(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var text = (RubyString)receiver.Reference!;
        var needle = CoerceString(arguments[0]);
        // Conversion may mutate either string. Compatibility precedes even the
        // too-long/invalid-needle exits, and a broken haystack remains searchable.
        var encoding = CompatibleStringEncoding(text, needle);
        if (!needle.ValidEncoding)
            return rubyFalse;
        var bytes = text.Bytes;
        var search = needle.Bytes;
        if (search.IsEmpty)
            return rubyTrue;
        for (var position = 0; position <= bytes.Length - search.Length; position++)
        {
            var relativeIndex = bytes[position..].IndexOf(search);
            if (relativeIndex < 0)
                break;
            position += relativeIndex;
            // Search uses the candidate's left boundary, unlike start_with?'s
            // right boundary adjustment for malformed/truncated UTF-8 groups.
            if (IsStringBoundary(bytes, position, encoding))
                return rubyTrue;
        }
        return rubyFalse;
    }

    private RubyValue StringIndex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        var text = (RubyString)receiver.Reference!;
        // Native index captures character length before NUM2LONG. Out-of-range
        // offsets return before StringValue, even if to_int changed the receiver.
        var length = CountStringCharacters(text);
        var offset = arguments.Length == 2 ? StringByteIndex(arguments[1]) : 0;
        if (offset < 0)
            offset += length;
        if (offset < 0 || offset > length)
            return nil;

        var needle = CoerceString(arguments[0]);
        // Both callbacks may mutate/retag either operand. Compatibility precedes
        // invalid needles and the second bounds check against the live bytes.
        var encoding = CompatibleStringEncoding(text, needle);
        if (!needle.ValidEncoding)
            return nil;
        var bytes = text.Bytes;
        var search = needle.Bytes;
        var start = 0;
        for (long character = 0; character < offset; character++)
        {
            if (start == bytes.Length)
                return nil;
            start += text.SingleByteOptimizable ? 1 : StringCharacterWidth(bytes[start..], text.Encoding);
        }
        if (search.IsEmpty)
            return RubyValue.FromInteger(CountStringPrefixCharacters(bytes[..start], text), integerClass);
        for (var position = start; position <= bytes.Length - search.Length; position++)
        {
            var relativeIndex = bytes[position..].IndexOf(search);
            if (relativeIndex < 0)
                break;
            position += relativeIndex;
            if (IsStringBoundary(bytes, position, encoding))
                return RubyValue.FromInteger(CountStringPrefixCharacters(bytes[..position], text), integerClass);
        }
        return nil;
    }

    private RubyValue StringReverseIndex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        var text = (RubyString)receiver.Reference!;
        // rindex saves character length before NUM2LONG. Negative positions
        // normalize against it; high positions clamp instead of rejecting.
        var length = CountStringCharacters(text);
        var offset = arguments.Length == 2 ? StringByteIndex(arguments[1]) : length;
        if (offset < 0)
            offset += length;
        if (offset < 0)
            return nil;
        offset = Math.Min(offset, length);

        var needle = CoerceString(arguments[0]);
        var encoding = CompatibleStringEncoding(text, needle);
        if (!needle.ValidEncoding)
            return nil;
        var bytes = text.Bytes;
        var search = needle.Bytes;
        var start = 0;
        long character = 0;
        while (character < offset && start < bytes.Length)
        {
            start += text.SingleByteOptimizable ? 1 : StringCharacterWidth(bytes[start..], text.Encoding);
            character++;
        }
        if (search.IsEmpty)
            return RubyValue.FromInteger(CountStringPrefixCharacters(bytes[..start], text), integerClass);
        start = Math.Min(start, bytes.Length - search.Length);
        for (var position = start; position >= 0; position--)
        {
            if (bytes[position..].StartsWith(search) && IsStringBoundary(bytes, position, encoding))
                return RubyValue.FromInteger(CountStringPrefixCharacters(bytes[..position], text), integerClass);
        }
        return nil;
    }

    private RubyValue StringPartition(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var text = (RubyString)receiver.Reference!;
        var separator = CoerceString(arguments[0], splitSeparator: true);
        // StringValue may mutate or retag either operand. Inspect live values,
        // checking compatibility even for broken or oversized separators.
        var encoding = CompatibleStringEncoding(text, separator);
        var bytes = text.Bytes;
        var search = separator.Bytes;
        var match = -1;
        if (separator.ValidEncoding)
        {
            for (var position = 0; position <= bytes.Length - search.Length; position++)
            {
                var relativeIndex = bytes[position..].IndexOf(search);
                if (relativeIndex < 0)
                    break;
                position += relativeIndex;
                if (IsStringBoundary(bytes, position, encoding))
                {
                    match = position;
                    break;
                }
            }
        }
        // Native partition retains the exact separator on success. Other
        // elements are fresh base Strings; copying preserves readonly ownership.
        if (match >= 0)
            return new RubyArray(arrayClass, [
                CreateStringSubsequence(text, bytes[..match]),
                separator,
                CreateStringSubsequence(text, bytes[(match + search.Length)..])]);
        return new RubyArray(arrayClass, [
            CreateStringSubsequence(text, bytes, entire: true),
            stringClass.CreateBytes([], text.Encoding),
            stringClass.CreateBytes([], text.Encoding)]);
    }

    private RubyValue StringReversePartition(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var text = (RubyString)receiver.Reference!;
        var separator = CoerceString(arguments[0], splitSeparator: true);
        // Coercion may replace or retag either operand. Compatibility precedes
        // even broken/oversized separators, and all reads use the live values.
        var encoding = CompatibleStringEncoding(text, separator);
        var bytes = text.Bytes;
        var search = separator.Bytes;
        var match = -1;
        if (separator.ValidEncoding)
        {
            for (var position = bytes.Length - search.Length; position >= 0; position--)
            {
                if (bytes[position..].StartsWith(search) && IsStringBoundary(bytes, position, encoding))
                {
                    match = position;
                    break;
                }
            }
        }
        // Keep the exact separator on success; copied base parts preserve the
        // source tag without revoking writable ownership of readonly operands.
        if (match >= 0)
            return new RubyArray(arrayClass, [
                CreateStringSubsequence(text, bytes[..match]),
                separator,
                CreateStringSubsequence(text, bytes[(match + search.Length)..])]);
        return new RubyArray(arrayClass, [
            stringClass.CreateBytes([], text.Encoding),
            stringClass.CreateBytes([], text.Encoding),
            CreateStringSubsequence(text, bytes, entire: true)]);
    }

    private RubyValue StringCenter(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        // Conversion callbacks may mutate either operand. Observe live bytes,
        // encoding and character counts only after both conversions finish.
        var width = StringByteIndex(arguments[0]);
        var pad = arguments.Length == 2 ? CoerceString(arguments[1]) : null;
        var text = (RubyString)receiver.Reference!;
        var encoding = pad is null ? text.Encoding : CompatibleStringEncoding(text, pad);
        var padding = pad is null ? " "u8 : pad.Bytes;
        if (padding.IsEmpty)
            throw ArgumentError("zero width padding");

        var bytes = text.Bytes;
        var characters = text.Length;
        if (width <= characters)
            return text.Retag(stringClass, text.Encoding);

        var missing = width - characters;
        var left = missing / 2;
        var right = missing - left;
        var padCharacters = pad is null ? 1 : CountStringCharacters(pad, encoding);
        var leftTailBytes = PrefixBytes(left % padCharacters, padding, encoding, pad?.SingleByteOptimizable ?? true);
        var rightTailBytes = PrefixBytes(right % padCharacters, padding, encoding, pad?.SingleByteOptimizable ?? true);
        var leftRepeats = left / padCharacters;
        var rightRepeats = right / padCharacters;
        var available = Array.MaxLength - bytes.Length;
        // Bound each side before multiplication or allocation, including widths
        // near LONG_MAX and multibyte padding whose byte size exceeds its width.
        if (leftTailBytes > available || leftRepeats > (available - leftTailBytes) / padding.Length)
            throw ArgumentError("argument too big");
        var leftBytes = (int)leftRepeats * padding.Length + leftTailBytes;
        available -= leftBytes;
        if (rightTailBytes > available || rightRepeats > (available - rightTailBytes) / padding.Length)
            throw ArgumentError("argument too big");
        var rightBytes = (int)rightRepeats * padding.Length + rightTailBytes;

        var result = new byte[leftBytes + bytes.Length + rightBytes];
        FillPadding(result.AsSpan(0, leftBytes), padding);
        bytes.CopyTo(result.AsSpan(leftBytes));
        // Each side restarts at the beginning of the padding string.
        FillPadding(result.AsSpan(leftBytes + bytes.Length), padding);
        var padded = stringClass.CreateBytes(result, encoding);
        padded.CopyPaddingCodeRangeFrom(text, pad);
        return padded;

        static int PrefixBytes(long count, ReadOnlySpan<byte> padding, RubyEncoding encoding, bool singleByte)
        {
            var size = 0;
            for (; count > 0; count--)
                size += singleByte ? 1 : StringCharacterWidth(padding[size..], encoding);
            return size;
        }

        static void FillPadding(Span<byte> destination, ReadOnlySpan<byte> padding)
        {
            if (padding.Length == 1)
            {
                destination.Fill(padding[0]);
                return;
            }
            while (destination.Length >= padding.Length)
            {
                padding.CopyTo(destination);
                destination = destination[padding.Length..];
            }
            padding[..destination.Length].CopyTo(destination);
        }
    }

    private RubyValue StringRightJustify(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        // NUM2LONG and StringValue may run Ruby callbacks. Read both operands
        // only after those callbacks, including when padding is unnecessary.
        var width = StringByteIndex(arguments[0]);
        var pad = arguments.Length == 2 ? CoerceString(arguments[1]) : null;
        var text = (RubyString)receiver.Reference!;
        var encoding = pad is null ? text.Encoding : CompatibleStringEncoding(text, pad);
        var padding = pad is null ? " "u8 : pad.Bytes;
        if (padding.IsEmpty)
            throw ArgumentError("zero width padding");

        var bytes = text.Bytes;
        var characters = text.Length;
        if (width <= characters)
            return text.Retag(stringClass, text.Encoding);

        var missing = width - characters;
        var padCharacters = pad is null ? 1 : CountStringCharacters(pad, encoding);
        var tailBytes = 0;
        for (var tail = missing % padCharacters; tail > 0; tail--)
            tailBytes += (pad?.SingleByteOptimizable ?? true) ? 1 : StringCharacterWidth(padding[tailBytes..], encoding);
        var repeats = missing / padCharacters;
        var available = Array.MaxLength - bytes.Length;
        if (tailBytes > available || repeats > (available - tailBytes) / padding.Length)
            throw ArgumentError("argument too big");

        var paddingBytes = (int)repeats * padding.Length + tailBytes;
        var result = new byte[paddingBytes + bytes.Length];
        var destination = result.AsSpan(0, paddingBytes);
        if (padding.Length == 1)
        {
            destination.Fill(padding[0]);
        }
        else
        {
            for (; repeats > 0; repeats--, destination = destination[padding.Length..])
                padding.CopyTo(destination);
            padding[..tailBytes].CopyTo(destination);
        }
        bytes.CopyTo(result.AsSpan(paddingBytes));
        var padded = stringClass.CreateBytes(result, encoding);
        padded.CopyPaddingCodeRangeFrom(text, pad);
        return padded;
    }

    private RubyValue StringLeftJustify(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        // Match native NUM2LONG/StringValue ordering; callbacks may mutate both operands.
        var width = StringByteIndex(arguments[0]);
        var pad = arguments.Length == 2 ? CoerceString(arguments[1]) : null;
        var text = (RubyString)receiver.Reference!;
        var encoding = pad is null ? text.Encoding : CompatibleStringEncoding(text, pad);
        var padding = pad is null ? " "u8 : pad.Bytes;
        if (padding.IsEmpty)
            throw ArgumentError("zero width padding");

        var bytes = text.Bytes;
        var characters = text.Length;
        if (width <= characters)
            return text.Retag(stringClass, text.Encoding);

        var missing = width - characters;
        var padCharacters = pad is null ? 1 : CountStringCharacters(pad, encoding);
        var tailBytes = 0;
        for (var tail = missing % padCharacters; tail > 0; tail--)
            tailBytes += (pad?.SingleByteOptimizable ?? true) ? 1 : StringCharacterWidth(padding[tailBytes..], encoding);

        var repeats = missing / padCharacters;
        var available = Array.MaxLength - bytes.Length;
        if (tailBytes > available || repeats > (available - tailBytes) / padding.Length)
            throw ArgumentError("argument too big");

        var result = new byte[bytes.Length + (int)repeats * padding.Length + tailBytes];
        bytes.CopyTo(result);
        var destination = result.AsSpan(bytes.Length);
        if (padding.Length == 1)
        {
            destination.Fill(padding[0]);
        }
        else
        {
            for (; repeats > 0; repeats--, destination = destination[padding.Length..])
                padding.CopyTo(destination);
            padding[..tailBytes].CopyTo(destination);
        }

        var padded = stringClass.CreateBytes(result, encoding);
        padded.CopyPaddingCodeRangeFrom(text, pad);
        return padded;
    }

    private RubyValue StringSplit(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        var text = (RubyString)receiver.Reference!;
        var separatorValue = arguments.IsEmpty ? globals.GetValueOrDefault("$;") : arguments[0];
        var separator = separatorValue.IsUnset || separatorValue.Reference == nil ? null :
            CoerceString(separatorValue, splitSeparator: true);
        if (separator is not null)
            EnsureValidStringBytes(separator.Bytes, separator.Encoding);
        EnsureValidStringBytes(text.Bytes, text.Encoding);
        var bytes = text.Bytes;
        if (bytes.IsEmpty)
            return new RubyArray(arrayClass, []);

        var encoding = separator is null ? text.Encoding : CompatibleStringEncoding(text, separator);
        var delimiter = separator is null ? " "u8 : separator.Bytes;
        var fields = new List<RubyValue>();
        var start = 0;
        if (delimiter.SequenceEqual(" "u8))
        {
            while (start < bytes.Length)
            {
                while (start < bytes.Length && IsSplitWhitespace(bytes[start]))
                    start++;
                var end = start;
                while (end < bytes.Length && !IsSplitWhitespace(bytes[end]))
                    end++;
                if (end > start)
                    AddField(bytes[start..end]);
                start = end;
            }
        }
        else if (delimiter.IsEmpty)
        {
            while (start < bytes.Length)
            {
                var width = StringCharacterWidth(bytes[start..], text.Encoding);
                AddField(bytes.Slice(start, width));
                start += width;
            }
        }
        else
        {
            for (var position = 0; position < bytes.Length;)
            {
                var relativeIndex = bytes[position..].IndexOf(delimiter);
                if (relativeIndex < 0)
                    break;
                position += relativeIndex;
                if (IsStringBoundary(bytes, position, encoding))
                {
                    AddField(bytes[start..position]);
                    start = position += delimiter.Length;
                }
                else
                {
                    position++;
                }
            }
            AddField(bytes[start..]);
            while (fields.Count > 0 && ((RubyString)fields[^1].Reference!).ByteSize == 0)
                fields.RemoveAt(fields.Count - 1);
        }
        var result = new RubyArray(arrayClass, fields.ToArray());
        return delimiter.IsEmpty ? result.WithNativeCapacity(bytes.Length) : result.WithNativeDefaultGrowth();

        void AddField(ReadOnlySpan<byte> field) =>
            fields.Add(stringClass.CreateBytes(field.ToArray(), text.Encoding));
    }

    private static bool IsSplitWhitespace(byte value) =>
        value == ' ' || value is >= (byte)'\t' and <= (byte)'\r';

    private static bool EndsAtCharacterBoundary(ReadOnlySpan<byte> bytes, ReadOnlySpan<byte> suffix, RubyEncoding encoding) =>
        bytes.EndsWith(suffix) && IsStringBoundary(bytes, bytes.Length - suffix.Length, encoding);

    private static bool IsStringBoundary(ReadOnlySpan<byte> bytes, int position, RubyEncoding encoding)
    {
        if (encoding.Kind != RubyEncodingKind.Utf8 || position == 0 || position == bytes.Length ||
            (bytes[position] & 0xc0) != 0x80)
            return true;

        var start = position - 1;
        while (start > 0 && position - start < 4 && (bytes[start] & 0xc0) == 0x80)
            start--;

        return StringCharacterWidth(bytes[start..], encoding) <= position - start;
    }

    private RubyString CreateStringSubsequence(RubyString source, ReadOnlySpan<byte> bytes, bool entire = false)
    {
        var result = stringClass.CreateBytes(bytes.ToArray(), source.Encoding);
        if (entire) result.CopyCodeRangeFrom(source);
        else result.CopySubstringCodeRangeFrom(source);
        return result;
    }

    private static int CountStringPrefixCharacters(ReadOnlySpan<byte> bytes, RubyString text)
    {
        if (text.SingleByteOptimizable) return bytes.Length;
        if (text.CachedCodeRange != RubyString.CodeRange.Valid) return CountStringCharacters(bytes, text.Encoding);
        var count = 0;
        foreach (var value in bytes) if ((value & 0xC0) != 0x80) count++;
        return count;
    }

    private static int StringSubstringOffset(ReadOnlySpan<byte> bytes, long count, RubyString text)
    {
        if (text.SingleByteOptimizable) return (int)Math.Min(count, bytes.Length);
        var offset = 0;
        if (text.Encoding.Kind == RubyEncodingKind.Utf8 && text.CachedCodeRange == RubyString.CodeRange.Valid)
        {
            while (offset < bytes.Length)
            {
                if ((bytes[offset] & 0xC0) != 0x80)
                {
                    if (count == 0) break;
                    count--;
                }
                offset++;
            }
        }
        else for (; count > 0 && offset < bytes.Length; count--)
            offset += StringCharacterWidth(bytes[offset..], text.Encoding);
        return offset;
    }

    private static int CountStringCharacters(RubyString text) => CountStringCharacters(text, text.Encoding);

    private static int CountStringCharacters(RubyString text, RubyEncoding encoding)
    {
        if (text.SingleByteOptimizable || encoding.Kind != RubyEncodingKind.Utf8) return text.ByteSize;
        if (text.CachedCodeRange != RubyString.CodeRange.Valid) return CountStringCharacters(text.Bytes, encoding);
        var count = 0;
        foreach (var value in text.Bytes) if ((value & 0xC0) != 0x80) count++;
        return count;
    }

    private static int CountStringCharacters(ReadOnlySpan<byte> bytes, RubyEncoding encoding)
    {
        if (encoding.Kind != RubyEncodingKind.Utf8)
            return bytes.Length;

        var count = 0;
        while (!bytes.IsEmpty)
        {
            bytes = bytes[StringCharacterWidth(bytes, encoding)..];
            count++;
        }
        return count;
    }

    private static int StringCharacterWidth(ReadOnlySpan<byte> bytes, RubyEncoding encoding) =>
        encoding.Kind == RubyEncodingKind.Utf8 &&
        Rune.DecodeFromUtf8(bytes, out _, out var count) == OperationStatus.Done ? count : 1;

    private static int ReadStringCharacter(ReadOnlySpan<byte> bytes, RubyEncoding encoding, out int width)
    {
        if (encoding.Kind == RubyEncodingKind.Utf8)
        {
            Rune.DecodeFromUtf8(bytes, out var character, out width);
            return character.Value;
        }

        width = 1;
        return bytes[0];
    }

    private static bool TryCompatibleStringEncoding(RubyString left, RubyString right, out RubyEncoding encoding)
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

    private RubyEncoding CompatibleStringEncoding(RubyString left, RubyString right)
    {
        if (left.Encoding == right.Encoding || right.ByteSize == 0 || right.AsciiOnly)
            return left.Encoding;
        if (left.AsciiOnly)
            return right.Encoding;

        throw new RubyRaisedException(new RubyException(encodingCompatibilityErrorClass,
            $"incompatible character encodings: {left.Encoding.Name} and {right.Encoding.Name}"), -1);
    }

    private void EnsureValidStringBytes(ReadOnlySpan<byte> bytes, RubyEncoding encoding)
    {
        if (!encoding.IsValid(bytes))
            throw ArgumentError($"invalid byte sequence in {encoding.Name}");
    }

    private void EnsureStringMutable(RubyString text)
    {
        if (text.IsFrozen)
            throw new RubyRaisedException(new RubyException(frozenErrorClass,
                $"can't modify frozen {text.Class.Name}: {RubyStringFormatter.Quote(text)}"), -1);
    }

    private RubyString CoerceString(RubyValue value, bool splitSeparator = false)
    {
        if (value.Reference is RubyString text)
            return text;

        var className = value.GetClass(integerClass).Name;
        if (GetLookupClass(value).FindMethod("to_str") is not null)
        {
            var converted = InvokeCoercionMessage(value, "to_str", []);
            if (converted.Reference is RubyString result)
                return result;
            if (!splitSeparator || converted.Reference != nil)
                throw ClassTypeError(-1,
                    $"can't convert {className} to String ({className}#to_str gives {converted.GetClass(integerClass).Name})");
        }

        var name = value.Reference == nil ? "nil" :
            value.Reference == rubyTrue ? "true" : value.Reference == rubyFalse ? "false" : className;
        throw ClassTypeError(-1, splitSeparator ? $"wrong argument type {name} (expected Regexp)" :
            $"no implicit conversion of {name} into String");
    }

}
