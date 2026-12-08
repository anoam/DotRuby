namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    // rb_equal returns a Boolean from VALUE identity or a private-capable
    // left-to-right == dispatch. Public RubyValue.HasSameIdentity keeps its
    // managed tagged-integer/reference contract.
    private bool NativeEqual(RubyValue left, RubyValue right) =>
        NativeValueIdentity(left, right) || IsTruthy(InvokeComparisonMethod(left, "==", right));

    // MRI indexes these recursion tables by method ID. A callback can change
    // lookup and enter a different native body for the same ordered pair.
    private readonly HashSet<EqualityPair> equalPairs = [];
    private readonly HashSet<EqualityPair> eqlPairs = [];
    private readonly HashSet<EqualityPair> caseEqualPairs = [];

    private readonly record struct EqualityPair(RubyValue Left, RubyValue Right)
    {
        public bool Equals(EqualityPair other) =>
            NativeValueIdentity(Left, other.Left) && NativeValueIdentity(Right, other.Right);

        public override int GetHashCode() => HashCode.Combine(IdentityHash(Left), IdentityHash(Right));

        private static int IdentityHash(RubyValue value) => value.IsSmallInteger ? value.SmallInteger.GetHashCode() :
            value.Reference is RubyFloat number ? BitConverter.DoubleToInt64Bits(number.Value).GetHashCode() :
            System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(value.Reference!);
    }

    // rb_int_equal/flo_eq back independent == and === entries. Keep exact
    // builtin comparisons before private-capable reverse equality; both entry
    // points use num_funcall1's ordered VALUE pairs scoped by native method id.
    private RubyValue NumericEquals(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool caseEquality)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var other = arguments[0];
        if (receiver.IsInteger)
        {
            if (other.IsInteger)
                return Boolean(RubyInteger.Compare(receiver, other) == 0);
            if (other.Reference is RubyFloat floating)
                return Boolean(RubyFloat.EqualsInteger(floating.Value, receiver.Integer));
        }
        else
        {
            var left = ((RubyFloat)receiver.Reference!).Value;
            if (other.Reference is RubyFloat floating)
                return Boolean(left == floating.Value);
            if (other.IsInteger)
                return Boolean(RubyFloat.EqualsInteger(left, other.Integer));
        }

        // bignum.c rb_big_eq directly calls rb_equal, with the generic stack
        // boundary rather than numeric.c num_funcall1's paired NameError.
        if (receiver.IsInteger && !receiver.IsSmallInteger)
            return ReverseNativeEqual(other, receiver);

        // numeric.c num_funcall1 guards the ordered VALUE pair, rather than
        // accepting a recursive match or waiting for a general stack limit.
        var active = caseEquality ? caseEqualPairs : equalPairs;
        var pair = new EqualityPair(receiver, other);
        if (!active.Add(pair))
            throw new RubyRaisedException(new RubyException(nameErrorClass,
                ConvertToString(other).Value + "==" + ConvertToString(receiver).Value), -1);
        try { return ReverseNativeEqual(other, receiver); }
        finally { active.Remove(pair); }
    }

    private RubyValue StringEquals(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var right = arguments[0];
        if (receiver.HasSameIdentity(right))
            return rubyTrue;
        if (right.Reference is RubyString text)
            return Boolean(RubyString.EqualsBytesAndEncoding((RubyString)receiver.Reference!, text));
        // rb_str_equal probes public to_str, but delegates to RHS == without
        // converting. Like Array ==, general respond_to? hooks remain bounded.
        if (GetLookupClass(right).FindMethod("to_str") is not { IsPrivate: false })
            return rubyFalse;
        return ReverseNativeEqual(right, receiver);
    }

    // Inverse capability protocols can recurse entirely through native methods,
    // without bytecode entry to enforce the usual Ruby stack boundary.
    private RubyValue ReverseNativeEqual(RubyValue right, RubyValue left, bool eql = false)
    {
        if (coercionDepth >= MaximumCoercionDepth ||
            !System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        coercionDepth++;
        try { return Boolean(eql ? NativeEql(right, left) : NativeEqual(right, left)); }
        finally { coercionDepth--; }
    }

    private bool StringHashKeysEqual(RubyValue query, RubyValue stored)
    {
        if (query.HasSameIdentity(stored))
            return true;
        var left = (RubyString)query.Reference!;
        var right = (RubyString)stored.Reference!;
        // rb_any_cmp bypasses even redefined String#eql? only when BOTH
        // raw classes are String. Subclasses and singleton classes dispatch
        // private-capable query.eql?(stored), interpreting Ruby truthiness.
        return left.LookupClass == stringClass && right.LookupClass == stringClass
            ? RubyString.EqualsBytesAndEncoding(left, right)
            : IsTruthy(InvokeCoercionMessage(query, "eql?", [stored]));
    }

    internal static bool NativeValueIdentity(RubyValue left, RubyValue right)
    {
        if (left.HasSameIdentity(right))
            return true;
        if (left.Reference is not RubyFloat a || right.Reference is not RubyFloat b)
            return false;
        var raw = (ulong)BitConverter.DoubleToInt64Bits(a.Value);
        return raw == (ulong)BitConverter.DoubleToInt64Bits(b.Value) && IsNativeFlonum(raw);
    }

    private static bool IsNativeFlonum(ulong raw)
    {
        // Pinned 64-bit CRuby numeric.h rb_float_new_inline: identical
        // immediate flonums have VALUE identity even as distinct CLR objects.
        // -0, the reserved encoding, extremes, infinities and NaNs are heap
        // Floats and retain reference identity. Used by native equality and join's
        // native recursive-object keys.
        var bits = (int)((raw >> 60) & 7);
        return raw == 0 || raw != 0x3000000000000000UL && ((bits - 3) & ~1) == 0;
    }

}
