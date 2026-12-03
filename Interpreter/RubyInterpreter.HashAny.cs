namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue HashAny(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        var hash = (RubyHash)receiver.Reference!;
        if (hash.Count == 0)
            return rubyFalse;

        if (!arguments.IsEmpty)
        {
            if (block is not null)
                WarnUnusedPredicateBlock(sourceContext);

            var pattern = arguments[0];
            return Boolean(hash.AnyCheckedEntry((key, value) =>
                IsTruthy(InvokeEnumerableProtocol(pattern, "===", [new RubyArray(arrayClass, [key, value])], null)),
                HashRejectInsertionError));
        }
        if (block is null)
            return rubyTrue;

        // proc.c's pair optimization uses the block handler's minimum arity.
        // The VM's supported literal blocks have only fixed required parameters.
        var yieldPairValues = block.Target is BytecodeBlockInvocation { CanYieldPair: true };
        return Boolean(hash.AnyCheckedEntry((key, value) => IsTruthy(yieldPairValues
            ? block([key, value])
            : block([new RubyArray(arrayClass, [key, value])])), HashRejectInsertionError));
    }
}
