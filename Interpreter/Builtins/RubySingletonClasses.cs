namespace DotRuby.Interpreter;

internal sealed class RubyNilClass : RubyClass
{
    internal RubyNilClass(RubyClass rubyClass, RubyClass objectClass, RubyStringClass stringClass)
        : base("NilClass", rubyClass, objectClass)
    {
        DefineMethod("to_s", new RubyMethod(false, (_, arguments) => stringClass.CreateAsciiString(arguments, "")));
    }
}

internal sealed class RubyBooleanClass : RubyClass
{
    internal RubyBooleanClass(RubyClass rubyClass, RubyClass objectClass, RubyStringClass stringClass, bool value)
        : base(value ? "TrueClass" : "FalseClass", rubyClass, objectClass)
    {
        var text = value ? "true" : "false";
        DefineMethod("to_s", new RubyMethod(false, (_, arguments) => stringClass.CreateAsciiString(arguments, text)));
    }
}
