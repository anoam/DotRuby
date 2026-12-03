namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableDropWhile(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "drop_while", [],
                RubyMethodEnumeratorSize.Unsized);

        var result = new RubyArray(arrayClass, []);
        var dropping = true;
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            if (dropping && !IsTruthy(values.IsEmpty ? block([]) : block([entry])))
                dropping = false;

            // The predicate can invoke this callback again and end the drop phase.
            if (!dropping)
            {
                CheckArrayMutable(result);
                result.Append(entry);
            }
            return nil;
        });
        return result;
    }
}
