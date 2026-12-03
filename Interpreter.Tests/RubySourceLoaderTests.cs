using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RubySourceLoaderTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequireUsesExplicitLoadPathsNormalizedIdentityAndLiveAliases(bool json)
    {
        using var files = new LoaderFiles();
        var feature = files.Write("lib/feature.rb", "$feature_count = ($feature_count || 0) + 1\n");
        var main = files.Write("main.rb", $$"""
            puts require 'lib/feature'
            puts require '{{RubyPath(Path.Combine(files.Root, "lib", ".", "feature"))}}'
            puts $feature_count
            $: << 'load-path-alias'
            puts $LOAD_PATH
            $" << 'loaded-features-alias'
            puts $LOADED_FEATURES
            """);

        Assert.Equal($"true\nfalse\n1\n{files.Root}\nload-path-alias\n{feature}\nloaded-features-alias\n",
            RunFile(main, files.Root, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LoadedFeaturesCanBePrepopulatedButLoaderGlobalsAreReadOnly(bool json)
    {
        using var files = new LoaderFiles();
        var preloaded = files.Write("preloaded.rb", "$preloaded_side_effect = 1\n");
        var main = files.Write("main.rb", $$"""
            $" << '{{RubyPath(preloaded)}}'
            puts require 'preloaded'
            puts $preloaded_side_effect
            """);

        Assert.Equal("false\n\n", RunFile(main, files.Root, json));
        foreach (var assignment in new[] { "$LOAD_PATH = []", "$: = []", "$LOADED_FEATURES = []", "$\" = []" })
        {
            using var output = new StringWriter();
            var interpreter = CreateInterpreter(output, files.Root);
            using var script = json ? interpreter.PrepareJson(assignment) : interpreter.Prepare(assignment);

            var error = Assert.Throws<RubyRaisedException>(() => script.Execute());
            Assert.Equal("NameError", error.Error.Class.Name);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadOnlyLoaderGlobalsEvaluateRhsBeforeTheirExactError(bool json)
    {
        using var files = new LoaderFiles();
        var main = files.Write("main.rb", """
            $assignment_side_effect = 0
            begin
              $LOAD_PATH = ($assignment_side_effect = 1)
            rescue NameError => error
              puts error.message
            end
            begin
              $: = ($assignment_side_effect = 2)
            rescue NameError => error
              puts error.message
            end
            begin
              $-I = ($assignment_side_effect = 3)
            rescue NameError => error
              puts error.message
            end
            begin
              $LOADED_FEATURES = ($assignment_side_effect = 4)
            rescue NameError => error
              puts error.message
            end
            begin
              $" = ($assignment_side_effect = 5)
            rescue NameError => error
              puts error.message
            end
            puts $assignment_side_effect
            begin
              $: = raise('right-hand side failed')
            rescue RuntimeError => error
              puts error.message
            end
            $LOAD_PATH ||= ($assignment_side_effect = 99)
            puts $assignment_side_effect
            begin
              $LOADED_FEATURES &&= ($assignment_side_effect = 18)
            rescue NameError => error
              puts error.message
            end
            puts $assignment_side_effect
            """);

        Assert.Equal("""
            $LOAD_PATH is a read-only variable
            $: is a read-only variable
            $-I is a read-only variable
            $LOADED_FEATURES is a read-only variable
            $" is a read-only variable
            5
            right-hand side failed
            5
            $LOADED_FEATURES is a read-only variable
            18
            """ + "\n", RunFile(main, files.Root, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RemovingLoadedFeatureMakesItLoadableAgain(bool json)
    {
        using var files = new LoaderFiles();
        var feature = files.Write("feature.rb", "$feature_count = ($feature_count || 0) + 1\n");
        var main = files.Write("main.rb", $$"""
            puts require 'feature'
            puts $LOADED_FEATURES.delete('{{RubyPath(feature)}}')
            puts require 'feature'
            puts $feature_count
            """);

        Assert.Equal($"true\n{feature}\ntrue\n2\n", RunFile(main, files.Root, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BareRequireUsesTheLiveLoadPath(bool json)
    {
        using var files = new LoaderFiles();
        var alternate = Path.Combine(files.Root, "alternate");
        files.Write("alternate/from_live_path.rb", "LivePathValue = 17\n");
        var main = files.Write("main.rb", $$"""
            $: << '{{RubyPath(alternate)}}'
            puts require 'from_live_path'
            puts LivePathValue
            """);

        Assert.Equal("true\n17\n", RunFile(main, files.Root, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BareRequireRecognizesAnAlreadyLoadedFeatureInALaterLoadPath(bool json)
    {
        using var files = new LoaderFiles();
        var first = Path.Combine(files.Root, "first");
        var second = Path.Combine(files.Root, "second");
        var firstFeature = files.Write("first/name.rb", "$first_name = 1\n");
        files.Write("second/name.rb", "$second_name = 2\n");
        var main = files.Write("second/main.rb", """
            puts require_relative 'name'
            puts require 'name'
            puts $second_name
            puts $first_name
            """);
        using var output = new StringWriter();
        var interpreter = CreateInterpreter(output, first, second);
        using var script = json ? interpreter.PrepareFileJson(main) : interpreter.PrepareFile(main);

        script.Execute();
        File.Delete(firstFeature);
        script.Execute();

        Assert.Equal("true\nfalse\n2\n\nfalse\nfalse\n2\n\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequireRelativeUsesTheDefiningFileForMethodsAndBlocks(bool json)
    {
        using var files = new LoaderFiles();
        files.Write("nested/neighbor.rb", "MethodValue = 9\n");
        files.Write("caller/neighbor.rb", "CallerValue = 13\n");
        files.Write("support/block_value.rb", "BlockValue = 11\n");
        files.Write("nested/definition.rb", """
            class DeferredFeature
              def method_value
                puts require_relative 'neighbor'
                MethodValue
              end
            end
            $deferred_feature_block = -> { require_relative '../support/block_value' }
            """);
        var main = files.Write("caller/call.rb", """
            puts require_relative '../nested/definition'
            puts DeferredFeature.new.method_value
            puts require_relative 'neighbor'
            puts CallerValue
            puts DeferredFeature.new.method_value
            puts $deferred_feature_block.call
            puts $deferred_feature_block.call
            """);

        Assert.Equal("true\ntrue\n9\ntrue\n13\nfalse\n9\ntrue\nfalse\n", RunFile(main, files.Root, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RequireDetectsCyclesAndKeepsLoadedFeaturesPerRuntime(bool json)
    {
        using var files = new LoaderFiles();
        files.Write("a.rb", "puts require_relative 'b'\n");
        files.Write("b.rb", "puts require_relative 'a'\n");
        files.Write("feature.rb", "$runtime_loads = ($runtime_loads || 0) + 1\n");
        var cycle = files.Write("cycle.rb", "puts require 'a'\n");
        var one = files.Write("one.rb", "puts require 'feature'\nputs $runtime_loads\n");

        Assert.Equal("false\ntrue\ntrue\n", RunFile(cycle, files.Root, json));
        Assert.Equal("true\n1\n", RunFile(one, files.Root, json));
        Assert.Equal("true\n1\n", RunFile(one, files.Root, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FailedLoadsCanRetryAndMissingRequireExposesOriginalPath(bool json)
    {
        using var files = new LoaderFiles();
        var syntax = files.Write("syntax_failure.rb", "puts(\n");
        var runtime = files.Write("runtime_failure.rb", "missing_loader_method\n");
        var syntaxMain = files.Write("syntax_main.rb", "puts require 'syntax_failure'\n");
        var runtimeMain = files.Write("runtime_main.rb", "puts require 'runtime_failure'\n");
        var missing = files.Write("missing_main.rb", """
            begin
              require 'logical/missing'
            rescue LoadError => error
              puts error.class, error.path
            end
            begin
              require_relative 'relative/missing'
            rescue LoadError => error
              puts error.class, error.path
            end
            """);

        AssertLoadFailureThenRetry(syntaxMain, syntax, "$syntax_loaded = 1\n", "SyntaxError", files.Root, json);
        AssertLoadFailureThenRetry(runtimeMain, runtime, "$runtime_loaded = 1\n", "NameError", files.Root, json);
        Assert.Equal($"LoadError\nlogical/missing\nLoadError\n{RubyPath(Path.Combine(files.Root, "relative", "missing"))}\n",
            RunFile(missing, files.Root, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AnonymousSourcesRejectRequireRelative(bool json)
    {
        using var output = new StringWriter();
        var interpreter = CreateInterpreter(output, Path.GetTempPath());
        using var script = json ? interpreter.PrepareJson("require_relative 'feature'") : interpreter.Prepare("require_relative 'feature'");

        var error = Assert.Throws<RubyRaisedException>(() => script.Execute());
        Assert.Equal("LoadError", error.Error.Class.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExecuteFileEntrypointsRetainFileSourceContext(bool json)
    {
        using var files = new LoaderFiles();
        files.Write("child.rb", "puts 'child'\n");
        var main = files.Write("main.rb", "puts require_relative 'child'\n");
        using var output = new StringWriter();
        var interpreter = CreateInterpreter(output, files.Root);

        _ = json ? interpreter.ExecuteFileJson(main) : interpreter.ExecuteFile(main);

        Assert.Equal("child\ntrue\n", output.ToString());
    }

    private static void AssertLoadFailureThenRetry(string main, string failedFeature, string repairedSource,
        string expectedError, string root, bool json)
    {
        using var output = new StringWriter();
        var interpreter = CreateInterpreter(output, root);
        using var script = json ? interpreter.PrepareFileJson(main) : interpreter.PrepareFile(main);

        var error = Assert.Throws<RubyRaisedException>(() => script.Execute());
        Assert.Equal(expectedError, error.Error.Class.Name);

        File.WriteAllText(failedFeature, repairedSource);
        script.Execute();
        script.Execute();
        Assert.Equal("true\nfalse\n", output.ToString());
    }

    private static string RunFile(string main, string root, bool json)
    {
        using var output = new StringWriter();
        var interpreter = CreateInterpreter(output, root);
        using var script = json ? interpreter.PrepareFileJson(main) : interpreter.PrepareFile(main);
        script.Execute();
        return output.ToString();
    }

    private static RubyInterpreter CreateInterpreter(TextWriter output, params string[] loadPaths) =>
        new(output, optimizer: null, new RubyInterpreterOptions { LoadPaths = loadPaths });

    private static string RubyPath(string path) => Path.GetFullPath(path).Replace('\\', '/').Replace("'", "\\'");

    private sealed class LoaderFiles : IDisposable
    {
        internal LoaderFiles()
        {
            Root = Path.Combine(Path.GetTempPath(), $"dotruby-loader-tests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Root);
        }

        internal string Root { get; }

        internal string Write(string relativePath, string source)
        {
            var path = Path.Combine(Root, relativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, source);
            return Path.GetFullPath(path);
        }

        public void Dispose() => Directory.Delete(Root, recursive: true);
    }
}
