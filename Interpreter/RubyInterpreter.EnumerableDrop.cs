namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableDrop(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        var remaining = ConvertToNativeLong(arguments[0], checkConversionProtocol: true);
        if (remaining < 0)
            throw ArgumentError("attempt to drop negative size");

        var result = new RubyArray(arrayClass, []);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            if (remaining > 0)
            {
                remaining--;
                return nil;
            }

            values = RubyMethod.StripKeywords(values);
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
        return result;
    }
}
