namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableReverseEach(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        var keywords = !arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } hash
            ? hash : null;
        if (keywords is { Count: 0 })
        {
            // A native call drops an empty keyword splat before saving argc/argv.
            keywords.ClearKeywordFlag();
            arguments = arguments[..^1];
            keywords = null;
        }

        if (block is null)
        {
            keywords?.ClearKeywordFlag();
            return new RubyMethodEnumerator(enumeratorClass, receiver, "reverse_each", arguments.ToArray(),
                RubyMethodEnumeratorSize.EnumerableSizeWithArguments) { OriginalKeywords = keywords is not null };
        }

        var entries = EnumerableToArray(receiver, arguments, null);
        ArrayReverseEach(entries, [], block);
        return receiver;
    }
}
