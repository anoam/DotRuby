namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayCompact(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");

        // rb_ary_dup allocates a fresh base container without Ruby dup or
        // compact! dispatch, even when the source is frozen or nil-free.
        var result = new RubyArray(arrayClass, ((RubyArray)receiver.Reference!).Elements.ToArray())
            .WithNativeCapacity(((RubyArray)receiver.Reference!).Count);
        result.Compact(nil);
        return result;
    }

    private RubyValue ArrayCompactBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        // Fixed native registration checks arity before entering array.c.
        if (!arguments.IsEmpty)
            throw ArrayMutationArityError(arguments.Length, "0", block);
        CheckArrayMutable(receiver, block);
        return ((RubyArray)receiver.Reference!).Compact(nil) ? receiver : nil;
    }
}
