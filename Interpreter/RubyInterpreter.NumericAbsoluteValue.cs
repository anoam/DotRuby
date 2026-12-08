using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly List<(RubyValue Left, RubyValue Right)> subtractingNegationPairs = [];

    private bool NumericIsNegative(RubyValue value)
    {
        if (value.IsInteger && IntegerLessIsBasic())
            return value.IsSmallInteger ? value.SmallInteger < 0 : value.Integer.Sign < 0;
        var zero = RubyValue.FromInteger(0, integerClass);
        var answer = CheckNativeProtocol(value, "<", [zero], refreshDirectLookup: true, initializeArityError: true);
        return answer.IsUnset ? throw ComparisonError(value, zero) : IsTruthy(answer);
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

        var (left, right) = SubtractionCoercionPair(RubyValue.FromInteger(0, integerClass), receiver, block);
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

    private RubyValue NumericSubtract(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length != 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1)", block);
        var other = arguments[0];
        if (receiver.IsInteger && other.IsInteger)
            return RubyInteger.Subtract(integerClass, receiver, arguments);
        if (other.IsInteger || other.Reference is RubyFloat)
        {
            var left = receiver.Reference is RubyFloat a ? a.Value : AdditionIntegerDouble(receiver);
            var right = other.Reference is RubyFloat b ? b.Value : AdditionIntegerDouble(other);
            return new RubyFloat(floatClass, left - right);
        }

        CheckNumericComparisonStack();
        coercionDepth++;
        try
        {
            var (left, right) = SubtractionCoercionPair(receiver, other, block);
            return InvokeRangeMethod(left, "-", [right], null, null, null, null, initializeArityError: true);
        }
        finally { coercionDepth--; }
    }

    private (RubyValue Left, RubyValue Right) SubtractionCoercionPair(RubyValue left, RubyValue right, RubyBlock? block)
    {
        var result = CheckNativeProtocol(right, "coerce", [left], refreshDirectLookup: true, initializeArityError: true);
        if (result.IsUnset)
        {
            var description = right.IsSmallInteger || right.Reference is RubyFloat or RubySymbol ||
                right.Reference == nil || right.Reference == rubyTrue || right.Reference == rubyFalse
                ? InspectValue(right) : ObjectAsString(right.GetClass(integerClass));
            var message = InspectDiagnostic("", description, " can't be coerced into ");
            AppendBufferString(message, ObjectAsString(left.GetClass(integerClass)));
            throw new RubyRaisedException(CreateException(typeErrorClass, [message], block), -1);
        }
        if (result.Reference is not RubyArray { Count: 2 } pair)
            throw CreateBinaryMessageError(typeErrorClass, "coerce must return [x, y]", block);
        return (pair[0], pair[1]);
    }
}
