using System.Numerics;
using System.Runtime.CompilerServices;
using DotRuby.Core;

namespace DotRuby.Interpreter;

internal sealed class RubyRational(RubyClass type, RubyValue numerator, RubyValue denominator) : RubyObject(type)
{
    internal RubyValue Numerator { get; } = numerator;
    internal RubyValue Denominator { get; } = denominator;
    internal int Sign => Numerator.IsSmallInteger ? Math.Sign(Numerator.SmallInteger) : Numerator.Integer.Sign;

    internal double ToDouble() => RubyFloat.ReducedIntegerQuotient(Numerator, Denominator);

    internal bool HasSameComponents(RubyRational other) =>
        RubyInteger.Compare(Numerator, other.Numerator) == 0 &&
        RubyInteger.Compare(Denominator, other.Denominator) == 0;

    // MRI rb_rational_hash uses any_hash on each stored Integer. Integer.sqrt
    // can leave a heap Integer in the tagged range, with a different hash.
    internal int HashKey() => HashCode.Combine(
        Numerator.IsSmallInteger, Numerator.Integer, Denominator.IsSmallInteger, Denominator.Integer);
}

public sealed partial class RubyInterpreter
{
    private readonly HashSet<RubyRational> hashingRationals = [];
    private readonly CatchScope rationalHashCatch = new(default, null);

    // rb_eql for two Rational objects has only the identity shortcut.
    private bool RationalKeysEqual(RubyValue query, RubyValue stored) =>
        query.HasSameIdentity(stored) || IsTruthy(InvokeComparisonMethod(query, "eql?", stored));

    private ulong RationalKeyHash(RubyValue key)
    {
        // obj_any_hash protects the call to #hash up to the outermost
        // recursive entry. Conversion happens after the guard is released.
        var rational = (RubyRational)key.Reference!;
        var outermost = hashingRationals.Count == 0;
        if (!hashingRationals.Add(rational))
            throw new ThrowExit(rationalHashCatch, nil);
        RubyValue result;
        try { result = InvokeRangeMethod(key, "hash", [], null, null, null, null, initializeArityError: true); }
        catch (ThrowExit exit) when (outermost && ReferenceEquals(exit.Target, rationalHashCatch))
        {
            result = RubyValue.FromInteger(0, integerClass);
        }
        finally { hashingRationals.Remove(rational); }

        // CRuby 3.3.14 x86-64 packs a Bignum's magnitude, then restores
        // its sign with FIXNUM_MIN. any_hash also maps zero to FIXNUM_MIN.
        const long minimum = -(1L << 62);
        var code = StrictToInteger(result, null);
        long hash;
        if (code.IsSmallInteger)
            hash = code.SmallInteger;
        else
        {
            var number = code.Integer;
            hash = (long)(BigInteger.Abs(number) & ~minimum);
            if (number.Sign < 0)
                hash |= minimum;
        }
        return unchecked((ulong)(hash == 0 ? minimum : hash));
    }

