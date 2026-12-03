namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue RangeFirst(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        var start = ((RubyRange)receiver.Reference!).Start;
        if (start.Reference == nil)
            throw new RubyRaisedException(new RubyException(rangeErrorClass,
                "cannot get the first element of beginless range"), -1);
        if (arguments.IsEmpty)
            return start;
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var count = arguments[0];
        var capacity = ConvertToNativeLong(count, checkConversionProtocol: true);
        if (capacity < 0)
            throw ArgumentError("negative array size (or size too big)");
        // ARY_MAX_SIZE on the pinned 64-bit runtime is LONG_MAX / sizeof(VALUE).
        if (capacity > long.MaxValue / sizeof(long))
            throw ArgumentError("array size too big");

        var result = new RubyArray(arrayClass, []).WithNativeCapacity(capacity);
        var target = new object();
        var active = true;
        try
        {
            InvokeEnumerableProtocol(receiver, "each", [], values =>
            {
                values = RubyMethod.StripKeywords(values);
                var entry = values.IsEmpty ? (RubyValue)nil : values[0];
                // The first yield reconverts the original count. Subsequent
                // yields see the decremented integer stored by the callback.
                var remaining = ConvertToNativeLong(count, checkConversionProtocol: true);
                if (remaining <= 0)
                {
                    if (!active)
                        throw LocalJumpError("unexpected break");
                    throw new EnumerableIterationStop(target);
                }
                CheckArrayMutable(result);
                result.Append(entry);
                count = RubyValue.FromInteger(remaining - 1, integerClass);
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
