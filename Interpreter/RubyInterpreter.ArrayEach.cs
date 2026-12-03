namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayEach(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each", []);

        var array = (RubyArray)receiver.Reference!;
        for (var i = 0; i < array.Count; i++)
            block([array[i]]);

        return receiver;
    }
}