    private void InitializeRational(RubyModule kernel, RubyClass kernelSingleton)
    {
        var factory = new RubyMethod(true, KernelRational, preserveKeywords: true) { Arity = -1 };
        kernel.DefineMethod("Rational", factory);
        kernelSingleton.DefineMethod("Rational", factory.WithVisibility(false));
        var singleton = GetSingletonClass(rationalClass, offset: -1);
        singleton.UndefineMethod("new");
        singleton.UndefineMethod("allocate");

        DefineIntegralConversions(nil.Class, _ => IntegerFraction(RubyValue.FromInteger(0, integerClass)));
        DefineIntegralConversions(integerClass, IntegerFraction);
        floatClass.DefineMethod("to_r", new RubyMethod(false, (receiver, arguments, block) => arguments.IsEmpty
            ? FloatToRational(((RubyFloat)receiver.Reference!).Value, block)
            : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
        floatClass.DefineMethod("rationalize", new RubyMethod(false, FloatRationalize) { Arity = -1 });
        floatClass.DefineMethod("numerator", FloatFractionPart(numerator: true));
        floatClass.DefineMethod("denominator", FloatFractionPart(numerator: false));
        rationalClass.DefineMethod("numerator", Reader(r => r.Numerator));
        rationalClass.DefineMethod("denominator", Reader(r => r.Denominator));
        rationalClass.DefineMethod("hash", Reader(r => RubyValue.FromInteger(r.HashKey(), integerClass)));
        rationalClass.DefineMethod("positive?", Reader(r => Boolean(r.Sign > 0)));
        rationalClass.DefineMethod("negative?", Reader(r => Boolean(r.Sign < 0)));
        // The fraction stays reduced. Reusing the denominator preserves its object identity.
        var absoluteValue = Reader(r => r.Sign < 0
            ? new RubyRational(rationalClass, RubyInteger.AbsoluteValue(integerClass, r.Numerator), r.Denominator)
            : r);
        rationalClass.DefineMethod("abs", absoluteValue);
        rationalClass.DefineMethod("magnitude", absoluteValue);
        rationalClass.DefineMethod("to_f", Reader(r => new RubyFloat(floatClass, r.ToDouble())));
        rationalClass.DefineMethod("to_r", Reader(r => r));
        rationalClass.DefineMethod("rationalize", new RubyMethod(false, RationalRationalize) { Arity = -1 });
        rationalClass.DefineMethod("coerce", new RubyMethod(false, RationalCoerce) { Arity = 1 });
        rationalClass.DefineMethod("==", new RubyMethod(false, RationalEquals) { Arity = 1 });
        rationalClass.DefineMethod("<=>", new RubyMethod(false, RationalCompare) { Arity = 1 });
        rationalClass.DefineMethod("-@", Reader(r =>
            CreateRational(RubyValue.FromInteger(-r.Numerator.Integer, integerClass), r.Denominator, block: null)));
        rationalClass.DefineMethod("+", RationalAddSubtract(subtract: false));
        rationalClass.DefineMethod("-", RationalAddSubtract(subtract: true));
        rationalClass.DefineMethod("*", new RubyMethod(false, RationalMultiply) { Arity = 1 });
        rationalClass.DefineMethod("**", new RubyMethod(false, RationalPower) { Arity = 1 });
        var divide = new RubyMethod(false, RationalDivide) { Arity = 1 };
        rationalClass.DefineMethod("/", divide);
        rationalClass.DefineMethod("quo", divide);
        rationalClass.DefineMethod("fdiv", new RubyMethod(false, RationalFdiv) { Arity = 1 });
        rationalClass.DefineMethod("floor", RationalRounding((n, d) => IntegerMath.DivMod(n, d).Quotient));
        rationalClass.DefineMethod("ceil", RationalRounding((n, d) => -IntegerMath.DivMod(-n, d).Quotient));
        rationalClass.DefineMethod("truncate", RationalRounding(Truncate));
        rationalClass.DefineMethod("round", RationalRounding());
        rationalClass.DefineMethod("to_i", Reader(r =>
            RubyValue.FromInteger(Truncate(r.Numerator.Integer, r.Denominator.Integer), integerClass)));
        rationalClass.DefineMethod("to_s", Reader(r => FormatRational(r, inspect: false)));
        rationalClass.DefineMethod("inspect", Reader(r => FormatRational(r, inspect: true)));

        static BigInteger Truncate(BigInteger numerator, BigInteger denominator) => numerator / denominator;

        RubyRational IntegerFraction(RubyValue numerator) =>
            new(rationalClass, numerator, RubyValue.FromInteger(1, integerClass));

        void DefineIntegralConversions(RubyClass type, Func<RubyValue, RubyRational> convert)
        {
            type.DefineMethod("to_r", new RubyMethod(false, (receiver, arguments, block) => arguments.IsEmpty
                ? convert(receiver)
                : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 });
            type.DefineMethod("rationalize", new RubyMethod(false, (receiver, arguments, block) => arguments.Length <= 1
                ? convert(receiver)
                : throw CreateBinaryMessageError(argumentErrorClass,
                    $"wrong number of arguments (given {arguments.Length}, expected 0..1)", block)) { Arity = -1 });
        }

        RubyMethod FloatFractionPart(bool numerator) => new(false, (receiver, arguments, block) =>
        {
            if (!arguments.IsEmpty)
                throw ZeroArgumentError(arguments.Length, block);
            var value = ((RubyFloat)receiver.Reference!).Value;
            if (!double.IsFinite(value))
                return numerator ? receiver : RubyValue.FromInteger(1, integerClass);

            var fraction = FloatToRational(value, block);
            return numerator ? fraction.Numerator : fraction.Denominator;
        }) { Arity = 0 };

        RubyMethod Reader(Func<RubyRational, RubyValue> read) =>
            new(false, (receiver, arguments, block) => arguments.IsEmpty
                ? read((RubyRational)receiver.Reference!)
                : throw ZeroArgumentError(arguments.Length, block)) { Arity = 0 };
    }

    private RubyValue RationalEquals(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var left = (RubyRational)receiver.Reference!;
        // Reduced fractions have a unique component pair, including 0/1.
        if (other.IsInteger)
            return Boolean(IsTaggedOne(left.Denominator) && RubyInteger.Compare(left.Numerator, other) == 0);
        if (other.Reference is RubyRational right)
            return Boolean(left.HasSameComponents(right));
        if (other.Reference is RubyFloat floating)
            return Boolean(left.ToDouble() == floating.Value);
        return ReverseNativeEqual(other, receiver);
    }

    private RubyValue RationalCompare(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var left = (RubyRational)receiver.Reference!;
        // Both denominators are positive, so cross multiplication preserves order.
        if (other.IsInteger)
        {
            var order = IsTaggedOne(left.Denominator)
                ? RubyInteger.Compare(left.Numerator, other)
                : left.Numerator.Integer.CompareTo(other.Integer * left.Denominator.Integer);
            return RubyValue.FromInteger(Math.Sign(order), integerClass);
        }
        if (other.Reference is RubyRational right)
        {
            var a = left.Numerator.Integer * right.Denominator.Integer;
            var b = right.Numerator.Integer * left.Denominator.Integer;
            return RubyValue.FromInteger(Math.Sign(a.CompareTo(b)), integerClass);
        }
        if (other.Reference is RubyFloat floating)
            return double.IsNaN(floating.Value) ? nil :
                RubyValue.FromInteger(left.ToDouble().CompareTo(floating.Value), integerClass);

        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            var pair = CheckNumericCoercionPair(receiver, other, block, allowNil: true);
            return pair is { } values ? InvokeComparisonMethod(values.Left, "<=>", values.Right) : nil;
        }
        finally { coercionDepth--; }
    }

    private enum HalfMode { Up, Down, Even }

    private static BigInteger RoundNearest(BigInteger numerator, BigInteger denominator, HalfMode mode)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        var comparison = (BigInteger.Abs(remainder) * 2).CompareTo(denominator);
        var away = comparison > 0 || comparison == 0 &&
            (mode == HalfMode.Up || mode == HalfMode.Even && !quotient.IsEven);
        return away ? quotient + numerator.Sign : quotient;
    }

