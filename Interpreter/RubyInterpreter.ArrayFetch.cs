namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private bool HasDefinedFetchWarningHook()
    {
        var lookup = warningModule.LookupClass;
        if (lookup.FindMethod("warn") is not { } method)
            return false;
        foreach (var ancestor in lookup.Ancestors())
        {
            if (ancestor == method.Entry)
                return true;
            // Native Warning owns its default warn. Without a default output
            // implementation, preserve that lookup barrier rather than falling
            // through to included modules or user Kernel#warn overrides.
            if (ancestor.Module == warningModule)
                return false;
        }
        return false;
    }

    private RubyValue ArrayFetch(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        arguments = RubyMethod.StripKeywords(arguments);
        if (arguments.Length is not (1 or 2))
            throw ArgumentError(arguments.Length, "1..2");

        // rb_warn occurs before conversion, including successful indexed reads.
        // Default stderr emission and $VERBOSE are outside the existing warning
        // infrastructure; defined hooks still have their native observable effects.
        if (block is not null && arguments.Length == 2 && HasDefinedFetchWarningHook())
        {
            var prefix = sourceContext?.Path is { } path ? path + ": " : "";
            var message = new RubyString(stringClass, binaryEncoding,
                prefix + "warning: block supersedes default value argument\n");
            InvokeCoercionMessage(warningModule, "warn", [message]);
        }

        var original = arguments[0];
        var index = StringByteIndex(original);
        var array = (RubyArray)receiver.Reference!;
        // NUM2LONG callbacks may change the receiver; normalize against live Count.
        if (index < 0)
            index += array.Count;
        if (index >= 0 && index < array.Count)
            return array[(int)index];
        if (block is not null)
            return block([original]);
        if (arguments.Length == 2)
            return arguments[1];

        var reported = index < 0 ? index - array.Count : index;
        throw new RubyRaisedException(new RubyException(indexErrorClass,
            $"index {reported} outside of array bounds: {-array.Count}...{array.Count}"), -1);
    }
}
