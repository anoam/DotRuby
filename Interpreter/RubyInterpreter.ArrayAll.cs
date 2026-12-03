namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayAll(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        SourceContext? sourceContext)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        var array = (RubyArray)receiver.Reference!;
        var length = array.Count;
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        // Native all? returns before warning or callbacks for an initially empty array.
        if (length == 0)
            return rubyTrue;

        if (!arguments.IsEmpty)
        {
            if (block is not null && HasDefinedFetchWarningHook())
            {
                var prefix = sourceContext?.Path is { } path ? path + ": " : "";
                InvokeCoercionMessage(warningModule, "warn", [new RubyString(stringClass, binaryEncoding,
                    prefix + "warning: given block not used\n")]);
            }
            for (var index = 0; index < array.Count; index++)
            {
                var element = array[index];
                if (!IsTruthy(InvokeCoercionMessage(arguments[0], "===", [element])))
                    return rubyFalse;
            }
        }
        else if (block is null)
        {
            for (var index = 0; index < length; index++)
                if (!IsTruthy(array[index]))
                    return rubyFalse;
        }
        else
        {
            for (var index = 0; index < array.Count; index++)
            {
                var element = array[index];
                if (!IsTruthy(block([element])))
                    return rubyFalse;
            }
        }
        return rubyTrue;
    }
}
