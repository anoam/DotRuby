namespace DotRuby.Interpreter;

// Visibility follows the syntax of the call site, even when an explicit
// receiver happens to be the same object as CallerSelf.
internal readonly record struct RubyCallContext(
    RubyValue CallerSelf, int Offset, bool AllowsPrivate = false, bool VariableCall = false,
    SourceContext? SourceContext = null, RubyMethodDefinitionPolicy? DefinitionPolicy = null);

// CRuby binds the arguments of a Ruby-defined primitive before entering its frame.
// Errors at that point can yield to the block of the currently executing frame.
internal sealed class RubyFrameBlocks
{
    internal RubyBlock? Current { get; private set; }

    internal Scope Enter(RubyBlock? block)
    {
        var previous = Current;
        Current = block;
        return new Scope(this, previous);
    }

    internal readonly struct Scope(RubyFrameBlocks frames, RubyBlock? previous) : IDisposable
    {
        public void Dispose() => frames.Current = previous;
    }
}

// Blocks share the policy of their lexical class or module body. A reopened
// class or module starts with a fresh policy.
internal sealed class RubyMethodDefinitionPolicy(RubyModule owner)
{
    public RubyModule Owner { get; } = owner;
    public RubyMethodVisibility Visibility { get; set; }
    public bool ModuleFunction { get; set; }
}
