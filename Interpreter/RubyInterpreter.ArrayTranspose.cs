namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayTranspose(RubyValue receiver, ReadOnlySpan<RubyValue> arguments)
    {
        if (!arguments.IsEmpty)
            throw ArgumentError(arguments.Length, "0");
        var source = (RubyArray)receiver.Reference!;
        var rowCount = source.Count;
        if (rowCount == 0)
            return new RubyArray(arrayClass, []);

        RubyValue[][]? columns = null;
        for (var i = 0; i < rowCount; i++)
        {
            // rb_ary_transpose captures alen, but rb_ary_elt reads live slots
            // and returns nil after shrink. Mandatory conversion can mutate
            // either array; retain the exact returned row across those effects.
            var row = CoerceArray(i < source.Count ? source[i] : nil);
            if (columns is null)
            {
                // Both dimensions are existing managed logical Counts, hence
                // already bounded by Array.MaxLength; no product allocation.
                columns = new RubyValue[row.Count][];
                for (var j = 0; j < columns.Length; j++)
                    columns[j] = new RubyValue[rowCount];
            }
            else if (row.Count != columns.Length)
                throw new RubyRaisedException(new RubyException(indexErrorClass,
                    $"element size differs ({row.Count} should be {columns.Length})"), -1);

            for (var j = 0; j < columns.Length; j++)
                columns[j][i] = row[j];
        }
        var result = new RubyValue[columns!.Length];
        for (var j = 0; j < result.Length; j++)
            result[j] = new RubyArray(arrayClass, columns[j]).WithNativeCapacity(rowCount);
        return new RubyArray(arrayClass, result).WithNativeCapacity(result.Length);
    }
}
