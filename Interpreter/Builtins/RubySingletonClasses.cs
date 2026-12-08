namespace DotRuby.Interpreter;

internal sealed class RubyNilClass : RubyClass
{
    internal RubyNilClass(RubyClass rubyClass, RubyClass objectClass, RubyStringClass stringClass,
        Func<int, string, RubyRaisedException> argumentError)
        : base("NilClass", rubyClass, objectClass)
    {
        DefineMethod("to_s", new RubyMethod(false, (_, arguments) => stringClass.CreateAsciiString(arguments, "")));
        DefineMethod("inspect", new RubyMethod(false, (_, arguments) => arguments.IsEmpty
            ? stringClass.CreateAsciiString([], "nil") : throw argumentError(arguments.Length, "0")) { Arity = 0 });
    }
}

internal sealed class RubyBooleanClass : RubyClass
{
    internal RubyBooleanClass(RubyClass rubyClass, RubyClass objectClass, RubyStringClass stringClass,
        Func<int, string, RubyRaisedException> argumentError, bool value)
        : base(value ? "TrueClass" : "FalseClass", rubyClass, objectClass)
    {
        var text = value ? "true" : "false";
        var display = stringClass.CreateAsciiString([], text).FrozenSnapshot();
        var method = new RubyMethod(false, (_, arguments) => arguments.IsEmpty ? display :
            throw argumentError(arguments.Length, "0")) { Arity = 0 };
        DefineMethod("to_s", method);
        DefineMethod("inspect", method);
    }
}
