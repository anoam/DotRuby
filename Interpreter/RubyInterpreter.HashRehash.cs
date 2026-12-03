namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashRehash(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        ((RubyHash)receiver.Reference!).Rehash(
            () => new RubyRaisedException(new RubyException(runtimeErrorClass, "rehash during iteration"), -1),
            () => new RubyRaisedException(new RubyException(runtimeErrorClass,
                "can't add a new key into hash during iteration"), -1));
        return receiver;
    }
}