    private RubyValue SingleKeywordOption(RubyHash keywords, string name, RubyBlock? block)
    {
        var option = keywords.Get(InternSymbol(name));
        var unknown = keywords.Count - (option.IsUnset ? 0 : 1);
        if (unknown > 0)
        {
            var error = new RubyString(stringClass, binaryEncoding,
                unknown == 1 ? "unknown keyword: " : "unknown keywords: ");
            foreach (var (key, _) in keywords.Entries)
            {
                if (key.Reference is RubySymbol symbol && symbol.Name == name) continue;
                AppendBufferString(error, InspectValue(key));
                if (--unknown > 0) AppendBytes(error, ", "u8, error.Encoding);
            }
            throw new RubyRaisedException(CreateException(argumentErrorClass, [error], block), -1);
        }
        return option;
    }

    // numeric.c rb_num_get_rounding_option runs before f_round_common validates precision.
    private HalfMode RoundingOption(RubyHash keywords, RubyBlock? block)
    {
        var option = SingleKeywordOption(keywords, "half", block);
        if (option.IsUnset || option.Reference == nil) return HalfMode.Up;

        var text = option.Reference is RubySymbol symbol ? SymbolNameString(symbol) : option.Reference as RubyString;
        if (text is null)
        {
            if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw SystemStackError();
            var converted = CheckNativeProtocol(option, "to_str", [], refreshDirectLookup: true, initializeArityError: true);
            text = converted.Reference as RubyString;
            if (text is null && !converted.IsUnset && converted.Reference != nil)
                throw ConversionMismatch(option, "String", "to_str", converted, block);
        }
        if (text is not null)
        {
            if (System.Text.Ascii.EqualsIgnoreCase(text.Bytes, "up"u8)) return HalfMode.Up;
            if (System.Text.Ascii.EqualsIgnoreCase(text.Bytes, "down"u8)) return HalfMode.Down;
            if (System.Text.Ascii.EqualsIgnoreCase(text.Bytes, "even"u8)) return HalfMode.Even;
        }

        // % PRIsVALUE describes the original argument, even after a successful to_str.
        var description = option.Reference is RubySymbol ? text! : ObjectAsString(option, initializeArityError: true);
        if (!RubyStringFormatter.IsPrintable(description) ||
            option.Reference is RubySymbol name && !IsBareSymbol(name.Name))
            description = stringClass.CreateAsciiString([], RubyStringFormatter.Escape(description));
        var message = InspectDiagnostic("invalid rounding mode: ", description);
        throw new RubyRaisedException(CreateException(argumentErrorClass, [message], block), -1);
    }

