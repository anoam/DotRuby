namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashHasValue(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        Exception InsertionError() => new RubyRaisedException(new RubyException(runtimeErrorClass,
            "can't add a new key into hash during iteration"), -1);
        foreach (var (_, value) in ((RubyHash)receiver.Reference!).CheckedEntries(InsertionError))
        {
            // rb_hash_search_value compares the captured stored value to the
            // query. A truthy callback remains a hit even after deleting itself.
            if (NativeEqual(value, arguments[0]))
                return rubyTrue;
        }
        return rubyFalse;
    }
}
