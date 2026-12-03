namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ObjectInstanceOf(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        Boolean(receiver.GetClass(integerClass) == RequireClassOrModule(arguments));

    private RubyValue ObjectKindOf(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var ancestor = RequireClassOrModule(arguments);
        return Boolean(IsAncestor(GetLookupClass(receiver), ancestor));
    }

    private RubyModule RequireClassOrModule(ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        return arguments[0].Reference as RubyModule ?? throw ClassTypeError(-1, "class or module required");
    }
}
