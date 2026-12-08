using System.Numerics;
using System.Runtime.CompilerServices;
using DotRuby.Core;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue IntegerDigits(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        if (NumericIsNegative(receiver))
            throw CreateBinaryMessageError(mathDomainErrorClass, "out of domain", block);
        if (arguments.Length > 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 0..1)", block);

        var radix = arguments.IsEmpty ? RubyValue.FromInteger(10, integerClass) : DigitsRadix(arguments[0], block);
        // rb_int_digits_bigbase normalizes boxed radix values before its Fixnum checks.
        // A public optimizer may supply a boxed IntegerLiteral even for a small value.
        var wasBoxed = !radix.IsSmallInteger;
        if (wasBoxed && RubyValue.TryCreateSmallInteger(radix.Integer, out var small))
            radix = small;
        if (radix.IsSmallInteger ? radix.SmallInteger < 2 : radix.Integer.Sign < 0)
        {
            var message = radix.IsSmallInteger && (radix.SmallInteger >= 0 || wasBoxed)
                ? $"invalid radix {radix.SmallInteger}" : "negative radix";
            throw CreateBinaryMessageError(argumentErrorClass, message, block);
        }

        if (receiver.IsSmallInteger)
        {
            if (!radix.IsSmallInteger || receiver.SmallInteger == 0)
                return new RubyArray(arrayClass, [receiver]);
            var digits = new RubyArray(arrayClass, []);
            for (var n = receiver.SmallInteger; n > 0; n /= radix.SmallInteger)
                digits.Append(RubyValue.FromInteger(n % radix.SmallInteger, integerClass));
            return digits;
        }

        var number = receiver.Integer;
        var divisor = radix.Integer;
        if (number.GetBitLength() / divisor.GetBitLength() < 50)
        {
            var digits = new RubyArray(arrayClass, []);
            while (!receiver.IsSmallInteger || receiver.SmallInteger > 0)
            {
                var (quotient, remainder) = DigitsDivMod(receiver, divisor);
                digits.Append(remainder);
                receiver = quotient;
            }
            return digits;
        }

        // Split blocks of 2^k digits in place. Interior zero blocks must keep their width.
        var powers = new Stack<BigInteger>();
        for (var power = divisor; power <= number; power *= power)
            powers.Push(power);
        var result = new RubyArray(arrayClass, [receiver]);
        while (powers.TryPop(out var splitBase))
        {
            var last = result.Count - 1;
            for (var index = last; index >= 0; index--)
            {
                var (quotient, remainder) = DigitsDivMod(result[index], splitBase);
                if (index != last || !quotient.IsSmallInteger || quotient.SmallInteger != 0)
                    result.Store(checked(2 * index + 1), quotient, nil);
                result.Store(checked(2 * index), remainder, nil);
            }
        }
        return result;
    }

    private (RubyValue Quotient, RubyValue Remainder) DigitsDivMod(RubyValue value, BigInteger radix)
    {
        var dividend = value.Integer;
        if (dividend.Sign >= 0 && dividend < radix)
        {
            if (RubyValue.TryCreateSmallInteger(dividend, out var packed))
                return (RubyValue.FromInteger(0, integerClass), packed);

            // bigdivrem reuses x only when its magnitude is visibly smaller from
            // the 32-bit limb count or highest limb. Equal high limbs allocate a remainder.
            var highLimb = (dividend.GetBitLength() - 1) / 32;
            var reuse = (radix.GetBitLength() - 1) / 32 > highLimb ||
                (dividend ^ radix).GetBitLength() > highLimb * 32;
            return (RubyValue.FromInteger(0, integerClass), reuse ? value : RubyValue.FromInteger(dividend, integerClass));
        }
        var (quotient, remainder) = IntegerMath.DivMod(dividend, radix);
        return (RubyValue.FromInteger(quotient, integerClass), RubyValue.FromInteger(remainder, integerClass));
    }

    private RubyValue DigitsRadix(RubyValue argument, RubyBlock? block)
    {
        if (argument.IsInteger)
            return argument;
        var converted = CheckNativeProtocol(argument, "to_int", [], refreshDirectLookup: true, initializeArityError: true);
        if (converted.IsInteger)
            return converted;

        var type = argument.GetClass(integerClass);
        RubyString message;
        if (converted.IsUnset)
        {
            var name = argument.Reference == nil ? "nil" : argument.Reference == rubyTrue ? "true" :
                argument.Reference == rubyFalse ? "false" : null;
            if (name is not null)
                throw CreateBinaryMessageError(typeErrorClass, $"no implicit conversion of {name} into Integer", block);
            message = InspectDiagnostic("no implicit conversion of ", ObjectAsString(type), " into Integer");
        }
        else
        {
            message = InspectDiagnostic("can't convert ", ObjectAsString(type), " to Integer (");
            AppendBufferString(message, ObjectAsString(type));
            AppendBytes(message, "#to_int gives "u8, message.Encoding);
            AppendBufferString(message, ObjectAsString(converted.GetClass(integerClass)));
            AppendBytes(message, ")"u8, message.Encoding);
        }
        throw new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
    }

    private RubyValue FloatToInteger(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        var number = ((RubyFloat)receiver.Reference!).Value;
        if (!double.IsFinite(number))
            throw CreateBinaryMessageError(floatDomainErrorClass, RubyFloatClass.Format(number), block);
        return RubyValue.FromInteger(new BigInteger(number), integerClass);
    }

    private RubyValue NumericToInteger(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        return InvokeNumericUnaryMethod(receiver, "to_int", "to_i", block);
    }
}
