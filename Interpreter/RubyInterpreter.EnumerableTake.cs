namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableTake(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var remaining = ConvertToNativeLong(arguments[0], checkConversionProtocol: true);
        if (remaining < 0)
            throw ArgumentError("attempt to take negative size");
        // ARY_MAX_SIZE on the pinned 64-bit runtime is LONG_MAX / sizeof(VALUE).
        if (remaining > long.MaxValue / sizeof(long))
            throw ArgumentError("array size too big");

        var result = new RubyArray(arrayClass, []).WithNativeCapacity(remaining);
        if (remaining == 0)
            return result;

        var target = new object();
        var active = true;
        try
        {
            InvokeEnumerableProtocol(receiver, "each", [], values =>
            {
                values = RubyMethod.StripKeywords(values);
                RubyValue entry = values.Length switch
                {
                    0 => nil,
                    1 => values[0],
                    _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
                };
                CheckArrayMutable(result);
                result.Append(entry);
                // Ensure and retained callbacks can still push after the count crosses zero.
                if (--remaining == 0)
                {
                    if (!active)
                        throw LocalJumpError("unexpected break");
                    throw new EnumerableIterationStop(target);
                }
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
