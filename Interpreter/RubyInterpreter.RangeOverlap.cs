namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue RangeOverlaps(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!System.Runtime.CompilerServices.RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();
        if (arguments.Length != 1)
            throw RangeOverlapError(argumentErrorClass, $"wrong number of arguments (given {arguments.Length}, expected 1)", block);
        if (arguments[0].Reference is not RubyRange other)
            throw RangeOverlapError(typeErrorClass, $"wrong argument type {arguments[0].GetClass(integerClass).Name} (expected Range)", block);

        var range = (RubyRange)receiver.Reference!;
        if (EmptyRangeRegion(range.Start, other.End, other.ExcludesEnd) ||
            EmptyRangeRegion(other.Start, range.End, range.ExcludesEnd))
            return rubyFalse;

        if (range.Start.Reference != nil && other.Start.Reference != nil)
        {
            var starts = RangeComparison(range.Start, other.Start);
            if (starts is null) return rubyFalse;
            if (starts == 0) return rubyTrue;
        }
        else if (range.Start.Reference == nil && other.Start.Reference == nil)
        {
            // CRuby tests the raw result for nil even when an end is itself nil.
            var ends = InvokeRangeMethod(range.End, "<=>", [other.End], null, null, null, null);
            return Boolean(ends.Reference != nil);
        }

        return Boolean(!EmptyRangeRegion(range.Start, range.End, range.ExcludesEnd) &&
            !EmptyRangeRegion(other.Start, other.End, other.ExcludesEnd));
    }

    private bool EmptyRangeRegion(RubyValue start, RubyValue end, bool excludesEnd)
    {
        if (start.Reference == nil || end.Reference == nil)
            return false;
        var order = RangeComparison(start, end);
        return excludesEnd ? order is not < 0 : order is not <= 0;
    }

    private RubyRaisedException RangeOverlapError(RubyClass type, string text, RubyBlock? block)
    {
        var encoding = System.Text.Ascii.IsValid(text) ? binaryEncoding : utf8Encoding;
        var message = new RubyString(stringClass, encoding, text);
        return new RubyRaisedException(CreateException(type, [message], block), -1);
    }
}
