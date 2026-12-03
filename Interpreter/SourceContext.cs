namespace DotRuby.Interpreter;

// Lexical source for bytecode. Path is null for an anonymous host string;
// UseJson keeps nested required files on the same Prism transport.
internal sealed record SourceContext(string? Path, bool UseJson)
{
    public string? Directory => Path is null ? null : System.IO.Path.GetDirectoryName(Path);
}
