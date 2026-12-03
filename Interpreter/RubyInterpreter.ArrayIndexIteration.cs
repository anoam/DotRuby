namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayEachIndex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_index", []);

        var array = (RubyArray)receiver.Reference!;
        for (var i = 0; i < array.Count; i++)
            block([RubyValue.FromInteger(i, integerClass)]);

        return receiver;
    }

    private RubyValue ArrayReverseEach(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "reverse_each", []);

        var array = (RubyArray)receiver.Reference!;
        var cursor = array.Count;
        while (cursor > 0)
        {
            block([array[--cursor]]);
            if (array.Count < cursor)
                cursor = array.Count;
        }

        return receiver;
    }
}
