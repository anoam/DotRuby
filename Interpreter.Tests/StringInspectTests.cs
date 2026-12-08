using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringInspectTests
{
    [Theory]
    [InlineData(false, false, "UTF-8")]
    [InlineData(false, true, "UTF-8")]
    [InlineData(true, false, "UTF-8")]
    [InlineData(true, true, "UTF-8")]
    [InlineData(false, false, "US-ASCII")]
    [InlineData(false, true, "US-ASCII")]
    [InlineData(true, false, "US-ASCII")]
    [InlineData(true, true, "US-ASCII")]
    [InlineData(false, false, "ASCII-8BIT")]
    [InlineData(false, true, "ASCII-8BIT")]
    [InlineData(true, false, "ASCII-8BIT")]
    [InlineData(true, true, "ASCII-8BIT")]
    public void InspectReturnsFreshMutableUtf8WithoutChangingSource(bool json, bool optimize, string encoding)
    {
        // Exact tokens reuse cycle2-tester raw CRuby 3.3.5/3.4.11 oracles.
        (string Literal, string Display)[] cases =
        [
            ("\"\"", "\"\""),
            ("\"plain # #z\"", "\"plain # #z\""),
            ("\"\\\"\\\\\"", "\"\\\"\\\\\""),
            ("\"\\a\\b\\t\\n\\v\\f\\r\\e\"", "\"\\a\\b\\t\\n\\v\\f\\r\\e\""),
            ("\"\\x00\\x01\\x7F\"", encoding == "UTF-8" ? "\"\\u0000\\u0001\\u007F\"" : "\"\\x00\\x01\\x7F\""),
            ("\"\\#{x}\\#@x\\#@@x\\#$x#\"", "\"\\#{x}\\#@x\\#@@x\\#$x#\""),
            ("\"\\x80\\xBF\\xC0\\xC1\\xF5\\xFF\"", "\"\\x80\\xBF\\xC0\\xC1\\xF5\\xFF\""),
            ("\"\\xE2\\x82\"", "\"\\xE2\\x82\""),
            ("\"\\xED\\xA0\\x80\"", "\"\\xED\\xA0\\x80\""),
            ("\"\\xF4\\x90\\x80\\x80\"", "\"\\xF4\\x90\\x80\\x80\""),
            ("\"\\xC3\\xA9\\xFF\\xF0\\x9F\\x98\\x80\"", encoding == "UTF-8" ? "\"é\\xFF😀\"" : "\"\\xC3\\xA9\\xFF\\xF0\\x9F\\x98\\x80\""),
            ("\"\\xC3\\xA9\".b", "\"\\xC3\\xA9\"")
        ];
        if (encoding == "UTF-8")
            cases = [.. cases, ("\"\\u0085\\u2028\\u0378\\u{10FFFF}\"", "\"\\u0085\\u2028\\u0378\\u{10FFFF}\"")];
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        foreach (var (literal, display) in cases)
        {
            var source = $$"""
                # encoding: {{encoding}}
                value = {{literal}}
                before_bytes = value.bytes
                before_encoding = value.encoding
                before_valid = value.valid_encoding?
                first = value.inspect
                second = value.inspect { raise "block called" }
                puts first, first.class, first.encoding.name, first.valid_encoding?
                first.tr!('"', '!')
                puts first == second, second, value.inspect
                puts value.bytes == before_bytes, value.encoding == before_encoding
                puts value.valid_encoding? == before_valid
                """;
            using var script = runtime.PrepareBytecode(source, useJson: json);
            for (var run = 0; run < 2; run++)
            {
                output.GetStringBuilder().Clear();
                script.Execute();
                Assert.Equal($"{display}\nString\nUTF-8\ntrue\nfalse\n{display}\n{display}\ntrue\ntrue\ntrue\n", output.ToString());
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InspectUsesRubyArityAndOrdinaryDispatchWithoutChangingDiagnostics(bool json, bool optimize)
    {
        const string source = """
            class String
              def to_s; raise "to_s callback"; end
            end
            puts "alpha".inspect
            begin
              "alpha".inspect(1)
            rescue ArgumentError => error
              puts error.class, error.message
            end
            begin
              "alpha".inspect(1, 2)
            rescue ArgumentError => error
              puts error.class, error.message
            end
            begin
              "alpha".inspect(foo: 1)
            rescue ArgumentError => error
              puts error.class, error.message
            end
            class String
              def inspect; "overridden"; end
            end
            puts "alpha".inspect
            puts({"alpha" => "a\xFF"})
            begin
              "a\xFF" => nil
            rescue NoMatchingPatternError => error
              puts error.message
            end
            """;
        const string expected = "\"alpha\"\nArgumentError\nwrong number of arguments (given 1, expected 0)\n" +
            "ArgumentError\nwrong number of arguments (given 2, expected 0)\n" +
            "ArgumentError\nwrong number of arguments (given 1, expected 0)\noverridden\n" +
            "{overridden=>overridden}\n\"a\\xFF\": no matching pattern\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
