namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayTakeWhile(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "take_while", [],
                RubyMethodEnumeratorSize.Unsized);

        var source = (RubyArray)receiver.Reference!;
        var count = 0;
        // array.c scans live indexed values, then takes from the CURRENT source.
        // Even the stopping callback can rewrite or shrink the returned prefix.
        for (; count < source.Count; count++)
            if (!IsTruthy(block([source[count]])))
                break;
        return ArrayTake(receiver, [RubyValue.FromInteger(count, integerClass)]);
    }
}
