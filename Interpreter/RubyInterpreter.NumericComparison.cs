using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod nativeIntegerGreater;
    private readonly CatchScope comparableEqualityCatch = new(default, null);
    private bool insideOuterEquality;

    private RubyValue InvokeComparisonMethod(RubyValue receiver, string name, RubyValue other) =>
        InvokeRangeMethod(receiver, name, [other], null, null, null, null, initializeArityError: true);

    private RubyValue NumericPositive(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        if (receiver.IsInteger && integerClass.FindMethod(">") is { } greater &&
            greater.Method.HasSameImplementation(nativeIntegerGreater))
            return Boolean(receiver.IsSmallInteger ? receiver.SmallInteger > 0 : receiver.Integer.Sign > 0);
        return NumericCompareWithZero(receiver, ">");
    }

    private bool NumericIsNegative(RubyValue value)
    {
        if (value.IsInteger && IntegerLessIsBasic())
            return value.IsSmallInteger ? value.SmallInteger < 0 : value.Integer.Sign < 0;
        return IsTruthy(NumericCompareWithZero(value, "<"));
    }

    private RubyValue NumericArgument(RubyValue receiver)
    {
        // complex.c checks built-in signs even when Ruby's < has been replaced.
        var negative = receiver switch
        {
            { IsSmallInteger: true } => receiver.SmallInteger < 0,
            { Reference: RubyInteger integer } => integer.Value.Sign < 0,
            { Reference: RubyFloat number } => number.Value < 0.0,
            _ => NumericIsNegative(receiver)
        };
        return negative ? new RubyFloat(floatClass, Math.PI) : RubyValue.FromInteger(0, integerClass);
    }

    private RubyValue FloatArgument(RubyValue receiver)
    {
        var value = ((RubyFloat)receiver.Reference!).Value;
        if (double.IsNaN(value))
            return receiver;
        if (!double.IsNegative(value))
            return RubyValue.FromInteger(0, integerClass);

        // complex.c reads PI from the original Math module even after ::Math is rebound.
        return mathModule.TryGetOwnConstant("PI", out var pi) ? pi
            : throw CreateNameError(-1, nameErrorClass, "PI", mathModule, "uninitialized constant Math::PI");
    }

    private RubyValue NumericCompareWithZero(RubyValue receiver, string operation)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        var zero = RubyValue.FromInteger(0, integerClass);
        var result = CheckNativeProtocol(receiver, operation, [zero], refreshDirectLookup: true, initializeArityError: true);
        return result.IsUnset ? throw ComparisonError(receiver, zero) : result;
    }

    private RubyValue ComparableEqual(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1)", block);
        var other = arguments[0];
        if (NativeValueIdentity(receiver, other)) return rubyTrue;

        // MRI's paired_outer throws to the outermost comparison, including when
        // an inner pair repeats. The throw passes through Ruby rescue and runs ensure.
        CheckNumericComparisonStack();
        var outermost = !insideOuterEquality;
        var pair = new EqualityPair(receiver, other);
        if (!equalPairs.Add(pair))
            return outermost ? rubyFalse : throw new ThrowExit(comparableEqualityCatch, nil);
        insideOuterEquality = true;
        RubyValue result;
        try { result = InvokeComparisonMethod(receiver, "<=>", other); }
        catch (ThrowExit exit) when (outermost && ReferenceEquals(exit.Target, comparableEqualityCatch))
        {
            return rubyFalse;
        }
        finally
        {
            equalPairs.Remove(pair);
            insideOuterEquality = !outermost;
        }

        // rb_cmpint can re-enter equality after the comparison pair has been removed.
        return Boolean(result.Reference != nil && ArrayComparisonSign(result, receiver, other) == 0);
    }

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
        RubyValue name = right.IsSmallInteger || right.Reference is RubyFloat or RubySymbol ||
            right.Reference == nil || right.Reference == rubyTrue || right.Reference == rubyFalse
            ? InspectValue(right)
            : right.GetClass(integerClass);
        var message = InspectDiagnostic("comparison of ", ObjectAsString(left.GetClass(integerClass)), " with ");
        AppendBufferString(message, ObjectAsString(name));
        AppendBytes(message, " failed"u8, message.Encoding);
        return new RubyRaisedException(CreateException(argumentErrorClass, [message], objectClass.FrameBlocks.Current), -1);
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
        if (value.IsInteger) return new RubyFloat(floatClass, IntegerToDouble(value));
        if (value.Reference is RubyString text) return new RubyFloat(floatClass, StrictNumericCoercionString(text));
        var block = objectClass.FrameBlocks.Current;
        if (value.Reference == nil || value.Reference == rubyTrue || value.Reference == rubyFalse)
            throw CreateBinaryMessageError(typeErrorClass, $"can't convert {CoerceOperandName(value)} into Float", block);
        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            var converted = CheckNativeProtocol(value, "to_f", [], refreshDirectLookup: true, initializeArityError: true);
            if (converted.Reference is RubyFloat)
                return converted;
            var type = value.GetClass(integerClass);
            var message = InspectDiagnostic("can't convert ", ObjectAsString(type),
                converted.IsUnset ? " into Float" : " to Float (");
            if (!converted.IsUnset)
            {
                AppendBufferString(message, ObjectAsString(type));
                AppendBytes(message, "#to_f gives "u8, message.Encoding);
                AppendBufferString(message, ObjectAsString(converted.GetClass(integerClass)));
                AppendBytes(message, ")"u8, message.Encoding);
            }
            throw new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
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
