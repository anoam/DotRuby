namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashTransformKeysBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 0..1)", block);
        var mapping = arguments.IsEmpty ? null : StrictHashConversion(arguments[0]);
        if (arguments.IsEmpty && block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "transform_keys!", []);
        var hash = (RubyHash)receiver.Reference!;
        CheckHashMutable(hash, block);
        // Native captures every original pair before any lookup or block. End
        // this traversal before processing: callbacks may freely mutate hash.
        var pairs = hash.CheckedEntries(HashRejectInsertionError).ToArray();
        var newKeys = new RubyHash(hashClass, hashKeyMethods);
        foreach (var (key, value) in pairs)
        {
            var newKey = mapping is not null && mapping.TryGet(key, out var mapped)
                ? mapped : block is not null ? block([key]) : key;
            // Tracking uses normal keys even for identity receivers. A key
            // already produced must survive a later original-key deletion.
            if (!newKeys.TryGet(key, out _))
                hash.TryDelete(key, out _);
            SetHashEntry(hash, newKey, value, block);
            newKeys.Set(newKey, nil);
        }
        return receiver;
    }
}
