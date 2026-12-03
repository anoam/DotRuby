namespace DotRuby.Interpreter;

// The bounded method iterator returned by supported collection methods. This does not implement
// general Enumerator construction or external next/peek iteration.
internal enum RubyMethodEnumeratorSize { LiveCollection, Unsized, LiveStringBytes, LiveStringCharacters, ArrayCombination, ArrayRepeatedCombination, ArrayPermutation, ArrayRepeatedPermutation, ArrayCycle, EnumerableSize, EnumerableSizeWithArguments, EnumerableEachSlice, EnumerableEachCons, EnumerableCycle, RangeSize }

internal sealed class RubyMethodEnumerator(RubyClass type, RubyValue receiver,
    string methodName, RubyValue[] arguments,
    RubyMethodEnumeratorSize sizePolicy = RubyMethodEnumeratorSize.LiveCollection) : RubyObject(type)
{
    internal RubyMethodEnumeratorSize SizePolicy { get; } = sizePolicy;
    internal RubyValue Receiver { get; } = receiver;
    internal string MethodName { get; } = methodName;
    internal RubyValue[] Arguments { get; } = arguments;
    // Native Enumerator stores kw_splat separately from its argument values.
    // A replay can turn the same Hash positional without losing that state.
    internal bool OriginalKeywords { get; init; }

    internal RubyMethodEnumerator WithArguments(ReadOnlySpan<RubyValue> additional)
    {
        var combined = new RubyValue[Arguments.Length + additional.Length];
        Arguments.CopyTo(combined, 0);
        additional.CopyTo(combined.AsSpan(Arguments.Length));
        // Added each arguments discard the native size callback, including
        // policies whose original method arguments are nonempty.
        var copy = new RubyMethodEnumerator(Class, Receiver, MethodName, combined,
            SizePolicy is RubyMethodEnumeratorSize.ArrayCombination or RubyMethodEnumeratorSize.ArrayRepeatedCombination or
                RubyMethodEnumeratorSize.ArrayPermutation or RubyMethodEnumeratorSize.ArrayRepeatedPermutation or
                RubyMethodEnumeratorSize.ArrayCycle or RubyMethodEnumeratorSize.EnumerableSize or
                RubyMethodEnumeratorSize.EnumerableSizeWithArguments or RubyMethodEnumeratorSize.EnumerableEachSlice or
                RubyMethodEnumeratorSize.EnumerableEachCons or RubyMethodEnumeratorSize.EnumerableCycle or
                RubyMethodEnumeratorSize.RangeSize
                ? RubyMethodEnumeratorSize.Unsized : SizePolicy);
        CopyInstanceVariablesTo(copy);
        return copy;
    }
}
