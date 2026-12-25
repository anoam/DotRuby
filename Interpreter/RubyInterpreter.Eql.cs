namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly Dictionary<RubyClass, RubyMethod> basicEqlOperators = [];

    // object.c rb_eql first tests VALUE identity. Its vm_insnhelper.c fast
    // paths test the original == entry, even when eql? itself was replaced.
    private bool NativeEql(RubyValue left, RubyValue right, bool initializeArityError = false)
    {
        if (NativeValueIdentity(left, right))
            return true;
        if (left.IsSmallInteger && right.IsSmallInteger && HasBasicEqualityOperator(integerClass))
            return false;
        if (left.Reference is RubySymbol { IsStatic: true } && right.Reference is RubySymbol { IsStatic: true } &&
            HasBasicEqualityOperator(symbolClass))
            return false;
        if (left.Reference is RubyFloat a && right.Reference is RubyFloat b && HasBasicEqualityOperator(floatClass))
        {
            var leftImmediate = IsNativeFlonum((ulong)BitConverter.DoubleToInt64Bits(a.Value));
            var rightImmediate = IsNativeFlonum((ulong)BitConverter.DoubleToInt64Bits(b.Value));
            if (leftImmediate && rightImmediate)
                return false;
            if (!leftImmediate && a.LookupClass == floatClass)
                return a.Value == b.Value;
        }
        if (left.Reference is RubyString text && text.LookupClass == stringClass &&
            right.Reference is RubyString other && HasBasicEqualityOperator(stringClass))
            return RubyString.EqualsBytesAndEncoding(other, text);

        return IsTruthy(InvokeRangeMethod(left, "eql?", [right], null, null, null, null, initializeArityError));
    }

    private bool HasBasicEqualityOperator(RubyClass type) =>
        type.FindMethod("==")?.Method == basicEqlOperators[type];

    private RubyValue NumericEql(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var other = arguments[0];
        if (receiver.IsSmallInteger)
            return Boolean(other.IsSmallInteger && EndpointsEqual(receiver, other));
        if (receiver.Reference is RubyInteger big)
            return Boolean(other.Reference is RubyInteger b && big.Value == b.Value);
        if (receiver.Reference is RubyFloat)
            return Boolean(other.Reference is RubyFloat && EndpointsEqual(receiver, other));
        if (receiver.Reference is RubyRational)
            return Boolean(other.Reference is RubyRational && NativeEqual(receiver, other));
        // Numeric subclasses with ordinary allocation have MRI type T_OBJECT,
        // as do ordinary user instances and Exception. TYPE is not CLASS_OF.
        var ordinary = other.Reference is { } obj &&
            (obj.GetType() == typeof(RubyObject) || obj is RubyException) &&
            obj != nil && obj != rubyTrue && obj != rubyFalse;
        return Boolean(ordinary && EndpointsEqual(receiver, other));
    }

    private RubyValue ArrayEql(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        if (arguments[0].Reference is not RubyArray right)
            return rubyFalse;
        var left = (RubyArray)receiver.Reference!;
        if (ReferenceEquals(left, right))
            return rubyTrue;
        if (left.Count != right.Count)
            return rubyFalse;
        var pair = new EqualityPair(receiver, arguments[0]);
        if (!eqlPairs.Add(pair))
            return rubyTrue;
        try
        {
            if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw SystemStackError();
            // array.c recursive_eql reads the current left length at each step.
            // A shortened right array supplies nil through rb_ary_elt.
            for (var i = 0; i < left.Count; i++)
                if (!NativeEql(left[i], i < right.Count ? right[i] : nil))
                    return rubyFalse;
            return rubyTrue;
        }
        finally { eqlPairs.Remove(pair); }
    }

    private RubyValue ProcEql(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var left = (RubyProc)receiver.Reference!;
        if (arguments[0].Reference is not RubyProc right || left.Class != right.Class || left.IsLambda != right.IsLambda)
            return rubyFalse;
        if (left.IsLambda)
            return Boolean(ReferenceEquals(left.Body, right.Body) && ReferenceEquals(left.Parent, right.Parent));
        if (left.Block!.Target is BytecodeBlockInvocation a && right.Block!.Target is BytecodeBlockInvocation b)
            return Boolean(ReferenceEquals(a.Body, b.Body) && ReferenceEquals(a.Parent, b.Parent));
        return Boolean(left.Block == right.Block);
    }
}
