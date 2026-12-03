namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue StringEachByte(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "each_byte", [],
                RubyMethodEnumeratorSize.LiveStringBytes);
        return EnumerateStringBytes(receiver, block);
    }

    private RubyValue StringBytes(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        if (block is not null)
            return EnumerateStringBytes(receiver, block);
        var bytes = ((RubyString)receiver.Reference!).Bytes;
        var values = new RubyValue[bytes.Length];
        for (var i = 0; i < bytes.Length; i++)
            values[i] = RubyValue.FromInteger(bytes[i], integerClass);
        return new RubyArray(arrayClass, values).WithNativeCapacity(values.Length);
    }

    private RubyValue EnumerateStringBytes(RubyValue receiver, RubyBlock block)
    {
        var source = (RubyString)receiver.Reference!;
        for (var i = 0; i < source.ByteSize; i++)
        {
            // Read the current backing at each index: a yield can replace,
            // shorten or append to the receiver without taking a snapshot.
            var value = RubyValue.FromInteger(source.Bytes[i], integerClass);
            block([value]);
        }
        return receiver;
    }
}
