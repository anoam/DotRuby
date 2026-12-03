namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableSort(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        // enum_sort directly calls enum_to_a(0, 0, obj), then rb_ary_sort_bang.
        // Keep the collector's actual array: escaped each callbacks can append
        // during comparisons and after sort returns, using the sort! phases.
        var result = EnumerableToArray(receiver, [], null);
        return ArraySortBang(result, [], block);
    }
}
