namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerablePartition(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "partition", [],
                RubyMethodEnumeratorSize.EnumerableSize);

        // Native memo owns both rb_ary_new buckets, independently of the
        // returned pair's slots. Escaped callbacks keep these same arrays.
        var accepted = new RubyArray(arrayClass, []);
        var rejected = new RubyArray(arrayClass, []);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            // enum_yield sees no arguments for a zero yield; otherwise the
            // exact captured entry. Choose the bucket after user code returns.
            var bucket = IsTruthy(values.IsEmpty ? block([]) : block([entry])) ? accepted : rejected;
            CheckArrayMutable(bucket);
            bucket.Append(entry);
            return nil;
        });
        return new RubyArray(arrayClass, [accepted, rejected]).WithNativeCapacity(2);
    }
}
