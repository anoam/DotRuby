namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly record struct BindingEnvironment(ExecutionFrame Frame, LocalScope? Locals);

    private sealed class RubyBinding(RubyClass type, BindingEnvironment environment, BlockBoundary? capturedBlock)
        : RubyObject(type)
    {
        internal BindingEnvironment Environment { get; set; } = environment;
        internal BlockBoundary? CapturedBlock { get; } = capturedBlock;
    }

    private void InitializeBinding(RubyModule kernel, RubyClass kernelSingleton)
    {
        var capture = new RubyMethod(true, CaptureBinding) { Arity = 0 };
        kernel.DefineMethod("binding", capture);
        kernelSingleton.DefineMethod("binding", capture.WithVisibility(RubyMethodVisibility.Public));
        bindingClass.DefineMethod("eval", new RubyMethod(false, BindingEval) { Arity = -1 });
        bindingClass.DefineMethod("local_variables", new RubyMethod(false, BindingLocalVariables) { Arity = 0 });
        bindingClass.DefineMethod("local_variable_defined?", new RubyMethod(false, BindingLocalVariableDefined) { Arity = 1 });
        bindingClass.DefineMethod("local_variable_get", new RubyMethod(false, BindingLocalVariableGet) { Arity = 1 });
        bindingClass.DefineMethod("local_variable_set", new RubyMethod(false, BindingLocalVariableSet) { Arity = 2 });
        GetSingletonClass(bindingClass, offset: -1).UndefineMethod("new");
    }

    private RubyValue CaptureBinding(RubyValue _, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (!arguments.IsEmpty)
            throw ZeroArgumentError(arguments.Length, block);

        if (currentRubyFrame is not { } frame || ReferenceEquals(frame, publicSendFrame))
            throw CreateBinaryMessageError(runtimeErrorClass, "Cannot create Binding object for non-Ruby caller", block);

        return new RubyBinding(bindingClass, new BindingEnvironment(frame, CurrentLocalScope(frame)), frame.BlockBoundary);
    }

    private RubyValue BindingEval(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block)
    {
        if (arguments.Length is < 1 or > 3)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1..3)", block);

        return Evaluate(receiver, arguments[0], receiver, arguments.Length >= 2 ? arguments[1] : default,
            arguments.Length >= 3 ? arguments[2] : default, block);
    }
}
