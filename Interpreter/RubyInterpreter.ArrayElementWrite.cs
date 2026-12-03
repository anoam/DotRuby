namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayElementWrite(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.Length is not (2 or 3))
            throw ArgumentError(arguments.Length, "2..3");
        CheckArrayMutable(receiver);
        var array = (RubyArray)receiver.Reference!;
        long start, length;
        if (arguments.Length == 3)
        {
            // Unlike String#[]=, array.c uses separate, ordered conversions.
            start = StringByteIndex(arguments[0]);
            length = StringByteIndex(arguments[1]);
        }
        else
        {
            // range.c receives the count before any duck/endpoint callbacks.
            var capturedCount = array.Count;
            if (!arguments[0].IsSmallInteger && TryArraySliceRange(arguments[0], out var begin, out var end, out var excluded))
            {
                start = begin.Reference == nil ? 0 : StringByteIndex(begin);
                var finish = end.Reference == nil ? -1 : StringByteIndex(end);
                if (start < 0)
                    start += capturedCount;
                if (start < 0)
                {
                    var selector = arguments[0];
                    var description = InspectArrayWriteRange(selector);
                    throw new RubyRaisedException(new RubyException(rangeErrorClass, $"{description} out of range"), -1);
                }
                if (finish < 0)
                    finish += capturedCount;
                if ((!excluded || end.Reference == nil) && finish < long.MaxValue)
                    finish++;
                // err=1 allows extension and does not clamp to captured count.
                length = finish > start ? finish - start : 0;
            }
            else
            {
                start = StringByteIndex(arguments[0]);
                var originalStart = start;
                if (start < 0)
                    start += array.Count;
                if (start < 0)
                    throw ArrayWriteIndexTooSmall(originalStart, array.Count);
                if (start >= Array.MaxLength)
                    throw ArrayWriteIndexTooBig(start);
                CheckArrayMutable(receiver);
                array.Store((int)start, arguments[1], nil);
                return arguments[1];
            }
        }

        var value = arguments[^1];
        var replacement = OptionalArrayReplacement(value);
        // rb_ary_to_ary finishes before splice validates either numeric bound.
        if (length < 0)
            throw new RubyRaisedException(new RubyException(indexErrorClass, $"negative length ({length})"), -1);
        var original = start;
        if (start < 0)
            start += array.Count;
        if (start < 0)
            throw ArrayWriteIndexTooSmall(original, array.Count);
        length = start >= array.Count ? 0 : Math.Min(length, array.Count - start);
        var replacementCount = replacement?.Count ?? 1;
        var retained = start >= array.Count ? start : array.Count - length;
        if (retained > Array.MaxLength - replacementCount)
            throw ArrayWriteIndexTooBig(start >= array.Count ? start : retained + replacementCount);
        CheckArrayMutable(receiver);
        if (replacement is null)
            array.Splice((int)start, (int)length, [value], nil);
        else
            array.Splice((int)start, (int)length, replacement.Elements, nil);
        return value;
    }

    private string InspectArrayWriteRange(RubyValue selector)
    {
        if (GetLookupClass(selector).FindMethod("inspect") is not null || selector.Reference is not RubyRange range)
            return InspectFrozenArrayValue(selector, new(ReferenceEqualityComparer.Instance));
        string Endpoint(RubyValue value) => InspectFrozenArrayValue(value, new(ReferenceEqualityComparer.Instance));
        var begin = range.Start.Reference == nil && range.End.Reference != nil ? "" : Endpoint(range.Start);
        var end = range.End.Reference == nil && range.Start.Reference != nil ? "" : Endpoint(range.End);
        return begin + (range.ExcludesEnd ? "..." : "..") + end;
    }

    private RubyArray? OptionalArrayReplacement(RubyValue value)
    {
        if (value.Reference is RubyArray array)
            return array;
        if (GetLookupClass(value).FindMethod("to_ary") is null)
            return null;
        var converted = InvokeCoercionMessage(value, "to_ary", []);
        if (converted.Reference == nil)
            return null;
        if (converted.Reference is RubyArray result)
            return result;
        var name = value.GetClass(integerClass).Name;
        throw ClassTypeError(-1, $"can't convert {name} to Array ({name}#to_ary gives {converted.GetClass(integerClass).Name})");
    }

    private RubyRaisedException ArrayWriteIndexTooSmall(long index, int count) =>
        new(new RubyException(indexErrorClass, $"index {index} too small for array; minimum: {-count}"), -1);

    private RubyRaisedException ArrayWriteIndexTooBig(long index) =>
        new(new RubyException(indexErrorClass, $"index {index} too big"), -1);
}
