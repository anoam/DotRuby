namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayKeepDeleteIf(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string methodName, bool keep)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, methodName, []);

        // Native keep_if enters public select!, but delete_if enters INTERNAL
        // ary_reject_bang: frozen validation without an initial borrowed detach.
        // The adapter only inverts normal truthiness, preserving block controls.
        ArrayFilterInPlace(receiver, keep ? block : values => Boolean(!IsTruthy(block(values))),
            detachInitially: keep);
        return receiver;
    }
}