    // Only round selects a tie rule. The other three operations supply a fixed direction.
    private RubyMethod RationalRounding(Func<BigInteger, BigInteger, BigInteger>? directed = null) =>
        new(false, (receiver, arguments, block) =>
        {
            var half = HalfMode.Up;
            if (directed is null && !arguments.IsEmpty &&
                arguments[^1].Reference is RubyHash { IsKeywordArguments: true } keywords)
            {
                half = RoundingOption(keywords, block);
                arguments = arguments[..^1];
            }
            BigInteger Round(BigInteger n, BigInteger d) =>
                directed is null ? RoundNearest(n, d, half) : directed(n, d);

            if (arguments.Length > 1)
                throw CreateBinaryMessageError(argumentErrorClass,
                    $"wrong number of arguments (given {arguments.Length}, expected 0..1)", block);
            if (!arguments.IsEmpty && !arguments[0].IsInteger)
                throw CreateBinaryMessageError(typeErrorClass, "not an integer", block);

            var value = (RubyRational)receiver.Reference!;
            var numerator = value.Numerator.Integer;
            var denominator = value.Denominator.Integer;
            var precision = arguments.IsEmpty ? BigInteger.Zero : arguments[0].Integer;
            if (precision.IsZero)
                return RubyValue.FromInteger(Round(numerator, denominator), integerClass);

            var places = BigInteger.Abs(precision);
            var fractional = precision.Sign > 0;
            // A finite decimal may already be exact. For negative precision,
            // 10^k > 2^(3k) proves |scaled| < 1 for directed rounding. Nearest
            // needs one more bit of margin to guarantee |scaled| < 1/2.
            var skip = fractional
                ? value.Denominator.IsSmallInteger && places > 18 && places < (1L << 62) &&
                    BigInteger.ModPow(10, places, denominator).IsZero
                : directed is null
                    ? BigInteger.Abs(numerator).GetBitLength() < 3 * places
                    : BigInteger.Abs(numerator).GetBitLength() <= 3 * places && directed(numerator.Sign, 2).IsZero;
            // f_round_common still checks for power overflow when the result is known.
            var scale = places < (1L << 62)
                ? PositiveIntegerPower(10, (long)places, skipBigResult: skip)
                : BigPower(10, places);
            if (scale.Reference is RubyFloat)
                return fractional ? receiver : RubyValue.FromInteger(0, integerClass);
            if (scale.IsUnset)
                return fractional
                    ? new RubyRational(rationalClass, RubyValue.FromInteger(numerator, integerClass), value.Denominator)
                    : RubyValue.FromInteger(0, integerClass);

            var scaled = fractional
                ? RationalProduct(value, scale.Integer, BigInteger.One)
                : RationalProduct(value, BigInteger.One, scale.Integer);
            var rounded = Round(scaled.Numerator.Integer, scaled.Denominator.Integer);
            return fractional
                ? CreateRational(RubyValue.FromInteger(rounded, integerClass), scale, block)
                : RubyValue.FromInteger(rounded * scale.Integer, integerClass);
        }, preserveKeywords: directed is null) { Arity = -1 };

    private RubyMethod RationalAddSubtract(bool subtract) => new(false, (receiver, arguments, block) =>
        OffsetRational((RubyRational)receiver.Reference!, BinaryNumericOperand(arguments, block), subtract, block))
        { Arity = 1 };

