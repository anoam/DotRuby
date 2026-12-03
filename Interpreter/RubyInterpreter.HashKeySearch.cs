namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashKey(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        Exception InsertionError() => new RubyRaisedException(new RubyException(runtimeErrorClass,
            "can't add a new key into hash during iteration"), -1);
        foreach (var (key, value) in ((RubyHash)receiver.Reference!).CheckedEntries(InsertionError))
        {
            // rb_hash_key retains the captured key even when equality removes
            // its entry, clears the receiver or mutates the key itself.
            if (NativeEqual(value, arguments[0]))
                return key;
        }
        return nil;
    }
}
