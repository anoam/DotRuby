namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue NumericFdiv(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        CheckNumericComparisonStack();
        // A Rational can reach num_fdiv through super. rb_Float converts its components separately.
        RubyValue dividend = receiver.Reference is RubyRational
            ? new RubyFloat(floatClass, ImplicitDouble(receiver, block))
            : NumericCoercionFloat(receiver);
        // num_fdiv uses rb_funcall, so the same pair can reenter division.
        return InvokeRangeMethod(dividend, "/", [other], null, null, null, null, initializeArityError: true);
    }

    private RubyMethod FloatQuotientMethod()
    {
        // flo_quo sends / under a separate paired recursion guard for each Ruby name.
        HashSet<EqualityPair> active = [];
        return new RubyMethod(false, (receiver, arguments, block) =>
        {
            var other = BinaryNumericOperand(arguments, block);
            CheckNumericComparisonStack();
            return InvokeNumericOperator(receiver, "/", other, active, block);
        }) { Arity = 1 };
    }

    private RubyValue FloatDivide(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var dividend = ((RubyFloat)receiver.Reference!).Value;
        if (other.Reference is RubyFloat floating)
            return FloatQuotient(dividend, floating.Value);
        if (other.IsInteger)
            return FloatQuotient(dividend, IntegerToDouble(other));
        return CoerceBinaryArithmetic(receiver, other, "/", block);
    }

    private RubyFloat FloatQuotient(double dividend, double divisor) =>
        // CRuby double_div_double returns nan("") with a clear sign bit for 0/0.
        new(floatClass, dividend == 0.0 && divisor == 0.0 ? Math.Abs(double.NaN) : dividend / divisor);
}
