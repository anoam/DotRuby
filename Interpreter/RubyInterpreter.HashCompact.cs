namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashCompact(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        // rb_hash_dup preserves nominal class, shallow ivars, defaults and
        // captured hashes, without singleton methods or Ruby copy helpers.
        var result = ((RubyHash)receiver.Reference!).Copy();
        result.RemoveNilValues(nil);
        return result;
    }

    private RubyValue HashCompactBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);
        var hash = (RubyHash)receiver.Reference!;
        CheckHashMutable(hash, block);
        return hash.RemoveNilValues(nil) ? receiver : nil;
    }
}