    private RubyValue OffsetRational(RubyRational left, RubyValue other, bool subtract, RubyBlock? block)
    {
        if (other.Reference is RubyFloat floating)
            return new RubyFloat(floatClass, subtract
                ? left.ToDouble() - floating.Value
                : left.ToDouble() + floating.Value);

        BigInteger Combine(BigInteger a, BigInteger b) => subtract ? a - b : a + b;
        if (other.IsInteger)
        {
            // An integral offset preserves coprimality and the actual denominator object.
            var numerator = Combine(left.Numerator.Integer, other.Integer * left.Denominator.Integer);
            return new RubyRational(rationalClass, RubyValue.FromInteger(numerator, integerClass), left.Denominator);
        }
        if (other.Reference is RubyRational right)
        {
            // rational.c f_addsub: only the shared factor can still divide the result.
            var a = left.Denominator.Integer;
            var b = right.Denominator.Integer;
            var common = BigInteger.GreatestCommonDivisor(a, b);
            var scale = a / common;
            var numerator = Combine(left.Numerator.Integer * (b / common), right.Numerator.Integer * scale);
            var reduction = BigInteger.GreatestCommonDivisor(numerator, common);
            return new RubyRational(rationalClass, RubyValue.FromInteger(numerator / reduction, integerClass),
                RubyValue.FromInteger(scale * (b / reduction), integerClass));
        }
        return CoerceBinaryArithmetic(left, other, subtract ? "-" : "+", block);
    }

    private RubyValue RationalMultiply(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var left = (RubyRational)receiver.Reference!;
        if (other.IsInteger)
            return RationalProduct(left, other.Integer, BigInteger.One);
        if (other.Reference is RubyRational right)
            return RationalProduct(left, right.Numerator.Integer, right.Denominator.Integer);
        if (other.Reference is RubyFloat floating)
            return new RubyFloat(floatClass, left.ToDouble() * floating.Value);
        return CoerceBinaryArithmetic(receiver, other, "*", block);
    }

    private RubyValue RationalPower(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var exponent = BinaryNumericOperand(arguments, block);
        var value = (RubyRational)receiver.Reference!;
        var one = RubyValue.FromInteger(1, integerClass);
        // rb_rational_pow checks exact zero even for a unit base. Only Numeric
        // exponents participate, including subclasses with a custom ==.
        var builtIn = exponent.IsInteger || exponent.Reference is RubyRational or RubyFloat;
        var exact = exponent.Reference is not RubyFloat &&
            (builtIn || IsAncestor(exponent.GetClass(integerClass), integerClass.Superclass!));
        if (exact && IsZeroForRational(exponent))
            return new RubyRational(rationalClass, one, one);
        if (exponent.Reference is RubyRational ratio && IsTaggedOne(ratio.Denominator))
            exponent = ratio.Numerator;
        if (exact && IsTaggedOne(value.Denominator) && value.Numerator.IsSmallInteger)
        {
            if (value.Numerator.SmallInteger == 1)
                return new RubyRational(rationalClass, one, one);
            if (value.Numerator.SmallInteger == -1 && exponent.IsInteger)
                return new RubyRational(rationalClass, exponent.Integer.IsEven ? one : value.Numerator, one);
            if (value.Numerator.SmallInteger == 0)
            {
                // rb_num_negative_p observes the exponent's current <.
                if (NumericIsNegative(exponent))
                    throw ZeroDivisionError(block);
                return new RubyRational(rationalClass, value.Numerator, one);
            }
        }

        if (!builtIn)
            return CoerceBinaryArithmetic(receiver, exponent, "**", block);

        // rb_float_pow uses a Float exponent directly. A fractional Rational
        // receives the converted base via coerce before the new ** send.
        if (!exponent.IsSmallInteger)
        {
            if (exponent.IsInteger)
                WarnPowerTooBig();
            return FloatPower(new RubyFloat(floatClass, value.ToDouble()), [exponent], block);
        }

        var inverse = exponent.SmallInteger < 0;
        var magnitude = inverse ? RubyValue.FromInteger(-exponent.SmallInteger, integerClass) : exponent;
        var numerator = IntegerPower(inverse ? value.Denominator : value.Numerator, [magnitude], block);
        var denominator = IntegerPower(inverse ? value.Numerator : value.Denominator, [magnitude], block);
        if (numerator.Reference is RubyFloat)
            // rational.c returns nan("") with a clear sign bit on x86-64.
            return denominator.Reference is RubyFloat ? new RubyFloat(floatClass, Math.Abs(double.NaN)) : numerator;
        if (denominator.Reference is RubyFloat)
            return new RubyRational(rationalClass, RubyValue.FromInteger(0, integerClass), one);
        return CreateRational(numerator, denominator, block);
    }

