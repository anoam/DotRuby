namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    // rb_hash_aref semantics belong to Ruby reads, not internal Get/TryGet:
    // keyword/pattern/membership/fetch/delete consumers must never run defaults.
    private RubyValue HashAref(RubyValue receiver, RubyValue key)
    {
        var value = ((RubyHash)receiver.Reference!).Get(key);
        return value.IsUnset ? InvokeCoercionMessage(receiver, "default", [key]) : value;
    }

    private RubyValue HashValuesAt(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var result = new RubyValue[arguments.Length];
        // Each native lookup observes the live receiver after the previous
        // callback, bypassing Ruby [] and preserving the original key object.
        for (var i = 0; i < arguments.Length; i++)
            result[i] = HashAref(receiver, arguments[i]);
        return new RubyArray(arrayClass, result).WithNativeCapacity(result.Length);
    }
}
