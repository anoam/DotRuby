namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayRotate(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        RotateArray(receiver, arguments, mutate: false);

    private RubyValue ArrayRotateBang(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block) =>
        RotateArray(receiver, arguments, mutate: true, block);

    private RubyValue RotateArray(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool mutate, RubyBlock? block = null)
    {
        if (arguments.Length > 1)
            throw mutate ? ArrayMutationArityError(arguments.Length, "0..1", block) : ArgumentError(arguments.Length, "0..1");
        var count = arguments.IsEmpty ? 1 : StringByteIndex(arguments[0]);
        // NUM2LONG may resize, replace, freeze, or reenter the receiver.
        // rb_ary_rotate checks frozen only after conversion, even for no-ops.
        if (mutate)
            CheckArrayMutable(receiver, block);
        var source = (RubyArray)receiver.Reference!;
        var length = source.Count;
        var offset = length == 0 ? 0 : (int)(count % length);
        if (offset < 0)
            offset += length;
        if (mutate)
        {
            source.Rotate(offset);
            return receiver;
        }
        var elements = new RubyValue[length];
        source.Elements[offset..].CopyTo(elements);
        source.Elements[..offset].CopyTo(elements.AsSpan(length - offset));
        return new RubyArray(arrayClass, elements).WithNativeCapacity(elements.Length);
    }
}
