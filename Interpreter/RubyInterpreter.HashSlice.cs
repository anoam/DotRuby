namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashSlice(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var source = (RubyHash)receiver.Reference!;
        // Native bypasses every query for an initially empty source. Otherwise
        // the argument count, not the number of hits, selects the initial phase.
        var result = RubyHash.CreateWithSize(hashClass, StringHashKeysEqual,
            source.Count == 0 ? 0 : arguments.Length);
        if (source.ComparesByIdentity)
            result.CompareByIdentity(() => new InvalidOperationException());
        if (source.Count == 0)
            return result;
        foreach (var key in arguments)
            if (source.TryGet(key, out var value))
                // Insert the original query, preserving its normal snapshot or
                // subclass identity semantics rather than copying the source key.
                result.Set(key, value);
        return result;
    }
}
