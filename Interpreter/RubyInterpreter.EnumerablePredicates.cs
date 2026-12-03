namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private enum EnumerablePredicateKind { All, Any, One, None }

    private RubyValue EnumerablePredicate(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, SourceContext? sourceContext, EnumerablePredicateKind kind)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");

        var hasPattern = !arguments.IsEmpty;
        var pattern = hasPattern ? arguments[0] : default;
        if (hasPattern && block is not null)
            WarnUnusedPredicateBlock(sourceContext);

        RubyValue result = kind switch
        {
            EnumerablePredicateKind.All or EnumerablePredicateKind.None => rubyTrue,
            EnumerablePredicateKind.Any => rubyFalse,
            _ => default(RubyValue)
        };
        var target = new object();
        var active = true;
        try
        {
            InvokeEnumerableProtocol(receiver, "each", [], values =>
            {
                values = RubyMethod.StripKeywords(values);
                RubyValue criterion;
                if (!hasPattern && block is not null)
                    criterion = block(values);
                else
                {
                    RubyValue entry = values.Length switch
                    {
                        0 => nil,
                        1 => values[0],
                        _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
                    };
                    criterion = hasPattern ? InvokeEnumerableProtocol(pattern, "===", [entry], null) : entry;
                }

                var truthy = IsTruthy(criterion);
                // Read the live memo after user code, which can reenter this
                // callback. one? aborts only on the transition from true to false.
                var stop = kind switch
                {
                    EnumerablePredicateKind.All => !truthy,
                    EnumerablePredicateKind.One => truthy && result.HasSameIdentity(rubyTrue),
                    _ => truthy
                };
                if (stop)
                {
                    result = kind == EnumerablePredicateKind.Any ? rubyTrue : rubyFalse;
                    if (!active)
                        throw LocalJumpError("unexpected break");
                    throw new EnumerableIterationStop(target);
                }
                if (kind == EnumerablePredicateKind.One && truthy && result.IsUnset)
                    result = rubyTrue;
                return nil;
            });
        }
        catch (EnumerableIterationStop stop) when (ReferenceEquals(stop.Target, target))
        {
        }
        finally
        {
            active = false;
        }
        return result.IsUnset ? rubyFalse : result;
    }

    private void WarnUnusedPredicateBlock(SourceContext? sourceContext)
    {
        if ((globals.TryGetValue("$VERBOSE", out var verbose) && verbose.HasSameIdentity(nil)) ||
            !HasDefinedFetchWarningHook())
            return;

        var prefix = sourceContext?.Path is { } path ? path + ": " : "";
        var warning = new RubyString(stringClass, binaryEncoding, prefix + "warning: given block not used\n");
        InvokeEnumerableProtocol(warningModule, "warn", [warning], null);
    }
}
