namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableToHash(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        // enum_hashify_into uses rb_block_call WITHOUT keyword forwarding.
        // The native method wrapper has already made caller kwargs positional.
        var result = new RubyHash(hashClass, StringHashKeysEqual);
        InvokeEnumerableProtocol(receiver, "each", arguments, values =>
        {
            // rb_yield_values2 forwards argc/argv, not the keyword call flag.
            // An empty keyword splat contributes no yielded argument.
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = block is not null ? block(values) : values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            var converted = entry.Reference is RubyArray ? entry : CheckNativeProtocol(entry, "to_ary", []);
            if (converted.IsUnset || converted.HasSameIdentity(nil))
            {
                // rb_builtin_class_name uses literal names for special values.
                var name = entry.Reference == nil ? "nil" : entry.Reference == rubyTrue ? "true" :
                    entry.Reference == rubyFalse ? "false" : entry.GetClass(integerClass).Name;
                throw ClassTypeError(-1, $"wrong element type {name} (expected array)");
            }
            if (converted.Reference is not RubyArray pair)
            {
                var name = entry.GetClass(integerClass).Name;
                throw ClassTypeError(-1,
                    $"can't convert {name} to Array ({name}#to_ary gives {converted.GetClass(integerClass).Name})");
            }
            if (pair.Count != 2)
                throw ArgumentError($"element has wrong array length (expected 2, was {pair.Count})");
            // rb_hash_set_pair captures both references before rb_hash_aset.
            // Conversion and length validation precede the frozen guard.
            var key = pair[0];
            var value = pair[1];
            CheckHashMutable(result);
            result.Set(key, value);
            return result;
        });
        return result;
    }
}
