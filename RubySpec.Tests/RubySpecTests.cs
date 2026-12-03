using System.Text.Json;
using DotRuby.Interpreter;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace DotRuby.RubySpec.Tests;

public sealed class RubySpecTests
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private static readonly Dictionary<(string, string), Example> Examples =
        Read<Example[]>("Cases.json").ToDictionary(example => (example.Version, example.Location));

    private static readonly Dictionary<string, Exclusion> Exclusions = ReadExclusions();

    public static IEnumerable<object[]> Cases => Examples.Values.Select(example => new object[] { example.Version, example.Location });

    [RubySpecTheory]
    [MemberData(nameof(Cases))]
    public void MatchesRubySpec(string version, string location)
    {
        var example = Examples[(version, location)];
        var sourceLocation = $"Ruby {version}: {example.Id} (line {example.Line})";
        using var output = new StringWriter();
        var interpreter = example.SetupSource is null
            ? new RubyInterpreter(output)
            : new RubyInterpreter(output, optimizer: null, new RubyInterpreterOptions
            {
                LoadPaths = [Path.Combine(AppContext.BaseDirectory, "Upstream", version, "stdlib", "base64")]
            });
        if (example.SetupSource is { } setup)
            interpreter.Execute(setup);
        if (example.ErrorClass is { } errorClass)
        {
            var error = Assert.Throws<RubyRaisedException>(() =>
            {
                if (errorClass == "SyntaxError")
                    using (interpreter.Prepare(example.Source)) { }
                else
                    interpreter.Execute(example.Source);
            });

            Assert.Equal(errorClass, error.Error.Class.Name);
            if (example.ErrorPattern is { } pattern)
                Assert.Matches(pattern, error.Message);
        }
        else
        {
            interpreter.Execute(example.Source);
            var expected = string.Concat(Enumerable.Repeat("TrueClass\n", example.Checks));
            Assert.True(output.ToString() == expected,
                $"{sourceLocation}\nExpected:\n{expected}Actual:\n{output}");
        }
    }

    internal static string? SkipReason(string version, string location)
    {
        if (Environment.GetEnvironmentVariable("DOTRUBY_RUN_SKIPPED_SPECS") == "1")
            return null;

        var id = Examples[(version, location)].Id;
        var exclusion = Exclusions.GetValueOrDefault($"{version} | {id}") ?? Exclusions.GetValueOrDefault(id);
        return exclusion is null ? null : $"[{exclusion.Milestone}] {exclusion.Reason}";
    }

    private static Dictionary<string, Exclusion> ReadExclusions()
    {
        var milestones = Read<Dictionary<string, string>>("Milestones.json");
        var exclusions = Read<Dictionary<string, Exclusion>>("Skips.json");
        foreach (var (key, exclusion) in exclusions)
        {
            if (!milestones.ContainsKey(exclusion.Milestone) || string.IsNullOrWhiteSpace(exclusion.Reason))
                throw new InvalidDataException($"Invalid milestone or reason for {key}.");
            if (!Examples.Values.Any(example => key == example.Id || key == $"{example.Version} | {example.Id}"))
                throw new InvalidDataException($"No RubySpec example matches skip entry {key}.");
        }
        return exclusions;
    }

    private static T Read<T>(string path) =>
        JsonSerializer.Deserialize<T>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, path)), JsonOptions)
        ?? throw new InvalidDataException($"Empty RubySpec manifest: {path}.");

    private sealed record Example(string Version, string Id, int Line, string Source, int Checks,
        string? ErrorClass, string? ErrorPattern, string? SetupSource)
    {
        public string Location => $"{Id.Split(" | ", 2)[0]}:{Line}";
    }

    private sealed record Exclusion(string Milestone, string Reason);
}

[XunitTestCaseDiscoverer("DotRuby.RubySpec.Tests.RubySpecDiscoverer", "RubySpec.Tests")]
internal sealed class RubySpecTheoryAttribute : TheoryAttribute;

public sealed class RubySpecDiscoverer(IMessageSink diagnosticMessageSink) : TheoryDiscoverer(diagnosticMessageSink)
{
    protected override IEnumerable<IXunitTestCase> CreateTestCasesForDataRow(
        ITestFrameworkDiscoveryOptions discoveryOptions, ITestMethod testMethod, IAttributeInfo theoryAttribute,
        object[] dataRow)
    {
        var reason = RubySpecTests.SkipReason((string)dataRow[0], (string)dataRow[1]);
        return reason is null
            ? base.CreateTestCasesForDataRow(discoveryOptions, testMethod, theoryAttribute, dataRow)
            : CreateTestCasesForSkippedDataRow(discoveryOptions, testMethod, theoryAttribute, dataRow, reason);
    }
}
