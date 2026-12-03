namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private void WriteGlobal(string name, RubyValue value, int offset)
    {
        // Validate after RHS evaluation, including optimizer-supplied GlobalWrite
        // nodes. Assignment does not invoke to_str or copy an accepted String.
        if (name is "$/" or "$," && value.Reference != nil && value.Reference is not RubyString)
            throw ClassTypeError(offset, $"value of {name} must be String");

        globals[name] = value;
    }
}
