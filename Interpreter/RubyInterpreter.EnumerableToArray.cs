namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableToArray(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block)
    {
        var result = new RubyArray(arrayClass, []);
        var keywords = !arguments.IsEmpty && arguments[^1].Reference is RubyHash { IsKeywordArguments: true } hash
            ? hash : null;
        var previousKeywords = pendingEnumeratorKeywords;
        try
        {
            // enum_to_a uses rb_block_call_kw(..., RB_PASS_CALLED_KEYWORDS).
            // Ruby each consumes this invocation state before defaults/body;
            // non-keyword Ruby each duplicates the keyword Hash in vm_args.
            pendingEnumeratorKeywords = keywords;
            InvokeEnumerableProtocol(receiver, "each", arguments, values =>
            {
                // A C collect_all callback receives plain yielded values: the
                // keyword call flag is invocation state, and empty kwargs add
                // no value. Preserve explicit positional Hash identity.
                values = RubyMethod.StripKeywords(values);
                RubyValue entry = values.Length switch
                {
                    0 => nil,
                    1 => values[0],
                    _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
                };
                // rb_ary_push checks frozen at every callback, including an
                // escaped callback after enum_to_a returned this same Array.
                CheckArrayMutable(result);
                result.Append(entry);
                return nil;
            });
        }
        finally
        {
            keywords?.ClearKeywordFlag();
            pendingEnumeratorKeywords = previousKeywords;
        }
        return result;
    }
}
