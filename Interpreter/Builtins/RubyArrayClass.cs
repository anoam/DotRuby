namespace DotRuby.Interpreter;

internal sealed class RubyArrayClass : RubyClass
{
    internal RubyArrayClass(RubyClass rubyClass, RubyClass objectClass) : base("Array", rubyClass, objectClass)
    {
        DefineMethod("deconstruct", new RubyMethod(false, (receiver, arguments) =>
            arguments.IsEmpty ? receiver : throw new RubyExecutionException("Array#deconstruct expects no arguments.")));
    }

}
