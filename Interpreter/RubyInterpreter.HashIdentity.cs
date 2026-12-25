namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashCompareByIdentity(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        var hash = (RubyHash)receiver.Reference!;
        if (hash.ComparesByIdentity)
            return receiver;
        CheckHashMutable(hash, block);
        hash.CompareByIdentity(() =>
            new RubyRaisedException(new RubyException(runtimeErrorClass,
                "compare_by_identity during iteration"), -1));
        return receiver;
    }
}
