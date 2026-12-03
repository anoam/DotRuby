namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayMap(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, string methodName)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, methodName, []);

        var source = (RubyArray)receiver.Reference!;
        var result = new RubyArray(arrayClass, []).WithNativeCapacity(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            // Capture one element before yielding; callbacks can replace, shrink
            // or grow the source, and the next iteration reads its live Count.
            var element = source[i];
            result.Append(block([element]));
        }
        return result;
    }
}
