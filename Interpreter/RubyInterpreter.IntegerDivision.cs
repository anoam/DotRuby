using System.Numerics;
using DotRuby.Core;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue IntegerDiv(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (other.IsInteger)
        {
            var divisor = other.Integer;
            if (divisor.IsZero)
                throw ZeroDivisionError(block);
            return RubyValue.FromInteger(IntegerMath.DivMod(receiver.Integer, divisor).Quotient, integerClass);
        }
        if (other.Reference is RubyFloat floating)
        {
            if (floating.Value == 0.0)
                throw ZeroDivisionError(block);
            var quotient = IntegerToDouble(receiver) / floating.Value;
            // CRuby 3.3.14 fix_divide floors, while rb_big_idiv calls rb_dbl2big
            // even for a boxed integer whose value fits in a Fixnum.
            return IntegerFromFloat(receiver.IsSmallInteger ? Math.Floor(quotient) : quotient, block);
        }
        return CoerceBinaryArithmetic(receiver, other, "div", block);
    }

    private RubyValue IntegerCeilDiv(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        CheckNumericComparisonStack();
        // numeric.rb: -div(0 - other). Only div has an implicit receiver.
        var divisor = Send(RubyValue.FromInteger(0, integerClass), "-", arguments);
        var quotient = Send(receiver, "div", [divisor], allowsPrivate: true);
        return Send(quotient, "-@", []);

        RubyValue Send(RubyValue target, string name, ReadOnlySpan<RubyValue> operands, bool allowsPrivate = false) =>
            InvokeRangeMethod(target, name, operands, null, null, null, null, initializeArityError: true,
                allowsPrivate: allowsPrivate);
    }

    private RubyMethod NumericDivModMethod(bool withQuotient) => new(false, (receiver, arguments, block) =>
        NumericDivMod(receiver, BinaryNumericOperand(arguments, block), block, withQuotient)) { Arity = 1 };

    private RubyValue NumericDivMod(RubyValue receiver, RubyValue other, RubyBlock? block, bool withQuotient)
    {
        if (receiver.IsInteger && other.IsInteger)
        {
            var (quotient, remainder) = IntegerDivMod(receiver, other.Integer, block);
            return withQuotient ? new RubyArray(arrayClass, [quotient, remainder]) : remainder;
        }
        if (receiver.IsSmallInteger && other.Reference is RubyFloat divisor)
            return FloatModulo(receiver.SmallInteger, divisor.Value, block, withQuotient);
        if (receiver.Reference is RubyFloat dividend)
        {
            if (other.IsInteger)
                return FloatModulo(dividend.Value, IntegerToDouble(other), block, withQuotient);
            if (other.Reference is RubyFloat floating)
                return FloatModulo(dividend.Value, floating.Value, block, withQuotient);
        }

        // Boxed Integers also coerce Float divisors. Both modulo names send %.
        return CoerceBinaryArithmetic(receiver, other, withQuotient ? "divmod" : "%", block);
    }

    private RubyValue IntegerRemainder(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (!other.IsInteger)
            return receiver.IsSmallInteger
                ? NumericRemainder(receiver, other, block)
                : CoerceBinaryArithmetic(receiver, other, "remainder", block);

        var divisor = other.Integer;
        if (divisor.IsZero)
            throw ZeroDivisionError(block);
        // BigInteger % already uses the dividend's sign, as in bigdivrem.
        return IntegerRemainderValue(receiver, divisor, receiver.Integer % divisor);
    }

    private readonly HashSet<EqualityPair> remainderPairs = [];

    private RubyValue NumericRemainder(RubyValue left, RubyValue right, RubyBlock? block)
    {
        CheckNumericComparisonStack();
        if (!IsAncestor(right.GetClass(integerClass), integerClass.Superclass!))
            (left, right) = NumericCoercionPair(left, right, block);

        // num_funcall1 guards only the % send on the post-coercion pair.
        var pair = new EqualityPair(left, right);
        if (!remainderPairs.Add(pair))
        {
            var message = InspectDiagnostic("", NumericRecursionOperand(left, block), "%");
            AppendBufferString(message, NumericRecursionOperand(right, block));
            throw NumericRecursionError(message, "%", block);
        }
        RubyValue result;
        try { result = InvokeRangeMethod(left, "%", [right], null, null, null, null, initializeArityError: true); }
        finally { remainderPairs.Remove(pair); }

        if (NativeEqual(result, RubyValue.FromInteger(0, integerClass)))
            return result;
        // These comparisons are observable and short-circuit in this order.
        if ((NumericIsNegative(left) && Positive(right)) || (Positive(left) && NumericIsNegative(right)))
        {
            if (right.Reference is RubyFloat divisor && double.IsInfinity(divisor.Value))
                return left;
            return InvokeRangeMethod(result, "-", [right], null, null, null, null, initializeArityError: true);
        }
        return result;

        bool Positive(RubyValue value) => IsTruthy(NumericPositive(value, [], null));
    }

    private (RubyValue Quotient, RubyValue Remainder) IntegerDivMod(RubyValue receiver, BigInteger divisor,
        RubyBlock? block = null)
    {
        if (divisor.IsZero)
            throw ZeroDivisionError(block);
        var (quotient, remainder) = IntegerMath.DivMod(receiver.Integer, divisor);
        return (RubyValue.FromInteger(quotient, integerClass), IntegerRemainderValue(receiver, divisor, remainder));
    }

    private RubyValue IntegerRemainderValue(RubyValue receiver, BigInteger divisor, BigInteger remainder)
    {
        if (RubyValue.TryCreateSmallInteger(remainder, out var packed))
            return packed;
        if (remainder == receiver.Integer)
        {
            // bigdivrem reuses x only when its magnitude is visibly smaller from
            // the 32-bit limb count or highest limb. Equal high limbs allocate a remainder.
            var x = BigInteger.Abs(remainder);
            var y = BigInteger.Abs(divisor);
            var highLimb = (x.GetBitLength() - 1) / 32;
            if ((y.GetBitLength() - 1) / 32 > highLimb || (x ^ y).GetBitLength() > highLimb * 32)
                return receiver;
        }
        return new RubyInteger(integerClass, remainder);
    }

    private RubyValue FloatModulo(double dividend, double divisor, RubyBlock? block, bool withQuotient)
    {
        if (divisor == 0.0)
            throw ZeroDivisionError(block);
        // Like flodivmod, use fmod semantics and test the product, including
        // underflow to signed zero. An exact multiple keeps the dividend's zero sign.
        var remainder = double.IsNaN(divisor) ? divisor : dividend % divisor;
        var adjust = divisor * remainder < 0.0;
        var result = new RubyFloat(floatClass, adjust ? remainder + divisor : remainder);
        if (!withQuotient)
            return result;

        // flodivmod rounds using the unadjusted remainder, then corrects both signs.
        // Infinite dividends keep their sign for FloatDomainError with finite divisors.
        var quotient = double.IsInfinity(dividend) && double.IsFinite(divisor)
            ? dividend
            : Math.Round((dividend - remainder) / divisor, MidpointRounding.AwayFromZero);
        if (adjust)
            quotient -= 1.0;
        return new RubyArray(arrayClass, [IntegerFromFloat(quotient, block), result]);
    }

    private RubyRaisedException ZeroDivisionError(RubyBlock? block) =>
        CreateBinaryMessageError(zeroDivisionErrorClass, "divided by 0", block);
}
