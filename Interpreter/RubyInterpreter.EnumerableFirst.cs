namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableFirst(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        if (arguments.Length == 1)
            return EnumerableTake(receiver, arguments);

        var target = new object();
        var active = true;
        RubyValue result = nil;
        try
        {
            InvokeEnumerableProtocol(receiver, "each", [], values =>
            {
                // A yield in ensure can replace the entry while the stop unwinds.
                result = EnumerableMinEntry(values);
                if (!active)
                    throw LocalJumpError("unexpected break");
                throw new EnumerableIterationStop(target);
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
