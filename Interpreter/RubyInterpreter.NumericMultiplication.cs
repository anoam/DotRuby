namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue FloatMultiply(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        var left = ((RubyFloat)receiver.Reference!).Value;
        if (other.Reference is RubyFloat floating)
            return new RubyFloat(floatClass, left * floating.Value);
        if (other.IsInteger)
            return new RubyFloat(floatClass, left * IntegerToDouble(other));
        return CoerceBinaryArithmetic(receiver, other, "*", block);
    }

    private RubyValue IntegerMultiply(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (other.Reference is RubyFloat floating)
            return new RubyFloat(floatClass, IntegerToDouble(receiver) * floating.Value);
        if (!other.IsInteger)
            return CoerceBinaryArithmetic(receiver, other, "*", block);

        if (receiver.IsSmallInteger)
        {
            if (other.IsSmallInteger)
            {
                // Two signed 63-bit operands fit exactly in a double-width product.
                var product = (Int128)receiver.SmallInteger * other.SmallInteger;
                return product >= long.MinValue && product <= long.MaxValue
                    ? RubyValue.FromInteger((long)product, integerClass)
                    : RubyValue.FromInteger(product, integerClass);
            }

            // MRI fix_mul preserves the right Bignum for 1 * b. The reverse
            // order goes through rb_big_mul and normalizes a fresh result.
            if (receiver.SmallInteger == 0) return receiver;
            if (receiver.SmallInteger == 1) return other;
        }
        return RubyValue.FromInteger(receiver.Integer * other.Integer, integerClass);
    }
}
