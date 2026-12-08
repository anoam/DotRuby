using System.Globalization;
using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly Dictionary<RubySymbol, RubyString> rangeSymbolNames = [];

    private RubyString RangeSymbolName(RubySymbol symbol)
    {
        // rb_sym2str gives the same frozen name object to each traversal.
        if (!rangeSymbolNames.TryGetValue(symbol, out var name))
            rangeSymbolNames.Add(symbol, name = SymbolNameString(symbol).Snapshot(frozen: true));
        return name;
    }

    private RubyString? CheckRangeStringStart(RubyValue value) => ConvertRangeString(value, required: false);

    private RubyString RequireRangeString(RubyValue value) => ConvertRangeString(value, required: true)!;

    private RubyString? ConvertRangeString(RubyValue value, bool required)
    {
        if (value.Reference is RubyString text)
            return text;
        var converted = CheckNativeProtocol(value, "to_str", [], refreshDirectLookup: true);
        if (converted.Reference is RubyString result)
            return result;

        if (!required && (converted.IsUnset || converted.Reference == nil))
            return null;
        var type = value.GetClass(integerClass).Name;
        if (converted.IsUnset)
        {
            var name = value.Reference == nil ? "nil" :
                value.Reference == rubyTrue ? "true" : value.Reference == rubyFalse ? "false" : type;
            throw ClassTypeError(-1, $"no implicit conversion of {name} into String");
        }
        throw ClassTypeError(-1,
            $"can't convert {type} to String ({type}#to_str gives {converted.GetClass(integerClass).Name})");
    }

    private void YieldRangeStrings(RubyString start, RubyString? end, bool excludesEnd, bool symbols, RubyBlock block)
    {
        WalkRangeStrings(start, end, excludesEnd, text =>
        {
            block([symbols ? (RubyValue)InternDynamicSymbol(text) : text]);
            return false;
        });
    }

    // rb_str_upto_each stops immediately when its callback reports a match.
    private bool WalkRangeStrings(RubyString start, RubyString? end, bool excludesEnd, Func<RubyString, bool> visit)
    {
        if (end is not null)
        {
            var encoding = RangeStringEncoding(start, end);
            var ascii = start.AsciiOnly && end.AsciiOnly;
            if (ascii && start.ByteSize == 1 && end.ByteSize == 1)
            {
                // Snapshot both bounds before the block can mutate either object.
                // The pinned x86-64 build uses signed char for this branch.
                // A stale 7-bit coderange can admit bytes with their high bit set.
                var limit = unchecked((sbyte)end.Bytes[0]) + (excludesEnd ? 0 : 1);
                for (var value = (int)unchecked((sbyte)start.Bytes[0]); value < limit; value++)
                    if (visit(stringClass.CreateBytes([unchecked((byte)value)], encoding)))
                        return true;
                return false;
            }
            if (ascii && IsRangeDecimal(start) && IsRangeDecimal(end))
                return WalkRangeDecimalStrings(start, end, excludesEnd, visit);

            var comparison = StringCompare(start, [end]).SmallInteger;
            if (comparison > 0 || (excludesEnd && comparison == 0))
                return false;
            var afterEnd = InvokeEnumerableProtocol(end, "succ", [], null);
            // End's successor may have changed the start before this copy.
            var current = start.Retag(stringClass, start.Encoding);
            while (!RangeStringStop(current, afterEnd))
            {
                var next = excludesEnd || !RubyString.EqualsBytesAndEncoding(current, end)
                    ? InvokeEnumerableProtocol(current, "succ", [], null) : nil;
                if (visit(current))
                    return true;
                if (next.Reference == nil)
                    return false;
                current = RequireRangeString(next);
                if (excludesEnd && RubyString.EqualsBytesAndEncoding(current, end) ||
                    current.ByteSize > end.ByteSize || current.IsEmpty)
                    return false;
            }
            return false;
        }

        if (start.AsciiOnly && IsRangeDecimal(start))
            return WalkRangeDecimalStrings(start, null, excludesEnd, visit);
        var endless = start.Retag(stringClass, start.Encoding);
        do
        {
            var next = InvokeEnumerableProtocol(endless, "succ", [], null);
            if (visit(endless))
                return true;
            endless = RequireRangeString(next);
        } while (!endless.IsEmpty);

        return false;
    }

    private RubyEncoding RangeStringEncoding(RubyString start, RubyString end)
    {
        if (start.Encoding == end.Encoding || end.IsEmpty)
            return start.Encoding;
        if (start.IsEmpty)
            return end.AsciiOnly ? start.Encoding : end.Encoding;

        // The native compatibility check observes both coderanges before the
        // separate ASCII fast-path test, even when either string is ASCII.
        _ = start.AsciiOnly;
        return CompatibleStringEncoding(start, end);
    }

    private bool RangeStringStop(RubyString current, RubyValue afterEnd) =>
        afterEnd.Reference is RubyString text ? RubyString.EqualsBytesAndEncoding(current, text) :
            RangeRespondsTo(afterEnd, "to_str") && IsTruthy(ReverseNativeEqual(afterEnd, current));

    private static bool IsRangeDecimal(RubyString text) =>
        !text.IsEmpty && text.Bytes.IndexOfAnyExceptInRange((byte)'0', (byte)'9') < 0;

    private bool WalkRangeDecimalStrings(RubyString start, RubyString? end, bool excludesEnd, Func<RubyString, bool> visit)
    {
        var width = start.ByteSize;
        var current = ParseStringInteger(start, 10);
        var last = end is null ? default : ParseStringInteger(end, 10);
        if (current.IsSmallInteger && (end is null || last.IsSmallInteger))
        {
            const long firstBignum = 1L << 62;
            var limit = end is null ? firstBignum : last.SmallInteger + (excludesEnd ? 0 : 1);
            for (var value = current.SmallInteger; value < limit; value++)
                if (visit(FormatRangeDecimal(value, width)))
                    return true;
            if (end is not null)
                return false;
            current = RubyValue.FromInteger(limit, integerClass);
        }

        var comparison = excludesEnd ? "<" : "<=";
        // The native wide-decimal branch tests the returned VALUE as a C
        // condition, so only false (VALUE zero) terminates the finite walk.
        while (end is null || InvokeEnumerableProtocol(current, comparison, [last], null).Reference != rubyFalse)
        {
            if (visit(FormatRangeDecimal(RangeDecimalInteger(current), width)))
                return true;
            current = InvokeEnumerableProtocol(current, "succ", [], null);
        }
        return false;
    }

    private BigInteger RangeDecimalInteger(RubyValue value)
    {
        if (value.IsInteger)
            return value.Integer;
        if (value.Reference is RubyFloat number)
        {
            if (!double.IsFinite(number.Value))
                throw new RubyRaisedException(new RubyException(floatDomainErrorClass,
                    double.IsNaN(number.Value) ? "NaN" : number.Value < 0 ? "-Infinity" : "Infinity"), -1);
            return new BigInteger(number.Value);
        }
        if (value.Reference is RubyString text)
            return ParseRangeDecimalContinuation(text);
        if (value.Reference == nil)
            throw ClassTypeError(-1, "can't convert nil into Integer");

        // sprintf's Integer conversion protects the optional to_int probe.
        RubyValue converted;
        try { converted = CheckNativeProtocol(value, "to_int", [], refreshDirectLookup: true); }
        catch (RubyRaisedException) { converted = default; }
        if (converted.IsInteger)
            return converted.Integer;
        if (CheckRangeStringStart(value) is { } stringValue)
            return ParseRangeDecimalContinuation(stringValue);
        converted = CheckNativeProtocol(value, "to_i", [], refreshDirectLookup: true);
        if (converted.IsInteger)
            return converted.Integer;
        var type = value.GetClass(integerClass).Name;
        if (converted.IsUnset)
        {
            var name = value.Reference == rubyTrue ? "true" : value.Reference == rubyFalse ? "false" : type;
            throw ClassTypeError(-1, $"can't convert {name} into Integer");
        }
        throw ClassTypeError(-1,
            $"can't convert {type} to Integer ({type}#to_i gives {converted.GetClass(integerClass).Name})");
    }

    private BigInteger ParseRangeDecimalContinuation(RubyString text)
    {
        var bytes = text.Bytes;
        while (!bytes.IsEmpty && FloatAsciiSpace(bytes[0])) bytes = bytes[1..];
        while (!bytes.IsEmpty && FloatAsciiSpace(bytes[^1])) bytes = bytes[..^1];
        if (!bytes.IsEmpty && bytes[0] is (byte)'+' or (byte)'-') bytes = bytes[1..];
        var radix = 10;
        if (bytes.Length > 1 && bytes[0] == '0')
        {
            var prefix = (bytes[1] | 0x20) switch { 'b' => 2, 'o' => 8, 'd' => 10, 'x' => 16, _ => 0 };
            radix = prefix == 0 ? 8 : prefix;
            if (prefix != 0) bytes = bytes[2..];
        }
        var expectDigit = true;
        foreach (var value in bytes)
        {
            var digit = IntegerAsciiDigit(value);
            if (digit >= 0 && digit < radix)
                expectDigit = false;
            else if (value == '_' && !expectDigit)
                expectDigit = true;
            else
                throw InvalidInteger();
        }
        if (expectDigit)
            throw InvalidInteger();
        return ParseStringInteger(text, 0).Integer;

        RubyRaisedException InvalidInteger() => ArgumentError($"invalid value for Integer(): {RubyStringFormatter.Quote(text)}");
    }

    private RubyString FormatRangeDecimal(BigInteger value, int width)
    {
        var digits = BigInteger.Abs(value).ToString(CultureInfo.InvariantCulture).PadLeft(width, '0');
        return new RubyString(stringClass, usAsciiEncoding, value.Sign < 0 ? "-" + digits : digits);
    }

    private RubySymbol InternDynamicSymbol(RubyString text)
    {
        if (!text.ValidEncoding)
            throw new RubyRaisedException(new RubyException(encodingErrorClass,
                $"invalid symbol in encoding {text.Encoding.Name} :{RubyStringFormatter.Quote(text)}"), -1);
        if (text.Encoding.Kind == RubyEncodingKind.Utf8 || RubyString.IsAscii(text.Bytes))
            return InternDynamicSymbol(text.Value);

        // Share the intern table for encoded names from Ruby protocol sends.
        var key = "\uD800inject:" + ((int)text.Encoding.Kind) + ":" + Convert.ToHexString(text.Bytes);
        if (!injectEncodedSymbols.TryGetValue(key, out var symbol))
        {
            symbol = new RubySymbol(symbolClass, key) { EncodedName = text.Snapshot(frozen: true, copyBorrowed: true) };
            injectEncodedSymbols.Add(key, symbol);
        }
        return symbol;
    }
}
