using System.Numerics;
using System.Runtime.CompilerServices;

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

        var radix = arguments.IsEmpty ? RubyValue.FromInteger(10, integerClass) : StrictToInteger(arguments[0], block);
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
                var (quotient, remainder) = IntegerDivMod(receiver, divisor);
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
                var (quotient, remainder) = IntegerDivMod(result[index], splitBase);
                if (index != last || !quotient.IsSmallInteger || quotient.SmallInteger != 0)
                    result.Store(checked(2 * index + 1), quotient, nil);
                result.Store(checked(2 * index), remainder, nil);
            }
        }
        return result;
    }

    private RubyValue FloatToInteger(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        return IntegerFromFloat(((RubyFloat)receiver.Reference!).Value, block);
    }

    private RubyValue IntegerFromFloat(double number, RubyBlock? block)
    {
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
