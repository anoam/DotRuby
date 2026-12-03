namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashInvert(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var source = (RubyHash)receiver.Reference!;
        var result = RubyHash.CreateWithSize(hashClass, StringHashKeysEqual, source.Count);
        Exception InsertionError() => new RubyRaisedException(new RubyException(runtimeErrorClass,
            "can't add a new key into hash during iteration"), -1);
        foreach (var (key, value) in source.CheckedEntries(InsertionError))
            result.Set(value, key);
        return result;
    }
}
