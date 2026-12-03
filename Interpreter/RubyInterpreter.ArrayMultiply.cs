namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayMultiply(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length != 1)
            throw ArgumentError(arguments.Length, "1");

        // rb_ary_times tries rb_check_string_type even for numeric arguments.
        // Call the accepted native join kernel, never a Ruby join override.
        if (OptionalCaseComparisonString(arguments[0]) is { } separator)
            return ArrayJoin(receiver, [separator]);

        var repetitions = StringByteIndex(arguments[0]);
        if (repetitions < 0)
            throw ArgumentError("negative argument");
        var array = (RubyArray)receiver.Reference!;
        // Conversion callbacks can replace, grow or clear the receiver.
        // The managed storage limit is lower than native ARY_MAX_SIZE.
        if (repetitions == 0 || array.Count == 0)
            return new RubyArray(arrayClass, []);
        if (repetitions > Array.MaxLength / array.Count)
            throw ArgumentError("argument too big");

        var length = (int)(repetitions * array.Count);
        var elements = new RubyValue[length];
        array.Elements.CopyTo(elements);
        var copied = array.Count;
        while (copied < length)
        {
            var count = Math.Min(copied, length - copied);
            elements.AsSpan(0, count).CopyTo(elements.AsSpan(copied));
            copied += count;
        }
        return new RubyArray(arrayClass, elements).WithNativeCapacity(elements.Length);
    }
}
