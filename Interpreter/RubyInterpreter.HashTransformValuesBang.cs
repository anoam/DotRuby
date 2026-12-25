namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashTransformValuesBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "transform_values!", []);
        var hash = (RubyHash)receiver.Reference!;
        CheckHashMutable(hash, block);
        hash.TransformValues(value =>
        {
            var replacement = block([value]);
            CheckHashMutable(hash, block);
            return replacement;
        }, HashRejectInsertionError);
        return receiver;
    }
}
