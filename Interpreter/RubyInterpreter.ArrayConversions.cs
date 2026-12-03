namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayToA(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var source = (RubyArray)receiver.Reference!;
        // rb_obj_class ignores an eigenclass. Subclass conversion copies only
        // the logical payload references into a fresh base Array.
        if (source.Class == arrayClass) return receiver;
        var copy = new RubyArray(arrayClass, []).WithNativeCapacity(source.Count);
        copy.ReplaceFromArray(source);
        return copy;
    }

    private RubyValue ArrayToAry(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        return receiver;
    }
}
