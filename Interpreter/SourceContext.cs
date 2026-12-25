namespace DotRuby.Interpreter;

// The display name is Ruby data, independent of the filesystem lookup base.
internal sealed record SourceContext(string? Path, bool UseJson)
{
    public string? Directory => Path is null ? ExplicitEvalDirectory : System.IO.Path.GetDirectoryName(Path);
    internal RubyString? DisplayFilename { get; init; }
    internal string? ExplicitEvalDirectory { get; init; }
    internal int FirstLine { get; init; } = 1;
    private int[] LineStarts { get; init; } = [];
    internal RubyEncodingKind Encoding { get; init; }
    // Source coordinates survive reconstruction of the public plan records.
    internal IReadOnlyDictionary<int, RubyInterpreter.LocalScope>? LocalScopes { get; init; }
    internal Dictionary<int, int>? CallOrigins { get; init; }
    internal RubyInterpreter.LocalScope? EvalLocals { get; init; }
    internal bool IsEval { get; init; }

    internal int CallOrigin(int offset) => CallOrigins?.GetValueOrDefault(offset, offset) ?? offset;

    internal SourceContext WithSourceLines(ReadOnlySpan<byte> source)
    {
        var starts = new List<int>();
        for (var i = 0; i < source.Length; i++)
            if (source[i] == (byte)'\n')
                starts.Add(i + 1);
        return this with { LineStarts = starts.ToArray() };
    }

    internal int LineAt(int offset)
    {
        var index = Array.BinarySearch(LineStarts, offset);
        var precedingNewlines = index < 0 ? ~index : index + 1;
        return unchecked(FirstLine + precedingNewlines);
    }
}
