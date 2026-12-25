namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashRehash(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        var hash = (RubyHash)receiver.Reference!;
        if (hash.IsCheckedIterationActive)
            throw CreateBinaryMessageError(runtimeErrorClass, "rehash during iteration", block);
        CheckHashMutable(hash, block);
        hash.Rehash(
            () => new RubyRaisedException(new RubyException(runtimeErrorClass,
                "can't add a new key into hash during iteration"), -1));
        return receiver;
    }
}
