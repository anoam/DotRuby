namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayAssoc(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        FindAssociatedArray(receiver, arguments, 0);

    private RubyValue ArrayRassoc(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
        FindAssociatedArray(receiver, arguments, 1);

    private RubyValue FindAssociatedArray(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, int field)
    {
        if (arguments.Length != 1) throw ArgumentError(arguments.Length, "1");
        var source = (RubyArray)receiver.Reference!;
        for (var index = 0; index < source.Count; index++)
        {
            // Both pinned rb_ary_assoc and rb_ary_rassoc use rb_check_array_type.
            // Conversion and equality may mutate either array; retain the exact
            // converted row and captured field, then check live outer Count.
            var row = OptionalArrayReplacement(source[index]);
            if (row is not null && row.Count > field && NativeEqual(row[field], arguments[0]))
                return row;
        }
        return nil;
    }
}
