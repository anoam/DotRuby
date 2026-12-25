namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayKeepDeleteIf(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string methodName, bool keep)
    {
        if (!arguments.IsEmpty)
            throw ArrayMutationArityError(arguments.Length, "0", block);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, methodName, []);

        // Native keep_if enters public select!, but delete_if enters INTERNAL
        // ary_reject_bang: frozen validation without an initial borrowed detach.
        ArrayFilterInPlace(receiver, block, keep, detachInitially: keep);
        return receiver;
    }
}
