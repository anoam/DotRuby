using System.Numerics;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue EnumerableFindIndex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments,
        RubyBlock? block, AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "1");
        if (arguments.IsEmpty && block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, "find_index", [],
                RubyMethodEnumeratorSize.Unsized);

        var hasItem = !arguments.IsEmpty;
        RubyValue item = hasItem ? arguments[0] : nil;
        if (hasItem && block is not null &&
            (!globals.TryGetValue("$VERBOSE", out var verbose) || !verbose.HasSameIdentity(nil)) &&
            HasDefinedFetchWarningHook())
            InvokeEnumerableProtocol(warningModule, "warn", [new RubyString(stringClass, binaryEncoding,
                (sourceContext?.Path is { } path ? path + ": " : "") + "warning: given block not used\n")], null);

        var target = new object();
        var active = true;
        BigInteger index = 0;
        RubyValue result = nil;
        try
        {
            InvokeEnumerableProtocol(receiver, "each", [], values =>
            {
                values = RubyMethod.StripKeywords(values);
                bool matches;
                if (hasItem)
                {
                    RubyValue entry = values.Length switch
                    {
                        0 => nil,
                        1 => values[0],
                        _ => new RubyArray(arrayClass, values.ToArray()).WithNativeCapacity(values.Length)
                    };
                    matches = NativeEqual(entry, item);
                }
                else
                    matches = IsTruthy(block!(values));

                // User code can reenter this callback and advance the live index.
                if (matches)
                {
                    result = RubyValue.FromInteger(index, integerClass);
                    if (!active)
                        throw LocalJumpError("unexpected break");
                    throw new EnumerableIterationStop(target);
                }
                index++;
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
        return result;
    }
}
