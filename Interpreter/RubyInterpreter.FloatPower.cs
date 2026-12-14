namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue FloatPower(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var value = ((RubyFloat)receiver.Reference!).Value;
        if (other.IsSmallInteger && other.SmallInteger == 2)
            return new RubyFloat(floatClass, value * value);

        double exponent;
        if (other.IsInteger)
            exponent = IntegerToDouble(other);
        else if (other.Reference is RubyFloat floating)
        {
            exponent = floating.Value;
            // MRI returns Complex here, including for a NaN exponent. Infinities compare equal.
            if (value < 0 && exponent != Math.Round(exponent))
                throw CreateBinaryMessageError(mathDomainErrorClass, "Float#** requires a Complex result", block);
        }
        else
            return CoerceBinaryArithmetic(receiver, other, "**", block);

        return new RubyFloat(floatClass, Math.Pow(value, exponent));
    }
}