    private RubyValue NumericQuo(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        CheckNumericComparisonStack();
        // rb_numeric_quo dispatches fdiv for Float divisors but calls rb_rational_div directly.
        return other.Reference is RubyFloat
            ? InvokeRangeMethod(receiver, "fdiv", [other], null, null, null, null, initializeArityError: true)
            : RationalQuotient(StrictToRational(receiver, block), other, block);
    }

    // rational.c f_zero_p bypasses == for Integer and Rational only.
    private bool IsZeroForRational(RubyValue value)
    {
        var candidate = value.Reference is RubyRational ratio ? ratio.Numerator : value;
        if (candidate.IsInteger)
            return candidate.IsSmallInteger && candidate.SmallInteger == 0;
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw SystemStackError();
        return NativeEqual(candidate, RubyValue.FromInteger(0, integerClass));
    }

    private RubyValue RationalFdiv(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var left = (RubyRational)receiver.Reference!;
        // A matching divisor (including -0.0 by default) becomes positive floating zero.
        if (IsZeroForRational(other))
            return FloatQuotient(left.ToDouble(), 0.0);
        if (IsTaggedOne(other))
            return new RubyFloat(floatClass, left.ToDouble());

        var quotient = RationalQuotient(receiver, other, block);
        return quotient.Reference switch
        {
            RubyRational fraction => new RubyFloat(floatClass, fraction.ToDouble()),
            RubyFloat => quotient,
            _ => InvokeRangeMethod(quotient, "to_f", [], null, null, null, null, initializeArityError: true)
        };
    }

    private RubyValue RationalDivide(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        RationalQuotient(receiver, BinaryNumericOperand(arguments, block), block);

    private RubyValue RationalQuotient(RubyValue receiver, RubyValue other, RubyBlock? block)
    {
        var left = (RubyRational)receiver.Reference!;
        if (other.Reference is RubyFloat floating)
            return FloatQuotient(left.ToDouble(), floating.Value);

        var right = other.Reference as RubyRational;
        if (right is null && !other.IsInteger)
            return CoerceBinaryArithmetic(receiver, other, "/", block);

        var numerator = right?.Numerator.Integer ?? other.Integer;
        if (numerator.IsZero)
            throw ZeroDivisionError(block);

        // rb_rational_div swaps the original components for 1 / Rational.
        // A negative divisor requires two new components to move its sign.
        if (right is not null && numerator.Sign > 0 && IsRationalOne(left))
            return new RubyRational(rationalClass, right.Denominator, right.Numerator);

        var denominator = right?.Denominator.Integer ?? BigInteger.One;
        return RationalProduct(left, numerator.Sign < 0 ? -denominator : denominator, BigInteger.Abs(numerator));
    }

    private RubyRational RationalProduct(RubyRational left, BigInteger rightNumerator, BigInteger rightDenominator)
    {
        // rational.c f_muldiv: both inputs are reduced with positive denominators.
        // Cancel across the fractions before forming either product.
        var leftNumerator = left.Numerator.Integer;
        var leftDenominator = left.Denominator.Integer;
        var first = BigInteger.GreatestCommonDivisor(leftNumerator, rightDenominator);
        var second = BigInteger.GreatestCommonDivisor(leftDenominator, rightNumerator);
        var numerator = (leftNumerator / first) * (rightNumerator / second);
        var denominator = (leftDenominator / second) * (rightDenominator / first);
        return new RubyRational(rationalClass, RubyValue.FromInteger(numerator, integerClass),
            RubyValue.FromInteger(denominator, integerClass));
    }

    private RubyValue RationalCoerce(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);

        var other = arguments[0];
        if (other.IsInteger)
            other = new RubyRational(rationalClass, other, RubyValue.FromInteger(1, integerClass));
        else if (other.Reference is RubyFloat)
            receiver = new RubyFloat(floatClass, ((RubyRational)receiver.Reference!).ToDouble());
        else if (other.Reference is not RubyRational)
            throw CreateBinaryMessageError(typeErrorClass,
                $"{other.GetClass(integerClass).Name} can't be coerced into Rational", block);

        return new RubyArray(arrayClass, [other, receiver]);
    }

