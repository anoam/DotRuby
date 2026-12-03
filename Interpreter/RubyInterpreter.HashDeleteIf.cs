namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashDeleteIf(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "delete_if", []);
        ((RubyHash)receiver.Reference!).DeleteIf(
            (key, value) => IsTruthy(block([key, value])),
            () => new RubyRaisedException(new RubyException(runtimeErrorClass,
                "can't add a new key into hash during iteration"), -1));
        return receiver;
    }
}
