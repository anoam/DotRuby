using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringToRational(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        return ParseStringRational((RubyString)receiver.Reference!, block, strict: false, raise: true);
    }

    private RubyValue ParseStringRational(RubyString text, RubyBlock? block, bool strict, bool raise)
    {
        var bytes = text.Bytes;
        var p = 0;
        while (FloatAsciiSpace(At(bytes, p))) p++;
        var negative = At(bytes, p) == '-';
        if (At(bytes, p) is (byte)'+' or (byte)'-') p++;

        BigInteger? denominator = BigInteger.One;
        if (!ReadRationalNumber(bytes, ref p, out var numerator, out var scale))
        {
            if (strict) return Invalid();
            numerator = BigInteger.Zero;
        }
        else if (At(bytes, p) == '/')
        {
            p++;
            if (!ReadRationalNumber(bytes, ref p, out denominator, out var divisorScale))
            {
                if (strict) return Invalid();
                denominator = BigInteger.One;
            }
            else if (denominator == BigInteger.Zero)
            {
                if (!raise) return nil;
                throw ZeroDivisionError(block);
            }
            else
                scale -= divisorScale;
        }

        // A parsed zero divisor wins over trailing junk, but junk wins over scale overflow.
        if (strict)
        {
            while (FloatAsciiSpace(At(bytes, p))) p++;
            if (p != bytes.Length) return Invalid();
        }

        // parse_rat combines the scales before testing the signed Fixnum range.
        // Only a power attempted inside that range can invoke Warning.warn.
        if (!scale.IsZero)
        {
            if (!RubyValue.TryCreateSmallInteger(scale, out var smallScale))
                return ScaleOverflow();
            var power = PositiveIntegerPower(10, Math.Abs(smallScale.SmallInteger), skipBigResult: numerator == BigInteger.Zero);
            if (power.Reference is RubyFloat)
                return ScaleOverflow();
            if (!power.IsUnset)
            {
                if (scale.Sign < 0) numerator *= power.Integer;
                else denominator *= power.Integer;
            }
        }
        if (numerator is null || denominator is null)
            return Infinity();
        return CreateRational(RubyValue.FromInteger(negative ? -numerator.Value : numerator.Value, integerClass),
            RubyValue.FromInteger(denominator.Value, integerClass), block);

        RubyValue Invalid()
        {
            if (!raise) return nil;
            var message = InspectDiagnostic("invalid value for convert(): ", InspectValue(text));
            throw new RubyRaisedException(CreateException(argumentErrorClass, [message], block), -1);
        }

        RubyValue ScaleOverflow() => scale.Sign > 0
            ? new RubyFloat(floatClass, negative ? -0.0 : 0.0)
            : Infinity();

        RubyValue Infinity() => !raise
            ? nil
            : throw CreateBinaryMessageError(floatDomainErrorClass, "Infinity", block);
    }

    // read_num consumes an unsigned decimal. A missing number returns false.
    // A null coefficient means that the intermediate decimal power overflowed.
    private bool ReadRationalNumber(ReadOnlySpan<byte> bytes, ref int p, out BigInteger? coefficient,
        out BigInteger scale)
    {
        scale = BigInteger.Zero;
        var digits = ReadRationalDigits(bytes, ref p, out var whole);
        coefficient = whole;
        if (At(bytes, p) == '.')
        {
            p++;
            var count = ReadRationalDigits(bytes, ref p, out var fraction);
            // Even a bare dot succeeds, leaving a following slash for parse_rat.
            if (count == 0) return true;
            scale = count;
            var power = PositiveIntegerPower(10, count, skipBigResult: whole.IsZero);
            coefficient = whole.IsZero ? fraction
                : power.Reference is RubyFloat ? null : whole * power.Integer + fraction;
        }
        else if (digits == 0) return false;

        if (p + 1 < bytes.Length && bytes[p] is (byte)'e' or (byte)'E')
        {
            p++;
            var negative = bytes[p] == '-';
            if (bytes[p] is (byte)'+' or (byte)'-') p++;
            ReadRationalDigits(bytes, ref p, out var exponent);
            scale += negative ? exponent : -exponent;
        }
        return true;
    }

    private static int ReadRationalDigits(ReadOnlySpan<byte> bytes, ref int p, out BigInteger value)
    {
        var count = 0;
        value = BigInteger.Zero;
        // rb_int_parse_cstr squeezes leading zeros separately. It can consume
        // their final underscore before punctuation, as in "0_.5" or "1.0_/2".
        while (At(bytes, p) == '0')
        {
            count++;
            p++;
            if (At(bytes, p) == '_' && At(bytes, p + 1) != 0 && !FloatAsciiSpace(bytes[p + 1])) p++;
        }

        uint chunk = 0, factor = 1;
        while (FloatAsciiDigit(At(bytes, p)))
        {
            count++;
            chunk = chunk * 10 + (uint)(bytes[p++] - '0');
            factor *= 10;
            if (factor == 1_000_000_000)
            {
                value = value * factor + chunk;
                chunk = 0;
                factor = 1;
            }
            if (At(bytes, p) == '_' && FloatAsciiDigit(At(bytes, p + 1))) p++;
        }
        if (factor != 1) value = value * factor + chunk;
        return count;
    }
}
