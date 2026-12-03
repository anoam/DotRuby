namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayProduct(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var arrays = new RubyArray[arguments.Length + 1];
        arrays[0] = (RubyArray)receiver.Reference!;
        // rb_ary_product completes every conversion before inspecting lengths
        // or taking defensive copies: later callbacks may change earlier arrays.
        for (var i = 0; i < arguments.Length; i++)
            arrays[i + 1] = CoerceArray(arguments[i]);

        RubyValue[][]? snapshots = null;
        RubyValue[]? results = null;
        if (block is not null)
        {
            snapshots = new RubyValue[arrays.Length][];
            for (var i = 0; i < arrays.Length; i++)
            {
                if (arrays[i].Count == 0)
                    return receiver;
                snapshots[i] = arrays[i].Elements.ToArray();
            }
        }
        else
        {
            long length = 1;
            foreach (var array in arrays)
            {
                if (array.Count == 0)
                    return new RubyArray(arrayClass, []);
                if (length > long.MaxValue / array.Count)
                    throw new RubyRaisedException(new RubyException(rangeErrorClass, "too big to product"), -1);
                length *= array.Count;
            }
            // The CLR ceiling is below native ARY_MAX_SIZE. Apply it only after
            // the native ordered empty/long-overflow scan has completed.
            if (length > Array.MaxLength)
                throw ArgumentError("array size too big");
            results = new RubyValue[(int)length];
        }

        var counters = new int[arrays.Length];
        var resultIndex = 0;
        for (;;)
        {
            var tuple = new RubyValue[arrays.Length];
            for (var i = 0; i < arrays.Length; i++)
                tuple[i] = snapshots is null ? arrays[i][counters[i]] : snapshots[i][counters[i]];
            var value = new RubyArray(arrayClass, tuple).WithNativeCapacity(tuple.Length);
            if (block is not null)
                block([value]);
            else
                results![resultIndex++] = value;

            var position = arrays.Length - 1;
            counters[position]++;
            while (counters[position] == (snapshots is null ? arrays[position].Count : snapshots[position].Length))
            {
                counters[position] = 0;
                if (--position < 0)
                    return results is null ? receiver : new RubyArray(arrayClass, results).WithNativeCapacity(results.Length);
                counters[position]++;
            }
        }
    }
}
