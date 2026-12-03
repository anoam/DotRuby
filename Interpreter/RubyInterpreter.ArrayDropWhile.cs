namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayDropWhile(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "drop_while", [],
                RubyMethodEnumeratorSize.Unsized);

        var source = (RubyArray)receiver.Reference!;
        var count = 0;
        // array.c scans live indexed values, then drops from the CURRENT source.
        // The stopping callback can rewrite the tail or shrink below this count.
        for (; count < source.Count; count++)
            if (!IsTruthy(block([source[count]])))
                break;
        return ArrayDrop(receiver, [RubyValue.FromInteger(count, integerClass)]);
    }
}
