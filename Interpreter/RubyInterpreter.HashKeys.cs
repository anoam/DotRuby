using System.Numerics;
using System.Runtime.CompilerServices;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly RubyMethod basicObjectHash;
    private readonly HashSet<RubyObject> hashingObjectKeys = new(ReferenceEqualityComparer.Instance);
    private readonly CatchScope objectHashCatch = new(default, null);

    private bool UsesObjectKeyProtocol(RubyValue key) =>
        key.Reference is RubyRational or RubyModule or RubyException ||
        key.Reference is { } obj && obj.GetType() == typeof(RubyObject) &&
        obj != nil && obj != rubyTrue && obj != rubyFalse;

    private ulong? OtherKeyHash(RubyValue key)
    {
        var obj = key.Reference;
        if (obj == nil || obj == rubyTrue || obj == rubyFalse)
            return RubyHash.CaptureSmallHash(RuntimeHelpers.GetHashCode(obj));
        if (!UsesObjectKeyProtocol(key))
            return null;

        // obj_any_hash calls a basic Kernel#hash directly before applying the
        // outer recursion guard to other methods. In particular a callback can
        // restore the built-in method before querying its own key.
        if (obj!.LookupClass.FindMethod("hash") is { } method && method.Method.HasSameImplementation(basicObjectHash))
            return RubyHash.CaptureSmallHash(RuntimeHelpers.GetHashCode(obj));

        var outermost = hashingObjectKeys.Count == 0;
        if (!hashingObjectKeys.Add(obj))
            throw new ThrowExit(objectHashCatch, nil);
        RubyValue result;
        try { result = InvokeRangeMethod(key, "hash", [], null, null, null, null, initializeArityError: true); }
        catch (ThrowExit exit) when (outermost && ReferenceEquals(exit.Target, objectHashCatch))
        {
            result = RubyValue.FromInteger(0, integerClass);
        }
        finally { hashingObjectKeys.Remove(obj); }

        // The guard covers the hash call, not conversion. CRuby 3.3.14 x86-64
        // packs the low magnitude bits of a Bignum with the original sign.
        var code = StrictToInteger(result, null);
        if (code.IsSmallInteger)
            return RubyHash.CaptureSmallHash(code.SmallInteger);
        var number = code.Integer;
        var hash = (long)(BigInteger.Abs(number) & ~RubyHash.MinimumHash);
        if (number.Sign < 0)
            hash |= RubyHash.MinimumHash;
        return RubyHash.CaptureSmallHash(hash);
    }

    private bool HashKeyEql(RubyValue query, RubyValue stored) =>
        NativeEql(query, stored, initializeArityError: true);
}
