namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayCompare(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        // Share the native paired recursion guard with String's inverse
        // comparison protocol, including optional to_ary before self identity.
        return StringProtocolArrayCompare((RubyArray)receiver.Reference!, arguments[0]);
    }
}