    private (BigInteger Significand, int Exponent) DecodeFloat(double value, RubyBlock? block)
    {
        // Like MRI float_decode_internal, normalize even subnormals to 53 significant bits.
        // Zero needs no scaling. IntegerFromFloat raises FloatDomainError for nonfinite values.
        var exponent = value == 0.0 || !double.IsFinite(value) ? 0 : Math.ILogB(value) - 52;
        var significand = IntegerFromFloat(Math.ScaleB(value, -exponent), block);
        return (significand.Integer, exponent);
    }

    private RubyRational FloatToRational(double value, RubyBlock? block)
    {
        var (significand, exponent) = DecodeFloat(value, block);
        var numerator = significand << Math.Max(exponent, 0);
        var denominator = BigInteger.One << Math.Max(-exponent, 0);
        return CreateRational(RubyValue.FromInteger(numerator, integerClass),
            RubyValue.FromInteger(denominator, integerClass), block);
    }

    private bool RationalExceptionOption(RubyHash keywords, RubyBlock? block)
    {
        var option = SingleKeywordOption(keywords, "exception", block);
        if (option.IsUnset || option.Reference == rubyTrue) return true;
        if (option.Reference == rubyFalse) return false;
        var message = InspectDiagnostic("expected true or false as exception: ", InspectValue(option));
        throw new RubyRaisedException(CreateException(argumentErrorClass, [message], block), -1);
    }

