namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayBsearch(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "bsearch", [], RubyMethodEnumeratorSize.Unsized);

        var source = (RubyArray)receiver.Reference!;
        var index = ArrayBsearchIndexCore(source, block);
        // rb_ary_bsearch rereads after bsearch_index completes, including callback changes.
        return index is { } found && found < source.Count ? source[found] : nil;
    }

    private RubyValue ArrayBsearchIndex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "bsearch_index", [], RubyMethodEnumeratorSize.Unsized);

        var index = ArrayBsearchIndexCore((RubyArray)receiver.Reference!, block);
        return index is { } found ? RubyValue.FromInteger(found, integerClass) : nil;
    }

    private int? ArrayBsearchIndexCore(RubyArray source, RubyBlock block)
    {
        var low = 0;
        var high = source.Count;
        var satisfied = false;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            var value = block([mid < source.Count ? source[mid] : nil]);
            bool smaller;
            if (value.IsSmallInteger)
            {
                if (value.SmallInteger == 0) return mid;
                smaller = value.SmallInteger < 0;
            }
            else if (value.Reference == rubyTrue)
            {
                satisfied = true;
                smaller = true;
            }
            else if (!IsTruthy(value)) smaller = false;
            else if (IsAncestor(value.GetClass(integerClass), integerClass.Superclass!))
            {
                var comparison = InvokeCoercionMessage(value, "<=>", [RubyValue.FromInteger(0, integerClass)]);
                if (comparison.Reference == nil)
                    throw ArgumentError($"comparison of {value.GetClass(integerClass).Name} with 0 failed");
                var sign = StringComparisonResultSign(comparison);
                if (sign == 0) return mid;
                smaller = sign < 0;
            }
            else throw ClassTypeError(-1,
                $"wrong argument type {value.GetClass(integerClass).Name} (must be numeric, true, false or nil)");
            if (smaller) high = mid;
            else low = mid + 1;
        }
        return satisfied ? low : null;
    }
}
