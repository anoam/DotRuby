using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly List<(RubyValue Left, RubyValue Right)> subtractingNegationPairs = [];

    private RubyValue FloatAbsoluteValue(RubyValue receiver) =>
        new RubyFloat(floatClass, Math.Abs(((RubyFloat)receiver.Reference!).Value));

    private RubyValue NumericPolar(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);

        // CRuby's numeric_polar bypasses Ruby overrides for both built-in representations.
        if (receiver.IsInteger)
            return new RubyArray(arrayClass, [RubyInteger.AbsoluteValue(integerClass, receiver), NumericArgument(receiver)]);
        if (receiver.Reference is RubyFloat)
            return new RubyArray(arrayClass, [FloatAbsoluteValue(receiver), FloatArgument(receiver)]);

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        var magnitude = InvokeRangeMethod(receiver, "abs", [], null, null, null, null, initializeArityError: true);
        var angle = InvokeRangeMethod(receiver, "arg", [], null, null, null, null, initializeArityError: true);
        return new RubyArray(arrayClass, [magnitude, angle]);
    }

    private RubyValue NumericAbsoluteValue(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string methodName)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        return NumericIsNegative(receiver) ? InvokeNumericUnaryMethod(receiver, methodName, "-@", block) : receiver;
    }

    private RubyValue NumericUnaryMinus(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();

        var (left, right) = NumericCoercionPair(RubyValue.FromInteger(0, integerClass), receiver, block);
        // num_uminus guards only the subtraction of the already coerced pair.
        foreach (var active in subtractingNegationPairs)
            if (NativeValueIdentity(active.Left, left) && NativeValueIdentity(active.Right, right))
            {
                var message = InspectDiagnostic("", ObjectAsString(left), "-");
                AppendBufferString(message, ObjectAsString(right));
                throw NumericRecursionError(message, "-", block);
            }
        subtractingNegationPairs.Add((left, right));
        try { return InvokeRangeMethod(left, "-", [right], null, null, null, null, initializeArityError: true); }
        finally { subtractingNegationPairs.RemoveAt(subtractingNegationPairs.Count - 1); }
    }

    private RubyRaisedException NumericRecursionError(RubyString message, string name, RubyBlock? block)
    {
        var error = new RubyNameError(nameErrorClass, nameErrorClass.Name, "", nil);
        InvokeProtocolHook(nameErrorClass.FindMethod("initialize")!.Value, error, [message, InternSymbol(name)],
            initializeArityError: true, block: block);
        return new RubyRaisedException(error, -1);
    }

    private RubyValue BinaryNumericOperand(ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw FixedArgumentError(arguments.Length, 1, block);
        return arguments[0];
    }

    private RubyValue NumericSubtract(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var other = BinaryNumericOperand(arguments, block);
        if (receiver.IsInteger && other.IsInteger)
            return RubyInteger.Subtract(integerClass, receiver, arguments);
        if (other.IsInteger || other.Reference is RubyFloat)
        {
            var left = receiver.Reference is RubyFloat a ? a.Value : IntegerToDouble(receiver);
            var right = other.Reference is RubyFloat b ? b.Value : IntegerToDouble(other);
            return new RubyFloat(floatClass, left - right);
        }

        return CoerceBinaryArithmetic(receiver, other, "-", block);
    }

    private RubyValue CoerceBinaryArithmetic(RubyValue receiver, RubyValue other, string operation, RubyBlock? block)
    {
        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            var (left, right) = NumericCoercionPair(receiver, other, block);
            return InvokeRangeMethod(left, operation, [right], null, null, null, null, initializeArityError: true);
        }
        finally { coercionDepth--; }
    }

    private (RubyValue Left, RubyValue Right) NumericCoercionPair(RubyValue left, RubyValue right, RubyBlock? block) =>
        CheckNumericCoercionPair(left, right, block, allowNil: false) ?? throw NumericCoercionFailure(left, right, block);

    private (RubyValue Left, RubyValue Right)? CheckNumericCoercionPair(
        RubyValue left, RubyValue right, RubyBlock? block, bool allowNil)
    {
        var result = CheckNativeProtocol(right, "coerce", [left], refreshDirectLookup: true, initializeArityError: true);
        if (result.IsUnset || (allowNil && result.Reference == nil))
            return null;
        if (result.Reference is not RubyArray { Count: 2 } pair)
            throw CreateBinaryMessageError(typeErrorClass, "coerce must return [x, y]", block);
        return (pair[0], pair[1]);
    }

    private RubyRaisedException NumericCoercionFailure(RubyValue left, RubyValue right, RubyBlock? block)
    {
        var description = right.IsSmallInteger || right.Reference is RubyFloat or RubySymbol ||
            right.Reference == nil || right.Reference == rubyTrue || right.Reference == rubyFalse
            ? InspectValue(right) : ObjectAsString(right.GetClass(integerClass));
        var message = InspectDiagnostic("", description, " can't be coerced into ");
        AppendBufferString(message, ObjectAsString(left.GetClass(integerClass)));
        return new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
    }
}
