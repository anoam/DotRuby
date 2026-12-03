namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly HashSet<RubyString> inverseComparingStrings = [];

    private RubyValue StringCompare(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var right = OptionalCaseComparisonString(arguments[0]);
        if (right is null)
            return InverseStringCompare(receiver, arguments[0]);

        var left = (RubyString)receiver.Reference!;
        if (ReferenceEquals(left, right))
            return RubyValue.FromInteger(0, integerClass);

        var result = left.Bytes.SequenceCompareTo(right.Bytes);
        if (result == 0 && left.Encoding != right.Encoding && !left.IsEmpty)
        {
            // rb_str_cmp observes both saved coderanges only after all bytes
            // and lengths match. Encoding indices break a noncomparable tie.
            var leftAscii = left.AsciiOnly;
            var rightAscii = right.AsciiOnly;
            if (!leftAscii && !rightAscii)
                result = NativeEncodingIndex(left.Encoding.Kind).CompareTo(NativeEncodingIndex(right.Encoding.Kind));
        }
        return RubyValue.FromInteger(Math.Sign(result), integerClass);
    }

    private RubyValue InverseStringCompare(RubyValue receiver, RubyValue other)
    {
        var text = (RubyString)receiver.Reference!;
        // rb_exec_recursive guards the original receiver, not the operand pair.
        if (!inverseComparingStrings.Add(text))
            return nil;
        RubyValue result;
        try
        {
            result = InvokeStringProtocolComparison(other, receiver);
        }
        finally
        {
            inverseComparingStrings.Remove(text);
        }

        // Native removes its recursion guard before rb_cmpint callbacks.
        if (result.Reference == nil)
            return nil;
        var sign = StringComparisonResultSign(result);
        return RubyValue.FromInteger(-sign, integerClass);
    }

    // Native defaults shared by String's inverse/coercion protocol and Array's
    // element comparisons. Defined Ruby methods, including private overrides,
    // take precedence; missing Object/Symbol/Module defaults retain native ownership.
    private RubyValue InvokeStringProtocolComparison(RubyValue left, RubyValue right)
    {
        var lookup = GetLookupClass(left);
        var nativeOwner = left.IsInteger ? integerClass :
            left.Reference is RubyFloat ? floatClass :
            left.Reference is RubySymbol ? symbolClass :
            left.Reference is RubyModule ? moduleClass :
            IsAncestor(left.GetClass(integerClass), integerClass.Superclass!) ? integerClass.Superclass :
            IsAncestor(left.GetClass(integerClass), objectClass) ? nativeComparisonKernel : null;
        if (lookup.FindMethod("<=>") is { } comparison &&
            (nativeOwner is null || HasComparisonBeforeNativeDefault(lookup, comparison.Entry, nativeOwner)))
            return InvokeCoercionMessage(left, "<=>", [right]);
        if (left.IsInteger || left.Reference is RubyFloat)
            return StringProtocolNumericCompare(left, right);
        if (left.Reference is RubyArray array)
            return StringProtocolArrayCompare(array, right);
        if (left.Reference is RubySymbol leftSymbol && right.Reference is RubySymbol rightSymbol &&
            (leftSymbol.EncodedName is not null || rightSymbol.EncodedName is not null))
            return SymbolCompare(left, [right]);
        if (left.Reference is RubySymbol symbol)
            return right.Reference is RubySymbol otherSymbol
                ? RubyValue.FromInteger(Math.Sign(System.Text.Encoding.UTF8.GetBytes(symbol.Name).AsSpan()
                    .SequenceCompareTo(System.Text.Encoding.UTF8.GetBytes(otherSymbol.Name))), integerClass) : nil;
        if (left.Reference is RubyModule module)
        {
            if (ReferenceEquals(left.Reference, right.Reference)) return RubyValue.FromInteger(0, integerClass);
            if (right.Reference is not RubyModule otherModule) return nil;
            if (module.Ancestors().Any(entry => entry.Module == otherModule)) return RubyValue.FromInteger(-1, integerClass);
            return otherModule.Ancestors().Any(entry => entry.Module == module) ? RubyValue.FromInteger(1, integerClass) : nil;
        }
        if (nativeOwner == integerClass.Superclass)
            return NativeValueIdentity(left, right) ? RubyValue.FromInteger(0, integerClass) : nil;
        if (nativeOwner == nativeComparisonKernel)
            return NativeEqual(left, right)
                ? RubyValue.FromInteger(0, integerClass) : nil;
        return InvokeCoercionMessage(left, "<=>", [right]);
    }

    private static bool HasComparisonBeforeNativeDefault(RubyClass lookup, AncestorEntry method, RubyModule nativeOwner)
    {
        // Missing public native APIs still occupy their CRuby lookup position:
        // prepend/own/singleton overrides win, included/ancestor methods do not.
        foreach (var entry in lookup.Ancestors())
        {
            if (entry == method) return true;
            if (entry.Module == nativeOwner) return false;
        }
        return true;
    }

    private RubyValue StringProtocolNumericCompare(RubyValue left, RubyValue right)
    {
        if (left.IsInteger && right.IsInteger)
            return RubyValue.FromInteger(RubyInteger.Compare(left, right), integerClass);
        if (left.Reference is RubyFloat floating && double.IsNaN(floating.Value)) return nil;
        if (right.IsInteger || right.Reference is RubyFloat)
        {
            int? order;
            if (left.IsInteger)
                order = CompareStringProtocolIntegerFloat(left.Integer, ((RubyFloat)right.Reference!).Value);
            else if (right.IsInteger)
                order = -CompareStringProtocolIntegerFloat(right.Integer, ((RubyFloat)left.Reference!).Value);
            else
            {
                var a = ((RubyFloat)left.Reference!).Value;
                var b = ((RubyFloat)right.Reference!).Value;
                order = double.IsNaN(b) ? null : a.CompareTo(b);
            }
            return order.HasValue ? RubyValue.FromInteger(order.Value, integerClass) : nil;
        }
        if (left.Reference is RubyFloat infinity && double.IsInfinity(infinity.Value) &&
            GetLookupClass(right).FindMethod("infinite?") is not null)
        {
            var infinite = InvokeCoercionMessage(right, "infinite?", []);
            var sign = IsTruthy(infinite) ? StringComparisonResultSign(infinite) : 0;
            return RubyValue.FromInteger(infinity.Value > 0 ? (sign > 0 ? 0 : 1) : (sign < 0 ? 0 : -1), integerClass);
        }
        if (GetLookupClass(right).FindMethod("coerce") is null) return nil;
        if (coercionDepth >= MaximumCoercionDepth || !System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        coercionDepth++;
        try
        {
            var pair = InvokeCoercionMessage(right, "coerce", [left]);
            if (pair.Reference == nil) return nil;
            if (pair.Reference is not RubyArray { Count: 2 } values)
                throw ClassTypeError(-1, "coerce must return [x, y]");
            return InvokeStringProtocolComparison(values[0], values[1]);
        }
        finally { coercionDepth--; }
    }

    private RubyValue NumericCompare(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        return StringProtocolNumericCompare(receiver, arguments[0]);
    }

    private static int? CompareStringProtocolIntegerFloat(System.Numerics.BigInteger integer, double number)
    {
        if (double.IsNaN(number)) return null;
        if (double.IsPositiveInfinity(number)) return -1;
        if (double.IsNegativeInfinity(number)) return 1;
        var result = integer.CompareTo(new System.Numerics.BigInteger(number));
        return result != 0 ? result : -number.CompareTo(Math.Truncate(number));
    }

    private readonly HashSet<(RubyArray, RubyArray)> stringProtocolComparingArrays = [];

    private RubyValue StringProtocolArrayCompare(RubyArray left, RubyValue right)
    {
        if (right.Reference is not RubyArray)
        {
            if (GetLookupClass(right).FindMethod("to_ary") is null) return nil;
            var original = right;
            right = InvokeCoercionMessage(right, "to_ary", []);
            if (right.Reference == nil) return nil;
            if (right.Reference is not RubyArray)
            {
                var name = original.GetClass(integerClass).Name;
                throw ClassTypeError(-1, $"can't convert {name} to Array ({name}#to_ary gives {right.GetClass(integerClass).Name})");
            }
        }
        var other = (RubyArray)right.Reference!;
        if (ReferenceEquals(left, other)) return RubyValue.FromInteger(0, integerClass);
        if (!stringProtocolComparingArrays.Add((left, other)))
            return RubyValue.FromInteger(left.Count.CompareTo(other.Count), integerClass);
        try
        {
            var count = Math.Min(left.Count, other.Count);
            for (var i = 0; i < count; i++)
            {
                // Native ary_elt observes callback-driven shrinkage as nil.
                var a = i < left.Count ? left[i] : nil;
                var b = i < other.Count ? other[i] : nil;
                var result = InvokeStringProtocolComparison(a, b);
                if (!result.IsSmallInteger || result.SmallInteger != 0) return result;
            }
        }
        finally { stringProtocolComparingArrays.Remove((left, other)); }
        return RubyValue.FromInteger(left.Count.CompareTo(other.Count), integerClass);
    }

    private int StringComparisonResultSign(RubyValue result) => result.IsInteger ? result.Integer.Sign :
        ComparisonResultIsTrue(result, ">") ? 1 : ComparisonResultIsTrue(result, "<") ? -1 : 0;

    private bool ComparisonResultIsTrue(RubyValue result, string operation)
    {
        return IsTruthy(InvokeCoercionMessage(result, operation, [RubyValue.FromInteger(0, integerClass)]));
    }

    private static int NativeEncodingIndex(RubyEncodingKind kind) => kind switch
    {
        RubyEncodingKind.Ascii8Bit => 0,
        RubyEncodingKind.Utf8 => 1,
        RubyEncodingKind.UsAscii => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(kind))
    };
}
