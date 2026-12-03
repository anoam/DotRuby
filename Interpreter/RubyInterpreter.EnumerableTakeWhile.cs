namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableTakeWhile(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "take_while", [],
                RubyMethodEnumeratorSize.Unsized);

        var result = new RubyArray(arrayClass, []);
        var target = new object();
        var active = true;
        try
        {
            InvokeEnumerableProtocol(receiver, "each", [], values =>
            {
                values = RubyMethod.StripKeywords(values);
                if (!IsTruthy(block(values)))
                {
                    if (!active)
                        throw LocalJumpError("unexpected break");
                    throw new EnumerableIterationStop(target);
                }

                // Ensure and retained yields still run the predicate after an earlier stop.
                RubyValue entry = values.Length switch
                {
                    0 => nil,
                    1 => values[0],
                    _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
                };
                CheckArrayMutable(result);
                result.Append(entry);
                return nil;
            });
        }
        catch (EnumerableIterationStop stop) when (ReferenceEquals(stop.Target, target))
        {
        }
        finally
        {
            active = false;
        }
        return result;
    }
}
