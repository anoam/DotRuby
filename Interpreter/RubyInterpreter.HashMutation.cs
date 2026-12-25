namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private void CheckHashMutable(RubyHash hash, RubyBlock? block = null)
    {
        if (hash.IsFrozen)
            throw FrozenWriteError(hash, block, -1);
    }

    private void SetHashEntry(RubyHash hash, RubyValue key, RubyValue value, RubyBlock? block)
    {
        CheckHashMutable(hash, block);
        hash.MergeEntry(key, value, null, null,
            writeError: block is not null && hash.IsCheckedIterationActive ? () => HashInsertionError(block) : null,
            frozenWriteError: () => FrozenWriteError(hash, block, -1));
    }

    private void FilterHashEntries(RubyHash hash, RubyBlock block, bool removeTruthy, Func<Exception> insertionError)
    {
        CheckHashMutable(hash, block);
        hash.DeleteIf((key, value) =>
        {
            var remove = IsTruthy(block([key, value])) == removeTruthy;
            if (remove)
                CheckHashMutable(hash, block);
            return remove;
        }, insertionError);
    }
}
