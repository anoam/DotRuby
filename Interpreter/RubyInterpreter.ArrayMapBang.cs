namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayMapBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string methodName)
    {
        if (!arguments.IsEmpty)
            throw ArrayMutationArityError(arguments.Length, "0", block);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, methodName, []);

        CheckArrayMutable(receiver, block);
        var source = (RubyArray)receiver.Reference!;
        source.PrepareForWrite();
        for (var i = 0; i < source.Count; i++)
        {
            var element = source[i];
            var value = block([element]);
            // Native rb_ary_store rechecks frozen state and restores this index
            // even if the callback shrank the source, filling any gap with nil.
            CheckArrayMutable(receiver, block);
            source.Store(i, value, nil);
        }
        return receiver;
    }
}
