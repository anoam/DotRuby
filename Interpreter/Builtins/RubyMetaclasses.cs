namespace DotRuby.Interpreter;

internal sealed class RubyClassClass() : RubyClass("Class", rubyClass: null)
{
    // Class and Module are bootstrapped before String and nil exist.
    internal void InitializeMethods(RubyObject nil, RubyMethodWithBlock newInstance)
    {
        DefineMethod("superclass", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? ((RubyClass)receiver.Reference!).Superclass ?? nil :
                throw new RubyExecutionException("Class#superclass expects no arguments.")));
        DefineMethod("new", new RubyMethod(false, newInstance, preserveKeywords: true));
    }
}

internal sealed class RubyModuleClass(RubyClass rubyClass, RubyClass objectClass)
    : RubyClass("Module", rubyClass, objectClass)
{
    internal void InitializeMethods(RubyStringClass stringClass, RubyClass arrayClass,
        Action<RubyModule, RubyModule, bool> mixin, Action<RubyModule, string> methodVisibilityChanged,
        RubyModuleFunction moduleFunction, RubyMethodWithOwner protectMethods,
        Func<RubyValue, string, RubyRaisedException> undefinedMethodError,
        Func<int, string, RubyRaisedException> argumentError)
    {
        RubyValue NameOf(RubyValue receiver, ReadOnlySpan<RubyValue> arguments) =>
            stringClass.CreateString(arguments, ((RubyModule)receiver.Reference!).Name);

        DefineMethod("name", new RubyMethod(false, NameOf));
        var display = new RubyMethod(false, (receiver, arguments) =>
        {
            if (!arguments.IsEmpty) throw argumentError(arguments.Length, "0");
            var name = ((RubyModule)receiver.Reference!).Name;
            return System.Text.Ascii.IsValid(name)
                ? stringClass.CreateAsciiString(arguments, name)
                : stringClass.CreateString(arguments, name);
        }) { Arity = 0 };
        DefineMethod("to_s", display);
        DefineMethod("inspect", display);
        DefineMethod("ancestors", new RubyMethod(false, (receiver, arguments) => arguments.IsEmpty
            ? new RubyArray(arrayClass, ((RubyModule)receiver.Reference!).Ancestors()
                .Select(entry => (RubyValue)entry.Module).ToArray()).WithNativeDefaultGrowth()
            : throw new RubyExecutionException("Module#ancestors expects no arguments.")));
        DefineMethod("include", new RubyMethod(false, (receiver, arguments) => AddMixins(receiver, arguments, false)));
        DefineMethod("prepend", new RubyMethod(false, (receiver, arguments) => AddMixins(receiver, arguments, true)));
        DefineMethod("private", new RubyMethod(true, (receiver, arguments) =>
        {
            var target = (RubyModule)receiver.Reference!;
            if (!arguments.IsEmpty)
                target.CheckSingletonMutable(methodTable: false);
            if (arguments.Length != 1)
                throw new RubyExecutionException("private expects one method name.");
            foreach (var argument in arguments)
            {
                if (argument.Reference is not RubySymbol symbol)
                    throw new RubyExecutionException("private expects a Symbol.");
                if (!target.SetMethodVisibility(symbol.Name, RubyMethodVisibility.Private))
                    throw undefinedMethodError(receiver, symbol.Name);
                methodVisibilityChanged(target, symbol.Name);
            }
            return arguments[0];
        }));
        DefineMethod("protected", new RubyMethod(true, protectMethods) { Arity = -1 });
        DefineMethod("module_function", new RubyMethod(true, (receiver, arguments, block, owner, sourceContext, definitionPolicy) =>
            moduleFunction(receiver, arguments, definitionPolicy)));

        RubyValue AddMixins(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, bool prepend)
        {
            var operation = prepend ? "prepend" : "include";
            if (arguments.IsEmpty)
                throw new RubyExecutionException($"Module#{operation} expects at least one module.");
            foreach (var argument in arguments)
                if (argument.Reference is not RubyModule or RubyClass)
                    throw new RubyExecutionException($"Module#{operation} expects a Module argument.");

            var target = (RubyModule)receiver.Reference!;
            for (var i = arguments.Length - 1; i >= 0; i--)
                mixin(target, (RubyModule)arguments[i].Reference!, prepend);
            return receiver;
        }
    }
}
