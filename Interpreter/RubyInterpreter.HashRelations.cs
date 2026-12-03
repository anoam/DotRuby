namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashRelation(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        bool reverse, bool proper)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        // Native converts even when the eventual size gate rejects the pair.
        // >= and > walk the converted argument, including its value callbacks.
        var other = StrictHashConversion(arguments[0]);
        var self = (RubyHash)receiver.Reference!;
        var subset = reverse ? other : self;
        var superset = reverse ? self : other;
        if (proper ? subset.Count >= superset.Count : subset.Count > superset.Count)
            return rubyFalse;
        foreach (var (key, value) in subset.CheckedEntries(HashRejectInsertionError))
        {
            // No mode gate or self shortcut: membership follows the target's
            // table mode. Capture the subset value before default-free lookup.
            if (!superset.TryGet(key, out var otherValue) || !NativeEqual(value, otherValue))
                return rubyFalse;
        }
        // Native has no post-callback size or comparison-mode check.
        return rubyTrue;
    }
}
