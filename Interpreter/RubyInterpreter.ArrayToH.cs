namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayToH(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var source = (RubyArray)receiver.Reference!;
        var result = RubyHash.CreateWithSize(hashClass, StringHashKeysEqual, source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            var element = source[i];
            if (block is not null)
                element = block([element]);
            var pair = OptionalArrayReplacement(element);
            if (pair is null)
                throw ClassTypeError(-1, $"wrong element type {element.GetClass(integerClass).Name} at {i} (expected array)");
            if (pair.Count != 2)
                throw ArgumentError($"wrong array length at {i} (expected 2, was {pair.Count})");
            // Capture both values before String-key eql? can mutate the pair/source.
            var key = pair[0];
            var value = pair[1];
            result.Set(key, value);
        }
        return result;
    }
}
