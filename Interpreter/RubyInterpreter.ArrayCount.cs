namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayCount(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        SourceContext? sourceContext)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        var array = (RubyArray)receiver.Reference!;
        if (arguments.IsEmpty && block is null)
            return RubyValue.FromInteger(array.Count, integerClass);

        if (!arguments.IsEmpty && block is not null && HasDefinedFetchWarningHook())
        {
            var prefix = sourceContext?.Path is { } path ? path + ": " : "";
            InvokeCoercionMessage(warningModule, "warn", [new RubyString(stringClass, binaryEncoding,
                prefix + "warning: given block not used\n")]);
        }

        long count = 0;
        for (var index = 0; index < array.Count; index++)
        {
            var element = array[index];
            if (arguments.IsEmpty ? IsTruthy(block!([element])) : NativeEqual(element, arguments[0]))
                count++;
        }
        return RubyValue.FromInteger(count, integerClass);
    }
}
