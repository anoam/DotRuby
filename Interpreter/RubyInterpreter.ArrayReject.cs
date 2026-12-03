namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayReject(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "reject", []);

        var source = (RubyArray)receiver.Reference!;
        var result = new RubyArray(arrayClass, []);
        for (var i = 0; i < source.Count; i++)
        {
            // Unlike select, reject retains the value captured BEFORE yielding.
            var element = source[i];
            if (!IsTruthy(block([element])))
                result.Append(element);
        }
        return result;
    }

    private RubyValue ArrayRejectBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "reject!", []);

        // The original delegate owns block bindings and control targets. This
        // adapter only inverts its normal return; it creates no Ruby call frame.
        return ArraySelectBang(receiver, arguments,
            values => Boolean(!IsTruthy(block(values))), "reject!");
    }
}
