namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private int hashEqualityDepth;

    private RubyValue HashEquals(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool eql)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var other = arguments[0];
        if (receiver.HasSameIdentity(other))
            return rubyTrue;
        if (other.Reference is not RubyHash right)
        {
            if (eql)
                return RangeRespondsTo(other, "to_hash") ? ReverseNativeEqual(other, receiver, eql: true) : rubyFalse;
            // rb_respond_to is a public capability probe, never a conversion.
            // General custom reflection hooks retain their existing bounds.
            return GetLookupClass(other).FindMethod("to_hash") is { IsPrivate: false }
                ? ReverseNativeEqual(other, receiver) : rubyFalse;
        }

        var left = (RubyHash)receiver.Reference!;
        if (left.Count != right.Count)
            return rubyFalse;
        if (left.Count == 0)
            return rubyTrue;
        if (left.ComparesByIdentity != right.ComparesByIdentity)
            return rubyFalse;
        var pair = new EqualityPair(receiver, other);
        var active = eql ? eqlPairs : equalPairs;
        if (!active.Add(pair))
            return rubyTrue;
        if (!eql) hashEqualityDepth++;
        try
        {
            // Distinct acyclic payloads can also recurse entirely through
            // native delegates, without entering another bytecode frame. The ==
            // SendMessage path also needs space for repeated Ruby error dispatch.
            if ((!eql && hashEqualityDepth > MaximumCoercionDepth) ||
                !System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
                throw SystemStackError();
            Exception InsertionError() => new RubyRaisedException(new RubyException(runtimeErrorClass,
                "can't add a new key into hash during iteration"), -1);
            foreach (var (key, value) in left.CheckedEntries(InsertionError))
            {
                // Default-free RHS table lookup; capture both values before ==.
                // Unlike Array ==, native Hash == has no post-callback size test.
                if (!right.TryGet(key, out var otherValue) || !(eql ? NativeEql(value, otherValue) : NativeEqual(value, otherValue)))
                    return rubyFalse;
            }
            return rubyTrue;
        }
        finally
        {
            if (!eql) hashEqualityDepth--;
            active.Remove(pair);
        }
    }
}
