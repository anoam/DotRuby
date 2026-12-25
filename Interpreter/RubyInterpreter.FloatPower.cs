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
                return NegativeBasePolarPower(value, exponent);
        }
        else
            return CoerceBinaryArithmetic(receiver, other, "**", block);

        return new RubyFloat(floatClass, Math.Pow(value, exponent));
    }

    // complex.c rb_dbl_complex_new_polar_pi rotates the nonnegative magnitude
    // by the exponent in units of pi. Handle the exact axes before using trig.
    private RubyValue NegativeBasePolarPower(double negativeBase, double exponent)
    {
        var magnitude = Math.Pow(-negativeBase, exponent);
        // modf on infinite input has a zero fractional part, including for
        // the parity check on the integral part divided by two.
        if (double.IsInfinity(exponent))
            return new RubyFloat(floatClass, magnitude);

        var whole = Math.Truncate(exponent);
        var fraction = exponent - whole;
        var odd = whole % 2.0 != 0.0;
        if (fraction == 0.0)
            return new RubyFloat(floatClass, odd ? -magnitude : magnitude);
        if (Math.Abs(fraction) == 0.5)
        {
            var imaginary = (fraction < 0) != odd ? -magnitude : magnitude;
            return new RubyComplex(complexClass, new RubyFloat(floatClass, 0.0), new RubyFloat(floatClass, imaginary));
        }

        var angle = exponent * Math.PI;
        return new RubyComplex(complexClass, new RubyFloat(floatClass, magnitude * Math.Cos(angle)),
            new RubyFloat(floatClass, magnitude * Math.Sin(angle)));
    }
}
