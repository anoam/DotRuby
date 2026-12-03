using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue NumericRelation(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool greater)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        var other = arguments[0];
        int? order;
        if (receiver.IsInteger && other.IsInteger) order = RubyInteger.Compare(receiver, other);
        else if (receiver.IsInteger && other.Reference is RubyFloat right)
            order = CompareStringProtocolIntegerFloat(receiver.Integer, right.Value);
        else if (receiver.Reference is RubyFloat left && other.IsInteger)
            order = -CompareStringProtocolIntegerFloat(other.Integer, left.Value);
        else if (receiver.Reference is RubyFloat a && other.Reference is RubyFloat b)
            order = double.IsNaN(a.Value) || double.IsNaN(b.Value) ? null : a.Value.CompareTo(b.Value);
        else return CoerceNumericRelation(receiver, other, greater ? ">" : "<");
        return Boolean(order.HasValue && (greater ? order.Value > 0 : order.Value < 0));
    }

    private RubyValue CoerceNumericRelation(RubyValue receiver, RubyValue other, string operation)
    {
        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            if (GetLookupClass(other).FindMethod("coerce") is null) throw ComparisonError(receiver, other);
            var pair = InvokeCoercionMessage(other, "coerce", [receiver]);
            if (pair.Reference == nil) throw ComparisonError(receiver, other);
            if (pair.Reference is not RubyArray { Count: 2 } values)
                throw ClassTypeError(-1, "coerce must return [x, y]");
            var result = InvokeCoercionMessage(values[0], operation, [values[1]]);
            return result.Reference == nil ? throw ComparisonError(receiver, other) : result;
        }
        finally { coercionDepth--; }
    }

    private RubyValue ComparableRelation(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool greater)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            var result = InvokeArrayComparison(receiver, arguments[0]);
            if (result.Reference == nil) throw ComparisonError(receiver, arguments[0]);
            var sign = ArrayComparisonSign(result, receiver, arguments[0]);
            return Boolean(greater ? sign > 0 : sign < 0);
        }
        finally { coercionDepth--; }
    }

    private void CheckNumericComparisonStack()
    {
        if (coercionDepth >= MaximumCoercionDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
    }

    private RubyRaisedException ComparisonError(RubyValue left, RubyValue right)
    {
        var name = right.IsSmallInteger || right.Reference is RubyFloat or RubySymbol ||
            right.Reference == nil || right.Reference == rubyTrue || right.Reference == rubyFalse
            ? InspectFrozenArrayValue(right, new(ReferenceEqualityComparer.Instance))
            : right.GetClass(integerClass).Name;
        return ArgumentError($"comparison of {left.GetClass(integerClass).Name} with {name} failed");
    }

    private RubyValue NumericCoerce(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        if (GetLookupClass(receiver) == GetLookupClass(arguments[0]))
            return new RubyArray(arrayClass, [arguments[0], receiver]);
        var left = NumericCoercionFloat(receiver);
        var right = NumericCoercionFloat(arguments[0]);
        return new RubyArray(arrayClass, [right, left]);
    }

    private RubyValue IntegerCoerce(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        if (arguments[0].IsInteger) return new RubyArray(arrayClass, [arguments[0], receiver]);
        var left = NumericCoercionFloat(receiver);
        var right = NumericCoercionFloat(arguments[0]);
        return new RubyArray(arrayClass, [right, left]);
    }

    private RubyValue FloatCoerce(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        return new RubyArray(arrayClass, [NumericCoercionFloat(arguments[0]), receiver]);
    }

    private RubyValue NumericCoercionFloat(RubyValue value)
    {
        if (value.Reference is RubyFloat) return value;
        if (value.IsInteger) return new RubyFloat(floatClass, AdditionIntegerDouble(value));
        if (value.Reference is RubyString text) return new RubyFloat(floatClass, StrictNumericCoercionString(text));
        var name = value.Reference == nil || value.Reference == rubyTrue || value.Reference == rubyFalse
            ? CoerceOperandName(value) : value.GetClass(integerClass).Name;
        if (value.Reference == nil || value.Reference == rubyTrue || value.Reference == rubyFalse)
            throw ClassTypeError(-1, $"can't convert {name} into Float");
        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            var converted = CheckNativeProtocol(value, "to_f", []);
            if (converted.IsUnset) throw ClassTypeError(-1, $"can't convert {name} into Float");
            return converted.Reference is RubyFloat ? converted : throw ClassTypeError(-1,
                $"can't convert {name} to Float ({name}#to_f gives {converted.GetClass(integerClass).Name})");
        }
        finally { coercionDepth--; }
    }

    private double StrictNumericCoercionString(RubyString text)
    {
        var bytes = text.Bytes;
        if (bytes.Contains((byte)0)) throw ArgumentError("string for Float contains null byte");
        while (!bytes.IsEmpty && FloatAsciiSpace(bytes[0])) bytes = bytes[1..];
        var number = ParseNativeFloatPrefix(bytes, out var end);
        if (end == 0) throw Invalid();
        if (end == bytes.Length) return number;

        // object.c's strict conversion retries the SAME bounded scratch-buffer
        // parser as String#to_f, but rejects malformed underscores and tails.
        Span<byte> scratch = stackalloc byte[70];
        var p = 0;
        var n = 0;
        var limit = 60;
        byte previous = 0;
        var dotSeen = false;
        if (At(bytes, p) is (byte)'+' or (byte)'-') previous = scratch[n++] = bytes[p++];
        if (At(bytes, p) == '0')
        {
            previous = scratch[n++] = (byte)'0';
            while (At(bytes, ++p) == '0') { }
        }
        while (p < end && n < limit) previous = scratch[n++] = bytes[p++];
        while (p < bytes.Length)
        {
            if (bytes[p] == '_')
                if (n == 0 || !FloatAsciiDigit(previous) || !FloatAsciiDigit(At(bytes, ++p))) throw Invalid();
            previous = bytes[p++];
            if (limit == 60 && previous is (byte)'e' or (byte)'E' or (byte)'p' or (byte)'P')
            {
                limit = 69;
                scratch[n++] = previous;
                if (At(bytes, p) is (byte)'+' or (byte)'-') previous = scratch[n++] = bytes[p++];
                if (At(bytes, p) == '0')
                {
                    previous = scratch[n++] = (byte)'0';
                    while (At(bytes, ++p) == '0') { }
                }
                continue;
            }
            if (FloatAsciiSpace(previous))
            {
                while (FloatAsciiSpace(At(bytes, p))) p++;
                if (p != bytes.Length) throw Invalid();
            }
            else if (previous == '.')
            {
                if (dotSeen) throw Invalid();
                dotSeen = true;
            }
            else if (!FloatAsciiDigit(previous)) throw Invalid();
            if (n < limit) scratch[n++] = previous;
        }
        number = ParseNativeFloatPrefix(scratch[..n], out end);
        if (end == 0) throw Invalid();
        while (end < n && FloatAsciiSpace(scratch[end])) end++;
        if (end != n) throw Invalid();
        return number;

        RubyRaisedException Invalid() => ArgumentError($"invalid value for Float(): {RubyStringFormatter.Quote(text)}");
    }
}
