using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue FloatRationalize(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 0..1)", block);

        // MRI tests d < 0, preserving -0.0 for the offset calls and decoding
        // -Infinity as +Infinity. It negates only the final reduced numerator.
        var number = (RubyFloat)receiver.Reference!;
        var negative = number.Value < 0;
        var magnitude = negative ? new RubyFloat(floatClass, -number.Value) : number;
        var result = RationalizeFloatMagnitude(magnitude, arguments, block);
        return negative ? new RubyRational(rationalClass,
            RubyValue.FromInteger(-result.Numerator.Integer, integerClass), result.Denominator) : result;
    }

    private RubyRational RationalizeFloatMagnitude(RubyFloat number, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.IsEmpty)
        {
            var (significand, exponent) = DecodeFloat(number.Value, block);
            if (exponent >= 0) // Includes zero.
                return new RubyRational(rationalClass, RubyValue.FromInteger(significand << exponent, integerClass),
                    RubyValue.FromInteger(1, integerClass));

            // With a normalized 53-bit significand, even subnormals have exact
            // half-step bounds (2*f +/- 1) / 2**(1-n) in rb_flt_rationalize.
            var denominator = RubyValue.FromInteger(BigInteger.One << (1 - exponent), integerClass);
            RubyRational Bound(int offset) =>
                CreateRational(RubyValue.FromInteger(2 * significand + offset, integerClass), denominator, block);
            return RationalizeInterval(Bound(-1), Bound(1), negative: false, block);
        }

        var epsilon = RationalizeTolerance(arguments[0]);
        // f_sub and f_add skip only tagged Integer zero. Floating-point offsets
        // retain Ruby method lookup and may round both endpoints to one value.
        if (epsilon.IsSmallInteger && epsilon.SmallInteger == 0)
            return FloatToRational(number.Value, block);
        var lower = InvokeRangeMethod(number, "-", [epsilon], null, null, null, null, initializeArityError: true);
        var upper = InvokeRangeMethod(number, "+", [epsilon], null, null, null, null, initializeArityError: true);
        var equal = lower.IsInteger ? IsTruthy(NumericEquals(lower, [upper], caseEquality: false))
            : NativeEqual(lower, upper);
        return equal ? FloatToRational(number.Value, block) : RationalizeInterval(lower, upper, negative: false, block);
    }

    private RubyValue RationalRationalize(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.IsEmpty)
            return receiver;
        if (arguments.Length > 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 0..1)", block);

        var epsilon = RationalizeTolerance(arguments[0]);
        if (epsilon.IsSmallInteger && epsilon.SmallInteger == 0)
            return receiver;

        // nurat_rationalize offsets the positive magnitude internally. Only later
        // continued fraction steps dispatch Ruby subtraction on the endpoints.
        var value = (RubyRational)receiver.Reference!;
        var negative = value.Sign < 0;
        if (negative)
            value = CreateRational(RubyInteger.AbsoluteValue(integerClass, value.Numerator), value.Denominator, block);
        var lower = OffsetRational(value, epsilon, subtract: true, block);
        var upper = OffsetRational(value, epsilon, subtract: false, block);
        return NativeEqual(lower, upper) ? receiver : RationalizeInterval(lower, upper, negative, block);
    }

    private RubyValue RationalizeTolerance(RubyValue value)
    {
        CheckNumericComparisonStack();
        return value.IsInteger ? RubyInteger.AbsoluteValue(integerClass, value)
            : InvokeRangeMethod(value, "abs", [], null, null, null, null, initializeArityError: true);
    }

    // Bruno Haible's CLISP continued fraction algorithm, as explained in CRuby
    // rational.c:1622-1708. If ceil(a) < b, that integer ends the expansion.
    // Otherwise extract k = ceil(a)-1 and solve the interval in reverse order
    // [1/(b-k), 1/(a-k)]. Consecutive convergents have determinant +/-1.
    private RubyRational RationalizeInterval(RubyValue lower, RubyValue upper, bool negative, RubyBlock? block)
    {
        var zero = RubyValue.FromInteger(0, integerClass);
        var one = RubyValue.FromInteger(1, integerClass);
        var (p0, p1) = (zero, one);
        var (q0, q1) = (one, zero);

        // Two Euclidean steps at least halve the remaining exact denominator.
        // Allow extra steps for rounded binary64 bounds and stateful callbacks,
        // but bound a nonconvergent expansion even if a Ruby override cycles.
        static long Bits(RubyValue x) => x.Reference is RubyRational r ? r.Denominator.Integer.GetBitLength() : 0;
        var remaining = 4096 + 2 * Math.Max(Bits(lower), Bits(upper));
        while (remaining-- > 0)
        {
            var ceiling = lower.IsInteger ? lower : lower.Reference is RubyFloat number
                ? IntegerFromFloat(Math.Ceiling(number.Value), block)
                : InvokeRangeMethod(lower, "ceil", [], null, null, null, null, initializeArityError: true);
            var order = ceiling.IsInteger ? StringProtocolNumericCompare(ceiling, upper) : nil;
            var last = order.IsInteger ? order.Integer.Sign < 0
                : IsTruthy(InvokeComparisonMethod(ceiling, "<", upper));
            var coefficient = last ? ceiling : Subtract(ceiling, one);
            if (!coefficient.IsInteger)
                throw CreateBinaryMessageError(typeErrorClass, "not an integer", block);
            (p0, p1) = (p1, Advance(coefficient, p1, p0));
            (q0, q1) = (q1, Advance(coefficient, q1, q0));
            if (last)
            {
                if (!negative) return CreateRational(p1, q1, block);
                // MRI changes the sign in place, retaining the denominator.
                // Normalize or reject an invalid denominator from a Ruby override.
                var numerator = RubyValue.FromInteger(-p1.Integer, integerClass);
                return q1.Integer.Sign > 0 ? new RubyRational(rationalClass, numerator, q1)
                    : CreateRational(numerator, q1, block);
            }

            var nextLower = Reciprocal(upper, coefficient);
            upper = Reciprocal(lower, coefficient);
            lower = nextLower;
        }
        throw CreateBinaryMessageError(rangeErrorClass, "rationalize did not converge", block);

        RubyValue Advance(RubyValue k, RubyValue current, RubyValue previous)
        {
            // f_mul and f_add preserve a heap Integer supplied by a custom ceil
            // when the recurrence multiplies by one and adds zero.
            if (IsZero(k) || IsZero(current)) return previous;
            var product = IsTaggedOne(current) ? k : IsTaggedOne(k) ? current
                : RubyValue.FromInteger(k.Integer * current.Integer, integerClass);
            return IsZero(previous) ? product : RubyValue.FromInteger(product.Integer + previous.Integer, integerClass);
        }

        static bool IsZero(RubyValue value) => value.IsSmallInteger && value.SmallInteger == 0;

        RubyValue Subtract(RubyValue x, RubyValue y) => IsZero(y) ? x
            : InvokeRangeMethod(x, "-", [y], null, null, null, null, initializeArityError: true);

        RubyValue Reciprocal(RubyValue endpoint, RubyValue offset)
        {
            // f_sub skips tagged zero. f_quo(1, x) calls rb_int_div directly.
            var divisor = Subtract(endpoint, offset);
            if (divisor.Reference is RubyFloat f)
                return new RubyFloat(floatClass, 1.0 / f.Value);
            return divisor.IsInteger ? IntegerDiv(one, [divisor], block) : CoerceDivision(one, divisor, block);
        }
    }
}
