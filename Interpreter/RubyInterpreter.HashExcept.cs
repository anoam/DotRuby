namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashExcept(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        // Native deletes from its captured private table, so query callbacks
        // can replace the source without invalidating result entries.
        var result = ((RubyHash)receiver.Reference!).CopyForReject(hashClass);
        foreach (var key in arguments)
            result.TryDelete(key, out _);
        return result;
    }
}
