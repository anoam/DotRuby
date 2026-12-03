namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashFetchValues(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        var result = new RubyValue[arguments.Length];
        // rb_hash_fetch_values calls native fetch with one key at a time and
        // the original block. Each lookup observes the live receiver, without
        // Ruby helper dispatch, defaults, warning, or a checked iteration scope.
        for (var i = 0; i < arguments.Length; i++)
            result[i] = HashFetch(receiver, arguments.Slice(i, 1), block, owner, sourceContext, definitionPolicy);
        return new RubyArray(arrayClass, result).WithNativeCapacity(result.Length);
    }
}
