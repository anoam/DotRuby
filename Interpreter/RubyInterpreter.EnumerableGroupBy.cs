namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableGroupBy(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        if (!arguments.IsEmpty) throw ArgumentError(arguments.Length, "0");
        if (block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "group_by", [],
                RubyMethodEnumeratorSize.EnumerableSize);

        var result = new RubyHash(hashClass, StringHashKeysEqual);
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            RubyValue entry = values.Length switch
            {
                0 => nil,
                1 => values[0],
                _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
            };
            var key = values.IsEmpty ? block([]) : block([entry]);
            // rb_hash_aref bypasses [], but still observes current default
            // and default_proc, including through callbacks retained by each.
            if (HashAref(result, key).Reference is RubyArray bucket)
            {
                CheckArrayMutable(bucket);
                bucket.Append(entry);
            }
            else
            {
                // rb_ary_new3(1, entry), rather than a default empty array
                // followed by push, owns this bucket's allocation provenance.
                var replacement = new RubyArray(arrayClass, [entry]).WithNativeCapacity(1);
                CheckHashMutable(result);
                result.Set(key, replacement);
            }
            return nil;
        });
        return result;
    }
}
