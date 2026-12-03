namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private RubyValue ArrayIndex(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        SourceContext? sourceContext, string methodName, bool reverse)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length > 1)
            throw ArgumentError(arguments.Length, "0..1");
        var array = (RubyArray)receiver.Reference!;
        // CRuby captures the reverse bound before warning callbacks can mutate ary.
        var i = reverse ? array.Count : 0;
        if (arguments.IsEmpty && block is null)
            return new RubyMethodEnumerator(enumeratorClass, receiver, methodName, [],
                RubyMethodEnumeratorSize.Unsized);

        if (!arguments.IsEmpty && block is not null && HasDefinedFetchWarningHook())
        {
            var prefix = sourceContext?.Path is { } path ? path + ": " : "";
            InvokeCoercionMessage(warningModule, "warn", [new RubyString(stringClass, binaryEncoding,
                prefix + "warning: given block not used\n")]);
        }
        if (!reverse)
        {
            for (; i < array.Count; i++)
            {
                var element = array[i];
                if (arguments.IsEmpty ? IsTruthy(block!([element])) : NativeEqual(element, arguments[0]))
                    return RubyValue.FromInteger(i, integerClass);
            }
        }
        else
        {
            while (i > 0)
            {
                i--;
                // A warning hook may shrink before the first read. Native can expose
                // physical stale slots here; keep the managed logical nil boundary.
                var element = i < array.Count ? array[i] : nil;
                if (arguments.IsEmpty ? IsTruthy(block!([element])) : NativeEqual(element, arguments[0]))
                    return RubyValue.FromInteger(i, integerClass);
                if (i > array.Count)
                {
                    if (!arguments.IsEmpty)
                        break;
                    i = array.Count;
                }
            }
        }
        return nil;
    }
}
