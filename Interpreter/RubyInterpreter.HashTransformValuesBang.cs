namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashTransformValuesBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "transform_values!", []);
        ((RubyHash)receiver.Reference!).TransformValues(value => block([value]), HashRejectInsertionError);
        return receiver;
    }
}
