namespace DotRuby.Interpreter;

public sealed partial class RubyInterpreter
{
    private readonly record struct ResolvedFeature(string Identity, string DisplayPath);

    private RubyValue RequireFeature(RubyValue feature, SourceContext? sourceContext, bool relative)
    {
        var directory = relative
            ? sourceContext?.Directory ?? throw CreateLoadError("cannot infer basepath", path: null)
            : null;

        var requested = CoerceFeatureName(feature);
        if (requested.IndexOf('\0') >= 0)
            throw new RubyRaisedException(new RubyException(argumentErrorClass, "path name contains null byte"), -1);

        if (!relative && IsVirtualLogicalFeatureLoaded(requested))
            return rubyFalse;
        if (!relative && !IsExplicitPath(requested) && IsLoadedFromActiveLoadPath(requested))
            return rubyFalse;
        if (!relative && Path.IsPathFullyQualified(requested) && requested.EndsWith(".rb", StringComparison.Ordinal) &&
            IsExactLoadedPath(requested))
            return rubyFalse;

        var resolved = relative ? ResolveRelative(requested, directory!) : ResolveRequire(requested);
        if (resolved is null)
        {
            var missingPath = relative ? Path.GetFullPath(Path.Combine(directory!, requested)) : requested;
            throw CreateLoadError($"cannot load such file -- {missingPath}", missingPath);
        }

        if (IsFeatureLoaded(resolved.Value) || !loadingFeatures.Add(resolved.Value.Identity))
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

    private string CoerceFeatureName(RubyValue value)
    {
        if (value.Reference is RubyString text)
            return text.Value;

        var pathMethod = GetLookupClass(value).FindMethod("to_path");
        var context = new RubyCallContext(value, -1, AllowsPrivate: true);
        var path = pathMethod is null ? value : value.SendMessage(this, "to_path", [], in context);
        if (path.Reference is RubyString pathText)
            return pathText.Value;

        var stringMethod = GetLookupClass(path).FindMethod("to_str");
        if (stringMethod is null)
            throw ClassTypeError(-1, "no implicit conversion of object into String");
        var converted = path.SendMessage(this, "to_str", [], new RubyCallContext(path, -1, AllowsPrivate: true));
        return converted.Reference is RubyString convertedText
            ? convertedText.Value
            : throw ClassTypeError(-1, "can't convert object to String");
    }

    private ResolvedFeature? ResolveRequire(string requested)
    {
        if (IsExplicitPath(requested))
            return ResolveRubyFile(Path.GetFullPath(requested));

        foreach (var entry in loadPath.Elements)
        {
            if (entry.Reference is not RubyString directory)
                continue;
            var resolved = ResolveRubyFile(Path.Combine(directory.Value, requested));
            if (resolved is not null)
                return resolved;
        }
        return null;
    }

    // CRuby consults the live feature list against the current load-path
    // candidates, not only the first file that would otherwise be selected.
    private bool IsLoadedFromActiveLoadPath(string requested)
    {
        foreach (var entry in loadPath.Elements)
        {
            if (entry.Reference is not RubyString directory)
                continue;
            var candidate = ResolveRubyFile(Path.Combine(directory.Value, requested));
            if (candidate is { } feature && IsFeatureLoaded(feature))
                return true;
        }
        return false;
    }

    private ResolvedFeature? ResolveRelative(string requested, string directory) =>
        ResolveRubyFile(Path.GetFullPath(Path.Combine(directory, requested)));

    private ResolvedFeature? ResolveRubyFile(string candidate)
    {
        var rubyPath = candidate.EndsWith(".rb", StringComparison.Ordinal) ? candidate : candidate + ".rb";
        if (!File.Exists(rubyPath))
            return null;

        var display = Path.GetFullPath(rubyPath);
        return new ResolvedFeature(CanonicalSourcePath(display), display);
    }

    private bool IsFeatureLoaded(ResolvedFeature feature)
    {
        foreach (var entry in loadedFeatures.Elements)
        {
            if (entry.Reference is not RubyString text)
                continue;
            if (TryCanonicalExistingPath(text.Value, out var identity) && identity == feature.Identity)
                return true;
            if (Path.IsPathFullyQualified(text.Value) && Path.GetFullPath(text.Value) == feature.DisplayPath)
                return true;
        }
        return false;
    }

    private bool IsVirtualLogicalFeatureLoaded(string requested)
    {
        foreach (var value in loadedFeatures.Elements)
            if (value.Reference is RubyString text && !Path.IsPathFullyQualified(text.Value) &&
                IsLogicalFeatureEquivalent(text.Value, requested))
                return true;
        return false;
    }

    private bool IsExactLoadedPath(string requested)
    {
        var fullPath = Path.GetFullPath(requested);
        foreach (var value in loadedFeatures.Elements)
            if (value.Reference is RubyString text && Path.IsPathFullyQualified(text.Value) &&
                Path.GetFullPath(text.Value) == fullPath)
                return true;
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

    private static string CanonicalSourcePath(string path)
    {
        var fullPath = Path.GetFullPath(path);
        var resolved = new FileInfo(fullPath).ResolveLinkTarget(returnFinalTarget: true);
        return resolved is null ? fullPath : Path.GetFullPath(resolved.FullName);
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
}