    private RubyValue KernelRational(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        RubyHash? keywords = null;
        if (!arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } options)
        {
            keywords = options;
            arguments = arguments[..^1];
        }
        if (arguments.Length is < 1 or > 2)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1..2)", block);
        var raise = keywords is null || RationalExceptionOption(keywords, block);
        var numerator = arguments[0];
        var denominator = arguments.Length == 1 ? RubyValue.FromInteger(1, integerClass) : arguments[1];
        if (numerator.Reference == nil || denominator.Reference == nil)
        {
            if (!raise) return nil;
            throw CreateBinaryMessageError(typeErrorClass, "can't convert nil into Rational", block);
        }

        // nurat_convert decodes both operands left to right before checking for an exact unit.
        numerator = PrepareRationalOperand(numerator, block, raise);
        if (numerator.Reference == nil) return nil;
        if (arguments.Length == 1)
        {
            if (numerator.IsInteger) return CreateRational(numerator, denominator, block);
            return raise ? StrictToRational(numerator, block) : ProtectedToRational(numerator, block, nil);
        }

        denominator = PrepareRationalOperand(denominator, block, raise);
        if (denominator.Reference == nil) return nil;
        if (numerator.IsInteger && denominator.IsInteger)
            return CreateRational(numerator, denominator, block);
        if (numerator.Reference is RubyRational && IsExactRationalUnit(denominator))
            return numerator;

        // Only the raising path continues after a missing or nil left conversion.
        numerator = CheckRationalPairOperand(numerator, block, raise);
        if (!raise && numerator.Reference == nil) return nil;
        denominator = CheckRationalPairOperand(denominator, block, raise);
        if (numerator.Reference == nil || denominator.Reference == nil)
        {
            if (!raise) return nil;
            throw CreateBinaryMessageError(typeErrorClass, "not an integer", block);
        }

        // Both modes retain the original Numeric on failure and let division exits propagate.
        numerator = ProtectedToRational(numerator, block, numerator);
        if (IsTaggedOne(denominator)) return numerator;
        if (numerator.IsInteger)
            return denominator.Reference switch
            {
                RubyFloat divisor => FloatQuotient(IntegerToDouble(numerator), divisor.Value),
                RubyRational => CoerceDivision(numerator, denominator, block),
                _ => CoerceBinaryArithmetic(numerator, denominator, "/", block)
            };

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        return InvokeRangeMethod(numerator, "/", [denominator], null, null, null, null, initializeArityError: true);
    }

    private bool IsExactRationalUnit(RubyValue value) => value.Reference switch
    {
        RubyRational ratio => IsRationalOne(ratio),
        RubyFloat => false,
        _ => value.IsInteger ? IsTaggedOne(value) : NativeEqual(value, RubyValue.FromInteger(1, integerClass))
    };

    private RubyValue ProtectedToRational(RubyValue value, RubyBlock? block, RubyValue fallback)
    {
        try { return StrictToRational(value, block); }
        catch (Exception exit) when (IsRubyExit(exit)) { return fallback; }
    }

    private RubyValue CheckRationalPairOperand(RubyValue value, RubyBlock? block, bool raise)
    {
        if (value.IsInteger || value.Reference is RubyRational or RubyFloat ||
            IsAncestor(value.GetClass(integerClass), integerClass.Superclass!))
            return value;
        if (!raise) return ProtectedToRational(value, block, nil);
        return CheckConversion(value, rationalClass, "to_r", static result => result.Reference is RubyRational, block);
    }

    private RubyValue TryRationalIntegerFallback(RubyValue value)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw SystemStackError();
        if (RangeRespondsTo(value, "to_r", initializeArityError: true)) return value;

        // Only rb_check_to_int is protected. A failed attempt leaves the original
        // object available for a subsequent conversion, including a private to_r.
        try
        {
            var result = CheckNativeProtocol(value, "to_int", [], refreshDirectLookup: true, initializeArityError: true);
            return result.IsInteger ? result : value;
        }
        catch (Exception exit) when (IsRubyExit(exit))
        {
            return value;
        }
    }

    private static bool IsRubyExit(Exception exit) => exit is RubyRaisedException or ThrowExit or ReturnExit or
        BlockBreak or LoopExit or LambdaExit or RetryExit or EnumerableIterationStop;

    private RubyValue PrepareRationalOperand(RubyValue value, RubyBlock? block, bool raise) => value.Reference switch
    {
        RubyFloat floating => FloatToRational(floating.Value, block),
        RubyString text => ParseStringRational(text, block, strict: true, raise: raise),
        RubyRational => value,
        _ => value.IsInteger ? value : TryRationalIntegerFallback(value)
    };

    private static bool IsTaggedOne(RubyValue value) => value.IsSmallInteger && value.SmallInteger == 1;

    private static bool IsRationalOne(RubyRational value) =>
        IsTaggedOne(value.Numerator) && IsTaggedOne(value.Denominator);

    private RubyRational CreateRational(RubyValue numerator, RubyValue denominator, RubyBlock? block)
    {
        var sign = denominator.Integer.Sign;
        if (sign == 0)
            throw ZeroDivisionError(block);
        if (sign < 0)
        {
            numerator = RubyValue.FromInteger(-numerator.Integer, integerClass);
            denominator = RubyValue.FromInteger(-denominator.Integer, integerClass);
        }

        // MRI nurat_reduce preserves the other component only for a tagged +1.
        // Even division by a gcd of one gives a fresh heap Integer otherwise.
        if (!IsTaggedOne(numerator) && !IsTaggedOne(denominator))
        {
            var gcd = BigInteger.GreatestCommonDivisor(numerator.Integer, denominator.Integer);
            numerator = RubyValue.FromInteger(numerator.Integer / gcd, integerClass);
            denominator = RubyValue.FromInteger(denominator.Integer / gcd, integerClass);
        }
        return new RubyRational(rationalClass, numerator, denominator);
    }

    private RubyString FormatRational(RubyRational value, bool inspect)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        RubyString Format(RubyValue component) => inspect ? InspectValue(component) : ObjectAsString(component);

        // f_format mutates the first callback's String before calling the second.
        var body = Format(value.Numerator);
        if (body.IsFrozen)
            throw FrozenWriteError(body, null, -1);
        AppendBytes(body, "/"u8, body.Encoding);
        var suffix = Format(value.Denominator);
        if (body.IsFrozen)
            throw FrozenWriteError(body, null, -1);
        AppendBufferString(body, suffix);
        if (!inspect)
            return body;

        var result = stringClass.CreateAsciiString([], "(");
        AppendBufferString(result, body);
        AppendBytes(result, ")"u8, result.Encoding);
        return result;
    }
}
