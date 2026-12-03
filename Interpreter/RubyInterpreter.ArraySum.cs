namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArraySum(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "0..1");
        var value = arguments.IsEmpty ? RubyValue.FromInteger(0, integerClass) : arguments[0];
        var array = (RubyArray)receiver.Reference!;
        if (array.Count == 0) return value;
        var exact = value.IsInteger;
        var compensated = false;
        long pending = 0;
        double sum = 0, correction = 0;
        for (var i = 0; i < array.Count; i++)
        {
            var element = array[i];
            if (block is not null) element = block([element]);
            if (exact)
            {
                if (element.IsSmallInteger)
                {
                    // Both operands fit signed63; their sum fits signed64.
                    pending += element.SmallInteger;
                    if (pending is < -(1L << 62) or > (1L << 62) - 1)
                    {
                        value = RubyValue.FromInteger(value.Integer + pending, integerClass);
                        pending = 0;
                    }
                    continue;
                }
                if (element.IsInteger)
                {
                    value = RubyValue.FromInteger(element.Integer + value.Integer, integerClass);
                    continue;
                }
                value = FinishExact(value, pending, i != 0);
                pending = 0;
                exact = false;
                if (element.Reference is RubyFloat)
                {
                    sum = AdditionIntegerDouble(value);
                    compensated = true;
                }
            }
            if (compensated)
            {
                double addend;
                if (element.Reference is RubyFloat floating) addend = floating.Value;
                else if (element.IsInteger) addend = AdditionIntegerDouble(element);
                else
                {
                    // Native not_float deliberately discards correction. The
                    // current yielded element enters generic addition once.
                    value = new RubyFloat(floatClass, sum);
                    compensated = false;
                    value = InvokeEnumerableProtocol(value, "+", [element], null);
                    continue;
                }
                if (double.IsNaN(sum)) continue;
                if (double.IsNaN(addend)) { sum = addend; continue; }
                if (double.IsInfinity(addend))
                {
                    sum = double.IsInfinity(sum) && double.IsNegative(addend) != double.IsNegative(sum)
                        ? double.NaN : addend;
                    continue;
                }
                if (double.IsInfinity(sum)) continue;
                var total = sum + addend;
                correction += Math.Abs(sum) >= Math.Abs(addend)
                    ? (sum - total) + addend : (addend - total) + sum;
                sum = total;
                continue;
            }
            value = InvokeEnumerableProtocol(value, "+", [element], null);
        }
        return exact ? FinishExact(value, pending, !arguments.IsEmpty) :
            compensated ? new RubyFloat(floatClass, sum + correction) : value;
    }

    private RubyValue FinishExact(RubyValue value, long pending, bool normalize) =>
        pending != 0 || normalize ? RubyValue.FromInteger(value.Integer + pending, integerClass) : value;
}
