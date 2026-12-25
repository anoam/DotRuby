namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashDeleteIf(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "delete_if", []);
        FilterHashEntries((RubyHash)receiver.Reference!, block, removeTruthy: true,
            () => new RubyRaisedException(new RubyException(runtimeErrorClass,
                "can't add a new key into hash during iteration"), -1));
        return receiver;
    }
}
