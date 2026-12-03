namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayAt(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        // rb_ary_at shares the scalar NUM2LONG/live-entry protocol already
        // used by Array#dig, without invoking the overridable Array#[].
        return DigArrayEntry(receiver, arguments[0]);
    }
}
