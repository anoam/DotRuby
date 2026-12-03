namespace DotRuby.Interpreter;

// Visibility follows the syntax of the call site, even when an explicit
// receiver happens to be the same object as CallerSelf.
internal readonly record struct RubyCallContext(
    RubyValue CallerSelf, int Offset, bool AllowsPrivate = false, bool VariableCall = false,
    SourceContext? SourceContext = null, RubyMethodDefinitionPolicy? DefinitionPolicy = null);

// Ruby visibility declarations are lexical to an executing module body. Blocks
// share this mutable policy; reopening a module creates a fresh one.
internal sealed class RubyMethodDefinitionPolicy(RubyModule owner)
{
    public RubyModule Owner { get; } = owner;
    public bool ModuleFunction { get; set; }
}
