namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashTransformKeys(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        // Conversion precedes allocation and the empty-source shortcut. Actual
        // Hash objects bypass even an overridden to_hash method.
        var mapping = arguments.IsEmpty ? null : StrictHashConversion(arguments[0]);
        if (arguments.IsEmpty && block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "transform_keys", []);
        // Native rb_hash_new starts in AR, independently of source count/phase.
        var result = new RubyHash(hashClass, StringHashKeysEqual);
        foreach (var (key, value) in ((RubyHash)receiver.Reference!).CheckedEntries(HashRejectInsertionError))
        {
            var newKey = mapping is not null && mapping.TryGet(key, out var mapped)
                ? mapped : block is not null ? block([key]) : key;
            result.Set(newKey, value);
        }
        return result;
    }

    private RubyHash StrictHashConversion(RubyValue value)
    {
        if (value.Reference is RubyHash actual)
            return actual;
        var name = value.GetClass(integerClass).Name;
        if (GetLookupClass(value).FindMethod("to_hash") is null)
        {
            var display = value.Reference == nil ? "nil" : value.Reference == rubyTrue ? "true" :
                value.Reference == rubyFalse ? "false" : name;
            throw ClassTypeError(-1, $"no implicit conversion of {display} into Hash");
        }
        var converted = InvokeCoercionMessage(value, "to_hash", []);
        if (converted.Reference is not RubyHash result)
            throw ClassTypeError(-1,
                $"can't convert {name} to Hash ({name}#to_hash gives {converted.GetClass(integerClass).Name})");
        return result;
    }
}
