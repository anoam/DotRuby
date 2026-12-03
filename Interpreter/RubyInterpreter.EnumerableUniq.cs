namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableUniq(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");

        var entries = new RubyHash(hashClass, StringHashKeysEqual);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            var key = block is null ? entry : block(values);
            entries.UpdateDirectEntry(key, (existing, value) => existing ? value : entry,
                HashRepresentationChangedDuringIteration, checkRepresentation: true);
            return nil;
        });

        // Take the intrinsic Hash values snapshot before resetting the table
        // that an escaped each callback can still reach.
        var result = HashEntryArray(entries, [], 1);
        entries.Clear();
        return result;
    }
}
