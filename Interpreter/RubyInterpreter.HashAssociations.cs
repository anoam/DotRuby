namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashAssociation(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool byValue)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");
        var hash = (RubyHash)receiver.Reference!;
        Exception InsertionError() => new RubyRaisedException(new RubyException(runtimeErrorClass,
            "can't add a new key into hash during iteration"), -1);
        if (!byValue && hash.TryAssociationFast(arguments[0], NativeEqual, InsertionError, out var found))
            return new RubyArray(arrayClass, [arguments[0], found]);
        // Native foreach captures both references before query-directed rb_equal.
        // A truthy callback may update/remove that entry; return the captured
        // pair nevertheless. Unvisited dead slots are skipped safely.
        // Native preallocation modes and physical callback/postcheck traces
        // remain outside our stable ordered slot model.
        foreach (var (key, value) in hash.CheckedEntries(InsertionError))
        {
            if (NativeEqual(arguments[0], byValue ? value : key))
                return new RubyArray(arrayClass, [key, value]);
        }
        return nil;
    }
}
