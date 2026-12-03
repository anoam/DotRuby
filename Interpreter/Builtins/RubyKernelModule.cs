namespace DotRuby.Interpreter;

internal sealed class RubyKernelModule : RubyModule
{
    private readonly TextWriter output;
    private readonly RubyObject nil;
    private readonly Func<RubyValue, RubyString> convertToString;
    private readonly Func<RubyValue, SourceContext?, bool, RubyValue> requireFeature;
    private readonly Func<int, string, RubyRaisedException> argumentError;

    internal RubyKernelModule(RubyClass moduleClass, RubyStringClass stringClass, RubyObject nil,
        TextWriter output, Func<RubyValue, RubyString> convertToString, Func<RubyValue, string> describe,
        Func<RubyValue, SourceContext?, bool, RubyValue> requireFeature,
        Func<int, string, RubyRaisedException> argumentError)
        : base("Kernel", moduleClass)
    {
        this.output = output;
        this.nil = nil;
        this.convertToString = convertToString;
        this.requireFeature = requireFeature;
        this.argumentError = argumentError;
        DefineMethod("puts", new RubyMethod(true, (_, arguments) => Puts(arguments)));
        DefineMethod("to_s", new RubyMethod(false, (receiver, arguments) =>
            stringClass.CreateString(arguments, describe(receiver))));
        DefineMethod("loop", new RubyMethod(true, Loop));
        DefineMethod("require", new RubyMethod(true, Require));
        DefineMethod("require_relative", new RubyMethod(true, RequireRelative));
    }

    private RubyValue Require(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy) =>
        arguments.Length == 1 ? requireFeature(arguments[0], sourceContext, false) : throw argumentError(arguments.Length, "1");

    private RubyValue RequireRelative(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy) =>
        arguments.Length == 1 ? requireFeature(arguments[0], sourceContext, true) : throw argumentError(arguments.Length, "1");

    private RubyValue Loop(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        var yield = RubyMethod.RequireBlock("loop", arguments, block);
        while (true)
            yield([]);
    }

    private RubyValue Puts(ReadOnlySpan<RubyValue> arguments)
    {
        if (arguments.IsEmpty)
            output.Write('\n');

        HashSet<RubyArray>? arrays = null;
        foreach (var argument in arguments)
            WriteLine(argument, ref arrays);

        return nil;
    }

    private void WriteLine(RubyValue value, ref HashSet<RubyArray>? arrays)
    {
        if (value.Reference is RubyArray array)
        {
            arrays ??= [];
            if (!arrays.Add(array))
            {
                output.Write("[...]\n");
                return;
            }

            foreach (var element in array.Elements)
                WriteLine(element, ref arrays);
            arrays.Remove(array);
            return;
        }

        var text = convertToString(value).Value;
        output.Write(text);
        if (!text.EndsWith('\n'))
            output.Write('\n');
    }
}
