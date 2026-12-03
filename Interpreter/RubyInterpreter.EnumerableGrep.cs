namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableGrep(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, bool match)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var pattern = arguments[0];
        var result = new RubyArray(arrayClass, []);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            if (IsTruthy(InvokeEnumerableProtocol(pattern, "===", [entry], null)) != match)
                return nil;

            // enum_yield preserves zero argc and shares the tuple passed to ===.
            if (block is not null)
                entry = values.IsEmpty ? block([]) : block([entry]);

            // A retained callback pushes into the same result after user code.
            CheckArrayMutable(result);
            result.Append(entry);
            return nil;
        });
        return result;
    }
}
