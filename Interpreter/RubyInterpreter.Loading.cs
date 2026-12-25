using System.Runtime.CompilerServices;
using System.Text;

namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly record struct ResolvedFeature(string Identity, string DisplayPath);
    private const int MaximumPathCoercionDepth = 128;
    private const int MaximumLoadDepth = 128;
    private int pathCoercionDepth;
    private int loadDepth;

    private RubyValue KernelLoad(RubyValue receiver, ReadOnlySpan<RubyValue> arguments, RubyBlock? block,
        AncestorEntry owner, SourceContext? sourceContext, RubyMethodDefinitionPolicy? definitionPolicy)
    {
        if (arguments.Length is < 1 or > 2)
            throw CreateBinaryMessageError(argumentErrorClass,
                $"wrong number of arguments (given {arguments.Length}, expected 1..2)", block);
        if (loadDepth >= MaximumLoadDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();

        loadDepth++;
        try
        {
            var filename = CoercePathString(arguments[0], block);
            var source = ResolveLoad(filename, sourceContext?.UseJson == true, block) ?? throw CreateLoadError(filename, block);
            if (arguments.Length == 2 && IsTruthy(arguments[1]))
                throw CreateBinaryMessageError(argumentErrorClass, "wrapped load is unsupported", block);

            using var script = PrepareLoadFile(source, filename, block);
            script.Execute();
            return rubyTrue;
        }
        finally
        {
            loadDepth--;
        }
    }

    private SourceContext? ResolveLoad(RubyString filename, bool useJson, RubyBlock? block)
    {
        const string nullByteMessage = "string contains null byte";
        CheckPathNullByte(filename, block, nullByteMessage);
        var decodable = TryDecodeUtf8(filename.Bytes, out var requested);
        var pathForm = decodable ? requested : Encoding.Latin1.GetString(filename.Bytes);
        if (IsExplicitPath(pathForm))
            return decodable ? ResolveLoadCandidate(Path.GetFullPath(requested), useJson) : null;

        var directories = ExpandLoadPath(block);
        // A load-path callback can change the supplied String before file lookup begins.
        CheckPathNullByte(filename, block, nullByteMessage);
        if (!TryDecodeUtf8(filename.Bytes, out requested) || requested.Length == 0)
            return null;
        foreach (var directory in directories)
        {
            var resolved = ResolveLoadCandidate(Path.GetFullPath(Path.Combine(directory, requested)), useJson);
            if (resolved is not null)
                return resolved;
        }
        return ResolveLoadCandidate(requested, useJson, filename);
    }

    private SourceContext? ResolveLoadCandidate(string path, bool useJson, RubyString? originalDisplay = null)
    {
        if (!File.Exists(path))
            return null;
        var display = originalDisplay is null ? new RubyString(stringClass, utf8Encoding, path)
            : new RubyString(stringClass, originalDisplay.Encoding, originalDisplay.Bytes.ToArray());
        return new SourceContext(CanonicalSourcePath(path), useJson) { DisplayFilename = display };
    }

    private PreparedScript PrepareLoadFile(SourceContext source, RubyString filename, RubyBlock? block)
    {
        try
        {
            return PrepareFileSource(source);
        }
        catch (IOException error) when (error is FileNotFoundException or DirectoryNotFoundException)
        {
            throw CreateLoadError(filename, block);
        }
    }

    private RubyValue RequireFeature(RubyValue feature, SourceContext? sourceContext, bool relative, RubyBlock? block)
    {
        var directory = relative
            ? sourceContext?.Directory ?? throw CreateLoadError("cannot infer basepath", path: null)
            : null;

        var path = CoercePathString(feature, block);
        CheckPathNullByte(path, block);
        var requested = path.Value;
        var knownFeatures = SnapshotLoadedFeatures(block);

        ResolvedFeature? resolved;
        if (relative || Path.IsPathFullyQualified(requested))
        {
            var absolute = Path.GetFullPath(relative ? Path.Combine(directory!, requested) : requested);
            if (absolute.EndsWith(".rb", StringComparison.Ordinal) && knownFeatures.Contains(absolute))
                return rubyFalse;
            resolved = ResolveRubyFile(absolute);
        }
        else
        {
            var sourceExtension = requested.EndsWith(".rb", StringComparison.Ordinal);
            if (sourceExtension || !Path.GetFileName(requested).Contains('.')
                ? IsIndexedFeatureLoaded(requested, sourceExtension, knownFeatures, block)
                : knownFeatures.Any(loaded => !Path.IsPathFullyQualified(loaded) && IsLogicalFeatureEquivalent(loaded, requested)))
                return rubyFalse;
            resolved = IsExplicitPath(requested)
                ? ResolveRubyFile(Path.GetFullPath(requested))
                : ResolveRequire(requested, ExpandLoadPath(block));
        }
        if (resolved is null)
        {
            var missingPath = relative ? Path.GetFullPath(Path.Combine(directory!, requested)) : requested;
            throw CreateLoadError($"cannot load such file -- {missingPath}", missingPath);
        }

        if (IsFeatureLoaded(resolved.Value, block) || !loadingFeatures.TryAdd(resolved.Value.Identity, resolved.Value.DisplayPath))
            return rubyFalse;

        try
        {
            using var script = resolved.Value.DisplayPath.EndsWith(".rb", StringComparison.Ordinal)
                ? sourceContext?.UseJson == true ? PrepareFileJson(resolved.Value.DisplayPath) : PrepareFile(resolved.Value.DisplayPath)
                : throw new InvalidOperationException("Resolved non-Ruby feature.");
            script.Execute();
            loadedFeatures.Append(new RubyString(stringClass, resolved.Value.DisplayPath));
            return rubyTrue;
        }
        finally
        {
            loadingFeatures.Remove(resolved.Value.Identity);
        }
    }

    private RubyString CoercePathString(RubyValue value, RubyBlock? block)
    {
        if (value.Reference is RubyString text)
            return text;
        if (pathCoercionDepth >= MaximumPathCoercionDepth || !RuntimeHelpers.TryEnsureSufficientExecutionStack())
            throw SystemStackError();

        pathCoercionDepth++;
        try
        {
            var converted = CheckNativeProtocol(value, "to_path", [], refreshDirectLookup: true, initializeArityError: true);
            return StrictToString(converted.IsUnset ? value : converted, block);
        }
        finally
        {
            pathCoercionDepth--;
        }
    }

    private void CheckPathNullByte(RubyString text, RubyBlock? block, string message = "path name contains null byte")
    {
        if (text.Bytes.Contains((byte)0))
            throw CreateBinaryMessageError(argumentErrorClass, message, block);
    }

    private List<string> ExpandLoadPath(RubyBlock? block)
    {
        var expanded = new List<string>(loadPath.Count);
        // A callback can modify the array before we read the next index.
        for (var index = 0; index < loadPath.Count; index++)
        {
            var entry = loadPath[index];
            var directory = CoercePathString(entry, block);
            if (entry.Reference is RubyString)
                StringFreeze(entry, [], block: null);
            CheckPathNullByte(directory, block);
            if (!directory.Bytes.IsEmpty && TryDecodeUtf8(directory.Bytes, out var text))
                expanded.Add(CanonicalDirectoryPath(Path.GetFullPath(text)));
        }
        return expanded;
    }

    private ResolvedFeature? ResolveRequire(string requested, List<string> loadDirectories)
    {
        foreach (var directory in loadDirectories)
        {
            var resolved = ResolveRubyFile(Path.Combine(directory, requested));
            if (resolved is not null)
                return resolved;
        }
        return null;
    }

    private bool IsIndexedFeatureLoaded(string requested, bool sourceExtension, List<string> knownFeatures, RubyBlock? block)
    {
        // Consult the snapshot in order. A matching logical entry can avoid
        // callbacks, but an earlier absolute match starts the first expansion.
        List<string>? directories = null;
        var logical = !IsExplicitPath(requested);
        var rubyPath = sourceExtension ? requested : requested + ".rb";
        var suffix = Path.DirectorySeparatorChar + rubyPath.Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar);
        foreach (var loaded in knownFeatures)
        {
            if (!Path.IsPathFullyQualified(loaded))
            {
                if (logical ? IsLogicalFeatureEquivalent(loaded, requested) : loaded == rubyPath)
                    return true;
                continue;
            }
            if (!logical || !loaded.EndsWith(suffix, StringComparison.Ordinal))
                continue;

            directories ??= ExpandLoadPath(block);
            if (directories.Any(directory => Path.GetFullPath(Path.Combine(directory, rubyPath)) == loaded))
                return true;
        }

        directories ??= ExpandLoadPath(block);
        return logical && sourceExtension && directories.Any(directory =>
            loadingFeatures.ContainsValue(Path.GetFullPath(Path.Combine(directory, rubyPath))));
    }

    private List<string> SnapshotLoadedFeatures(RubyBlock? block)
    {
        var paths = new List<string>();
        foreach (var entry in loadedFeatures.Elements)
        {
            if (entry.Reference is not RubyString text)
                continue;
            CheckPathNullByte(text, block);
            if (TryDecodeUtf8(text.Bytes, out var path))
                paths.Add(Path.IsPathFullyQualified(path) ? Path.GetFullPath(path) : path);
        }
        return paths;
    }

    private static string AbsoluteRubyPath(string candidate) =>
        Path.GetFullPath(candidate.EndsWith(".rb", StringComparison.Ordinal) ? candidate : candidate + ".rb");

    private ResolvedFeature? ResolveRubyFile(string candidate)
    {
        var display = AbsoluteRubyPath(candidate);
        if (!File.Exists(display))
            return null;

        return new ResolvedFeature(CanonicalSourcePath(display), display);
    }

    private bool IsFeatureLoaded(ResolvedFeature feature, RubyBlock? block)
    {
        foreach (var path in SnapshotLoadedFeatures(block))
        {
            if (path == feature.DisplayPath || TryCanonicalExistingPath(path, out var identity) && identity == feature.Identity)
                return true;
        }
        return false;
    }

    private static bool IsExplicitPath(string requested) => Path.IsPathFullyQualified(requested) ||
        requested.StartsWith("./", StringComparison.Ordinal) || requested.StartsWith("../", StringComparison.Ordinal);

    private static bool IsLogicalFeatureEquivalent(string left, string right)
    {
        var normalizedLeft = NormalizeLogicalFeature(left).Replace('\\', '/');
        var normalizedRight = NormalizeLogicalFeature(right).Replace('\\', '/');
        return !IsExplicitPath(right) && normalizedLeft == normalizedRight;
    }

    private static string NormalizeLogicalFeature(string value) => value.EndsWith(".rb", StringComparison.Ordinal)
        ? value[..^3]
        : value;

    private static string CanonicalDirectoryPath(string path)
    {
        var directory = new DirectoryInfo(path);
        return directory.Exists ? ResolveExistingDirectory(directory) : path;

        static string ResolveExistingDirectory(DirectoryInfo directory)
        {
            var target = directory.ResolveLinkTarget(returnFinalTarget: true);
            if (target is not null)
                return target.FullName;
            return directory.Parent is { } parent
                ? Path.Combine(ResolveExistingDirectory(parent), directory.Name)
                : directory.FullName;
        }
    }

    private static string CanonicalSourcePath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var resolved = new FileInfo(fullPath).ResolveLinkTarget(returnFinalTarget: true);
        var target = resolved?.FullName ?? fullPath;
        return Path.GetDirectoryName(target) is { } directory
            ? Path.Combine(CanonicalDirectoryPath(directory), Path.GetFileName(target))
            : target;
    }

    private static bool TryCanonicalExistingPath(string path, out string canonical)
    {
        if (File.Exists(path))
        {
            canonical = CanonicalSourcePath(path);
            return true;
        }
        canonical = "";
        return false;
    }

    private RubyRaisedException CreateLoadError(string message, string? path)
    {
        var error = new RubyException(loadErrorClass, message);
        if (path is not null)
            error.WriteInstanceVariable("path", new RubyString(stringClass, path));
        return new RubyRaisedException(error, -1);
    }

    private RubyRaisedException CreateLoadError(RubyString filename, RubyBlock? block)
    {
        var message = InspectDiagnostic("cannot load such file -- ", filename);
        var error = CreateException(loadErrorClass, [message], block);
        MutableInstanceVariableReceiver(error, block, offset: -1).WriteInstanceVariable("path", filename);
        return new RubyRaisedException(error, -1);
    }
}
