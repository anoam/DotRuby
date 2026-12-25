namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue IntegerPlus(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        var other = arguments[0];
        if (other.IsInteger) return RubyInteger.Add(integerClass, receiver, arguments);
        if (other.Reference is RubyFloat floating)
            return new RubyFloat(floatClass, IntegerToDouble(receiver) + floating.Value);
        // fix_plus invokes rb_complex_plus directly for a Complex RHS.
        if (receiver.IsSmallInteger && other.Reference is RubyComplex complex)
            return OffsetComplex(complex, receiver, subtract: false, block: null);
        return CoerceAddition(receiver, other);
    }

    private RubyValue FloatPlus(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        var other = arguments[0];
        if (other.Reference is RubyFloat floating)
            return new RubyFloat(floatClass, ((RubyFloat)receiver.Reference!).Value + floating.Value);
        if (other.IsInteger)
            return new RubyFloat(floatClass, ((RubyFloat)receiver.Reference!).Value + IntegerToDouble(other));
        return CoerceAddition(receiver, other);
    }

    private double IntegerToDouble(RubyValue value)
    {
        var result = value.IsSmallInteger ? value.SmallInteger : RubyFloat.FromInteger(value.Integer);
        // bignum.c rb_big2dbl uses rb_warning, which is verbose-only (unlike
        // Array's rb_warn). Keep the existing defined-hook/default-output bound.
        if (double.IsInfinity(result) && globals.TryGetValue("$VERBOSE", out var verbose) &&
            IsTruthy(verbose) && HasDefinedFetchWarningHook())
            InvokeEnumerableProtocol(warningModule, "warn", [new RubyString(stringClass, binaryEncoding,
                "warning: Integer out of Float range\n")], null);
        return result;
    }

    private RubyValue CoerceAddition(RubyValue receiver, RubyValue other)
    {
        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            var pair = CheckNativeProtocol(other, "coerce", [receiver]);
            if (pair.IsUnset)
            {
                var name = other.Reference is RubySymbol symbol ? DescribeSymbol(symbol) : CoerceOperandName(other);
                throw ClassTypeError(-1, $"{name} can't be coerced into {receiver.GetClass(integerClass).Name}");
            }
            if (pair.Reference is not RubyArray { Count: 2 } values)
                throw ClassTypeError(-1, "coerce must return [x, y]");
            return InvokeEnumerableProtocol(values[0], "+", [values[1]], null);
        }
        finally { coercionDepth--; }
    }
}
