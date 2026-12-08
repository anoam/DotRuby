namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyMethod RangeMembershipMethod(string name) => new(false,
        (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
        {
            arguments = RubyMethod.StripKeywords(arguments);
            if (arguments.Length != 1)
                throw ArgumentError(arguments.Length, "1");

            var range = (RubyRange)receiver.Reference!;
            var start = range.Start;
            var end = range.End;
            var value = arguments[0];
            if (IsRangeLinear(start) || IsRangeLinear(end) ||
                HasRangeIntegerEdge(start) || HasRangeIntegerEdge(end))
                return Boolean(RangeCoversValue(range, value));
            if (start.Reference is RubyString first && end.Reference is RubyString last)
                return Boolean(RangeIncludesString(first, last, range.ExcludesEnd, value));
            if (start.Reference == nil && end.Reference == nil && IsRangeLinear(value))
                return rubyTrue;
            if (start.Reference == nil || end.Reference == nil)
                throw ClassTypeError(-1, "cannot determine inclusion in beginless/endless ranges");
            return InvokeRangeMethod(receiver, name, arguments, block, owner, sourceContext, definitionPolicy);
        }) { Arity = 1 };

    private bool IsRangeLinear(RubyValue value) =>
        value.IsInteger || value.Reference is RubyFloat || IsAncestor(value.GetClass(integerClass), integerClass.Superclass!);

    // rb_check_to_integer accepts only an Integer result and discards every other return value.
    private bool HasRangeIntegerEdge(RubyValue value) =>
        CheckNativeProtocol(value, "to_int", [], refreshDirectLookup: true).IsInteger;

    private bool RangeIncludesString(RubyString start, RubyString end, bool excludesEnd, RubyValue query)
    {
        start = start.FrozenSnapshot();
        end = end.FrozenSnapshot();
        if (query.Reference == nil || ConvertRangeString(query, required: false) is not { } value)
            return false;

        // All supported encodings are ASCII-compatible. The native one-byte test
        // uses the actual bytes and accepts an inclusive end even in a descending range.
        if (start.ByteSize == 1 && end.ByteSize == 1)
        {
            if (value.ByteSize != 1)
                return false;
            var first = start.Bytes[0];
            var last = end.Bytes[0];
            var candidate = value.Bytes[0];
            if (first < 128 && last < 128 && candidate < 128)
                return first <= candidate && candidate < last || !excludesEnd && candidate == last;
        }

        return WalkRangeStrings(start, end, excludesEnd, item => EndpointsEqual(item, value));
    }
}
