namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue FloatFloor(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var precision = RoundingPrecision(arguments, block);
        var value = ((RubyFloat)receiver.Reference!).Value;
        if (value == 0.0)
            return precision > 0 ? new RubyFloat(floatClass, value) : RubyValue.FromInteger(0, integerClass);
        if (precision <= 0)
        {
            var integer = IntegerFromFloat(Math.Floor(value), block);
            return RoundIntegerDecimal(integer, precision, block, ceiling: false);
        }

        // CRuby 3.3.14 numeric.c uses the frexp exponent (zero for nonfinite
        // values on the target platform) to bound the decimal scale.
        var exponent = double.IsFinite(value) ? Math.ILogB(value) + 1 : 0;
        if (precision >= 17 - (exponent > 0 ? exponent / 4 : exponent / 3 - 1))
            return receiver;
        if (value > 0 && precision < -(exponent > 0 ? exponent / 3 + 1 : exponent / 4))
            return new RubyFloat(floatClass, 0.0);

        // Multiplication can round a decimal boundary just below its integer
        // (e.g. 0.29 * 100). Check the next candidate in the original scale.
        var scale = Math.Pow(10, precision);
        var lower = Math.Floor(value * scale);
        var next = (lower + 1) / scale;
        return new RubyFloat(floatClass, next > value ? lower / scale : next);
    }
}
