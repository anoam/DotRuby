using System.Numerics;
using DotRuby.Core;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly List<(RubyValue Dividend, RubyValue Divisor)> dividingNumericPairs = [];

    private RubyValue EnumerableEachSlice(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var keywords = !arguments.IsEmpty &&
            arguments[^1].Reference is RubyHash { IsKeywordArguments: true, Count: > 0 };
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var count = arguments[0];
        var length = EnumerableEachSliceLength(count);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_slice", [count],
                RubyMethodEnumeratorSize.EnumerableEachSlice) { OriginalKeywords = keywords };

        var size = CheckNativeProtocol(receiver, "size", [], refreshDirectLookup: true);
        // FIX2ULONG accepts a negative Fixnum, but its unsigned value cannot clamp a positive length.
        if (size.IsSmallInteger && size.SmallInteger >= 0)
            length = Math.Min(length, size.SmallInteger);
        if (length > long.MaxValue / sizeof(long))
            throw ArgumentError("array size too big");

        var slice = new RubyArray(arrayClass, []).WithNativeCapacity(length);
        var recycle = block.Target is BytecodeBlockInvocation { Arity: 0 or > 1 };
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            var current = slice;
            var entry = EnumerableMinEntry(values);
            CheckArrayMutable(current);
            current.Append(entry);
            if (current.Count != length)
                return nil;

            var result = block([current]);
            // A transfer skips this update. The callback can also outlive the final yield.
            if (recycle)
            {
                CheckArrayMutable(current);
                current.Clear();
            }
            else
                slice = new RubyArray(arrayClass, []).WithNativeCapacity(length);
            return result;
        });
        if (slice.Count != 0)
            block([slice]);
        return receiver;
    }

    private long EnumerableEachSliceLength(RubyValue count)
    {
        var length = ConvertToNativeLong(count, checkConversionProtocol: true);
        return length > 0 ? length : throw ArgumentError("invalid slice size");
    }

    private RubyValue EnumerableEachSliceSize(RubyMethodEnumerator enumerator)
    {
        var length = EnumerableEachSliceLength(enumerator.Arguments[0]);
        var size = CheckNativeProtocol(enumerator.Receiver, "size", [], refreshDirectLookup: true);
        if (size.IsUnset || size.HasSameIdentity(nil))
            return nil;
        if (size.Reference is RubyFloat && IsTruthy(InvokeCoercionMessage(size, "infinite?", [])))
            return size;

        var delta = RubyValue.FromInteger(length - 1, integerClass);
        var adjusted = size.IsInteger
            ? RubyValue.FromInteger(size.Integer + delta.Integer, integerClass)
            : InvokeCoercionMessage(size, "+", [delta]);
        if (adjusted.IsInteger)
            return RubyValue.FromInteger(IntegerMath.DivMod(adjusted.Integer, length).Quotient, integerClass);

        var divisor = RubyValue.FromInteger(length, integerClass);
        var lookup = GetLookupClass(adjusted);
        var numeric = floatClass.Superclass!;
        if (lookup.FindMethod("div") is not null || !IsAncestor(lookup, numeric))
            return InvokeCoercionMessage(adjusted, "div", [divisor]);

        var quotient = NativeNumericDivQuotient(adjusted, divisor);
        var quotientLookup = GetLookupClass(quotient);
        if (quotientLookup.FindMethod("floor") is not null || !IsAncestor(quotientLookup, numeric))
            return InvokeCoercionMessage(quotient, "floor", []);
        return NativeNumericFloor(quotient);
    }

    private RubyValue NativeNumericFloor(RubyValue quotient)
    {
        if (quotient.IsInteger)
            return quotient;

        // Numeric#floor converts through to_f, then calls the native Float floor body.
        var number = ((RubyFloat)NumericCoercionFloat(quotient).Reference!).Value;
        if (!double.IsFinite(number))
            throw new RubyRaisedException(new RubyException(floatDomainErrorClass, RubyFloatClass.Format(number)), -1);
        return RubyValue.FromInteger(new BigInteger(Math.Floor(number)), integerClass);
    }

    private RubyValue NativeNumericDivQuotient(RubyValue dividend, RubyValue divisor, bool dispatchMissing = false)
    {
        if (NativeEqual(RubyValue.FromInteger(0, integerClass), divisor))
            throw new RubyRaisedException(new RubyException(zeroDivisionErrorClass, "divided by 0"), -1);

        // num_funcall1 guards only the dynamic /, keyed by the ordered VALUE pair.
        foreach (var pair in dividingNumericPairs)
            if (NativeValueIdentity(pair.Dividend, dividend) && NativeValueIdentity(pair.Divisor, divisor))
                throw new RubyRaisedException(new RubyException(nameErrorClass,
                    ConvertToString(dividend).Value + "/" + ConvertToString(divisor).Value), -1);

        dividingNumericPairs.Add((dividend, divisor));
        try
        {
            return dispatchMissing
                ? InvokeEnumerableProtocol(dividend, "/", [divisor], null)
                : InvokeCoercionMessage(dividend, "/", [divisor]);
        }
        finally { dividingNumericPairs.RemoveAt(dividingNumericPairs.Count - 1); }
    }
}
