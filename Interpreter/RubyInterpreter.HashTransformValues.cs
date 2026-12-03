namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashTransformValues(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "transform_values", []);
        var result = ((RubyHash)receiver.Reference!).CopyForReject(hashClass);
        result.TransformValues(value => block([value]), HashRejectInsertionError);
        return result;
    }
}
