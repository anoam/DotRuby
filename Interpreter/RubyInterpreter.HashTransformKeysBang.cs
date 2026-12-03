namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashTransformKeysBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        var mapping = arguments.IsEmpty ? null : StrictHashConversion(arguments[0]);
        if (arguments.IsEmpty && block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "transform_keys!", []);
        var hash = (RubyHash)receiver.Reference!;
        // Native captures every original pair before any lookup or block. End
        // this traversal before processing: callbacks may freely mutate hash.
        var pairs = hash.CheckedEntries(HashRejectInsertionError).ToArray();
        var newKeys = new RubyHash(hashClass, StringHashKeysEqual);
        foreach (var (key, value) in pairs)
        {
            var newKey = mapping is not null && mapping.TryGet(key, out var mapped)
                ? mapped : block is not null ? block([key]) : key;
            // Tracking uses normal keys even for identity receivers. A key
            // already produced must survive a later original-key deletion.
            if (!newKeys.TryGet(key, out _))
                hash.TryDelete(key, out _);
            hash.Set(newKey, value);
            newKeys.Set(newKey, nil);
        }
        return receiver;
    }
}
