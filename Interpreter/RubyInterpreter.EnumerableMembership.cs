namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableMembership(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var query = arguments[0];
        var target = new object();
        var active = true;
        var found = false;
        try
        {
            InvokeEnumerableProtocol(receiver, "each", [], values =>
            {
                if (!NativeEqual(EnumerableMinEntry(values), query))
                    return nil;

                found = true;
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
        return Boolean(found);
    }
}
