using System.Globalization;
using System.Numerics;
using System.Text.Json;

namespace DotRuby.Interpreter;

internal sealed class PrismLayout(string kind, bool supported, string layout)
{
    public string Kind { get; } = kind;
    public bool Supported { get; } = supported;
    public string[] Fields { get; } = layout.Split(' ', StringSplitOptions.RemoveEmptyEntries);
}

internal sealed class PrismAstNode(PrismLayout layout, int offset, uint flags, object?[] fields)
{
    public const uint SafeNavigation = 4;
    public const uint VariableCall = 8;
    public const uint AttributeWrite = 16;
    public const uint IgnoreVisibility = 32;
    public const uint BeginModifier = 4;
    public const uint ForcedUtf8Encoding = 4;
    public const uint ForcedBinaryEncoding = 8;
    private const uint ForcedUsAsciiEncoding = 16;

    public string Kind => layout.Kind;
    public int Offset { get; } = offset;
    public uint Flags { get; } = flags;

    internal RubyEncodingKind LiteralEncoding(RubyEncodingKind sourceEncoding)
    {
        if ((Flags & ForcedUtf8Encoding) != 0)
            return RubyEncodingKind.Utf8;
        if ((Flags & ForcedBinaryEncoding) != 0)
            return RubyEncodingKind.Ascii8Bit;
        if (Kind == "SymbolNode" && (Flags & ForcedUsAsciiEncoding) != 0)
            return RubyEncodingKind.UsAscii;
        return sourceEncoding;
    }

    public T Get<T>(string name)
    {
        for (var i = 0; i < layout.Fields.Length; i++)
        {
            if (layout.Fields[i].Length > 1 && layout.Fields[i].AsSpan(2).SequenceEqual(name))
                return (T)fields[i]!;
        }

        throw new InvalidDataException($"Prism {Kind} lacks field '{name}'.");
    }

    // Prism's eval scope permits yield even in a nested class body.
    // Restore the lexical boundary before any evaluated code can run.
    internal int? InvalidEvalYield(bool allowed)
    {
        if (Kind == "YieldNode" && !allowed)
            return Offset;

        for (var i = 0; i < fields.Length; i++)
        {
            var childAllowed = Kind switch
            {
                "ClassNode" or "ModuleNode" or "SingletonClassNode" when layout.Fields[i] == "O:body" => false,
                "DefNode" when layout.Fields[i] is "O:parameters" or "O:body" => true,
                "DefinedNode" => true,
                _ => allowed,
            };
            if (fields[i] is PrismAstNode child && child.InvalidEvalYield(childAllowed) is int offset)
                return offset;
            if (fields[i] is PrismAstNode[] children)
                foreach (var node in children)
                    if (node.InvalidEvalYield(childAllowed) is int childOffset)
                        return childOffset;
        }
        return null;
    }

    // Parse-time ID provenance for native rb_check_id. This visits existing
    // private decoded fields before optimizers can erase skipped expressions;
    // ordinary String data and interpolation fragments never pin an ID.
    internal IEnumerable<(string Spelling, RubyEncodingKind Encoding)> StaticIdentifiers(
        RubyEncodingKind sourceEncoding)
    {
        if (!layout.Supported) yield break;
        for (var i = 0; i < fields.Length; i++)
        {
            var kind = layout.Fields[i][0];
            if (kind == 'c' && fields[i] is string name)
                yield return (name, sourceEncoding);
            else if (Kind == "SymbolNode" && kind == 's' && fields[i] is string symbol)
                yield return (symbol, LiteralEncoding(sourceEncoding));
            else if (kind == 'C' && fields[i] is string[] names)
                foreach (var item in names) yield return (item, sourceEncoding);
            else if (fields[i] is PrismAstNode child)
                foreach (var item in child.StaticIdentifiers(sourceEncoding)) yield return item;
            else if (fields[i] is PrismAstNode[] children)
                foreach (var node in children)
                    foreach (var item in node.StaticIdentifiers(sourceEncoding)) yield return item;
        }
    }

    private static readonly Dictionary<string, PrismLayout> LayoutByKind =
        PrismLayouts.Nodes.OfType<PrismLayout>().ToDictionary(layout => layout.Kind, StringComparer.Ordinal);

    public static PrismAstNode? FromJson(JsonElement node)
    {
        if (node.ValueKind == JsonValueKind.Null)
            return null;

        var kind = node.GetProperty("type").GetString()!;
        var layout = LayoutByKind[kind];
        var offset = node.GetProperty("location").GetProperty("start").GetInt32();
        if (!layout.Supported)
            return new PrismAstNode(layout, offset, 0, []);

        uint flags = 0;
        if (kind == "CallNode")
        {
            foreach (var flag in node.GetProperty("CallNodeFlags").EnumerateArray())
            {
                flags |= flag.GetString() switch
                {
                    "SAFE_NAVIGATION" => SafeNavigation,
                    "VARIABLE_CALL" => VariableCall,
                    "ATTRIBUTE_WRITE" => AttributeWrite,
                    "IGNORE_VISIBILITY" => IgnoreVisibility,
                    _ => 0u
                };
            }
        }
        else if (kind == "RangeNode" &&
                 node.GetProperty("RangeFlags").EnumerateArray().Any(flag => flag.ValueEquals("EXCLUDE_END")))
        {
            flags = 4;
        }
        else if (kind is "WhileNode" or "UntilNode" &&
                 node.GetProperty("LoopFlags").EnumerateArray().Any(flag => flag.ValueEquals("BEGIN_MODIFIER")))
        {
            flags = BeginModifier;
        }
        else if (kind is "StringNode" or "SymbolNode")
        {
            foreach (var flag in node.GetProperty(kind == "StringNode" ? "StringFlags" : "SymbolFlags").EnumerateArray())
            {
                flags |= flag.GetString() switch
                {
                    "FORCED_UTF8_ENCODING" => ForcedUtf8Encoding,
                    "FORCED_BINARY_ENCODING" => ForcedBinaryEncoding,
                    "FORCED_US_ASCII_ENCODING" => ForcedUsAsciiEncoding,
                    _ => 0u
                };
            }
        }

        var fields = new object?[layout.Fields.Length];
        for (var i = 0; i < fields.Length; i++)
        {
            var field = layout.Fields[i];
            if (field.Length == 1)
                continue;

            var value = node.GetProperty(field[2..]);
            fields[i] = field[0] switch
            {
                'n' or 'O' => FromJson(value),
                'A' => value.EnumerateArray().Select(item => FromJson(item)!).ToArray(),
                'C' => value.EnumerateArray().Select(item => item.GetString()!).ToArray(),
                'c' or 's' => value.GetString(),
                'v' or 'b' => value.GetInt32(),
                'L' or 'l' => value.ValueKind == JsonValueKind.Null ? null : value.GetProperty("start").GetInt32(),
                'i' => BigInteger.Parse(value.GetRawText(), CultureInfo.InvariantCulture),
                'f' => double.Parse(value.GetString()!.Replace("_", "", StringComparison.Ordinal), CultureInfo.InvariantCulture),
                _ => throw new InvalidDataException($"Unexpected Prism field '{field}'.")
            };
        }

        return new PrismAstNode(layout, offset, flags, fields);
    }
}
