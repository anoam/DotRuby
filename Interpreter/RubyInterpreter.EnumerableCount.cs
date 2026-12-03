using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableCount(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 1) throw ArgumentError(arguments.Length, "1");
        var hasItem = !arguments.IsEmpty;
        RubyValue item = hasItem ? arguments[0] : nil;
        // rb_warn is enabled for false (the default), unlike rb_warning in
        // inject. A sealed host nil state disables warnings altogether.
        if (hasItem && block is not null &&
            (!globals.TryGetValue("$VERBOSE", out var verbose) || !verbose.HasSameIdentity(nil)) &&
            HasDefinedFetchWarningHook())
            InvokeEnumerableProtocol(warningModule, "warn", [new RubyString(stringClass, binaryEncoding,
                (sourceContext?.Path is { } path ? path + ": " : "") + "warning: given block not used\n")], null);

        BigInteger count = 0;
        InvokeEnumerableProtocol(receiver, "each", [], values =>
        {
            values = RubyMethod.StripKeywords(values);
            if (hasItem)
            {
                RubyValue entry = values.Length switch
                {
                    0 => nil,
                    1 => values[0],
                    _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
                };
                if (NativeEqual(entry, item)) count++;
            }
            // Neither all-count nor the block form packs a yielded tuple.
            // Increment AFTER user code, so retained/reentrant callbacks share
            // the live counter, including increments from nested invocations.
            else if (block is null || IsTruthy(block(values))) count++;
            return nil;
        });
        return RubyValue.FromInteger(count, integerClass);
    }
}
