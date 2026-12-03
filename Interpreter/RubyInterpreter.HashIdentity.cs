namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashCompareByIdentity(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        ((RubyHash)receiver.Reference!).CompareByIdentity(() =>
            new RubyRaisedException(new RubyException(runtimeErrorClass,
                "compare_by_identity during iteration"), -1));
        return receiver;
    }
}
