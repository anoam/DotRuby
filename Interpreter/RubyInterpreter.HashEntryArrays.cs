namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashEntryArray(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, int part)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var hash = (RubyHash)receiver.Reference!;
        var result = new RubyValue[hash.Count];
        var index = 0;
        // Reading entries and allocating base Arrays cannot invoke Ruby callbacks.
        // Preserve stored references, including repeated keys and cyclic values.
        foreach (var (key, value) in hash.Entries)
            result[index++] = part switch
            {
                0 => key,
                1 => value,
                _ => new RubyArray(arrayClass, [key, value])
            };
        return new RubyArray(arrayClass, result).WithNativeCapacity(result.Length);
    }
}
