using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringDisplayTests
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
    public void SharedDiagnosticStringsUseByteAwareRubyQuoting(bool json, bool optimize, string encoding)
    {
        // Exact renderings checked against local CRuby 3.3.5 and 3.4.11 inspect.
        (string Literal, string Display)[] cases =
        [
            ("\"\"", "\"\""),
            ("\"plain '# #z\"", "\"plain '# #z\""),
            ("\"\\\"\\\\\"", "\"\\\"\\\\\""),
            ("\"\\a\\b\\t\\n\\v\\f\\r\\e\"", "\"\\a\\b\\t\\n\\v\\f\\r\\e\""),
            ("\"\\x00\\x01\\x06\\x0E\\x1A\\x1C\\x1F\\x7F\"", encoding == "UTF-8" ? "\"\\u0000\\u0001\\u0006\\u000E\\u001A\\u001C\\u001F\\u007F\"" : "\"\\x00\\x01\\x06\\x0E\\x1A\\x1C\\x1F\\x7F\""),
            ("\"\\#{x}\\#@x\\#@@x\\#$x#\"", "\"\\#{x}\\#@x\\#@@x\\#$x#\""),
            ("\"\\x80\\xBF\\xC0\\xC1\\xF5\\xFF\"", "\"\\x80\\xBF\\xC0\\xC1\\xF5\\xFF\""),
            ("\"\\xE2\\x82\"", "\"\\xE2\\x82\""),
            ("\"\\xED\\xA0\\x80\"", "\"\\xED\\xA0\\x80\""),
            ("\"\\xF4\\x90\\x80\\x80\"", "\"\\xF4\\x90\\x80\\x80\""),
            ("\"\\xC3\\xA9\\xFF\\xF0\\x9F\\x98\\x80\"", encoding == "UTF-8" ? "\"é\\xFF😀\"" : "\"\\xC3\\xA9\\xFF\\xF0\\x9F\\x98\\x80\""),
            ("\"\\xC3\\xA9\".b", "\"\\xC3\\xA9\""),
        ];
        if (encoding == "UTF-8")
            cases = [.. cases,
                ("\"\\u0085\\u009F\\u2028\\u2029\\u0378\\uFFFF\\u{10FFFF}\"", "\"\\u0085\\u009F\\u2028\\u2029\\u0378\\uFFFF\\u{10FFFF}\""),
                ("\"я😀\\u00A0\\u0301\\u200B\\uE000\\uFEFF\"", "\"я😀 ́​﻿\"")];

        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        foreach (var (literal, display) in cases)
        {
            var source = $$"""
                # encoding: {{encoding}}
                value = {{literal}}
                bytes_before = value.bytes
                encoding_before = value.encoding
                valid_before = value.valid_encoding?
                puts({value => [value, {inner: value}]}.to_s)
                begin
                  value => nil
                rescue NoMatchingPatternError => error
                  puts error.message
                end
                begin
                  case value
                  in nil
                  in true
                  end
                rescue NoMatchingPatternError => error
                  puts error.message
                end
                def target(known: 0); end
                begin
                  target(**{value => 1})
                rescue ArgumentError => error
                  puts error.message
                end
                begin
                  target(**{[value, {value => value}] => 1})
                rescue ArgumentError => error
                  puts error.message
                end
                puts value.bytes == bytes_before, value.encoding == encoding_before
                puts value.valid_encoding? == valid_before
                """;
            var expected = $"{{{display}=>[{display}, {{:inner=>{display}}}]}}\n" +
                $"{display}: no matching pattern\n{display}\nunknown keyword: {display}\n" +
                $"unknown keyword: [{display}, {{{display}=>{display}}}]\ntrue\ntrue\ntrue\n";
            using var script = runtime.PrepareBytecode(source, useJson: json);
            for (var run = 0; run < 2; run++)
            {
                output.GetStringBuilder().Clear();
                script.Execute();
                Assert.Equal(expected, output.ToString());
            }
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void HashCallsStringInspectAndMissingKeyErrorsUseQuotedBytes(bool json, bool optimize)
    {
        const string source = """
            class String
              def inspect; raise "inspect callback"; end
              def to_s; raise "to_s callback"; end
            end
            value = "a\n\xFF"
            hash = {present: value}
            hash[:self] = hash
            begin
              puts({value => [hash, hash]}.to_s)
            rescue RuntimeError => error
              puts error.message
            end
            begin
              hash => {missing: _}
            rescue NoMatchingPatternKeyError => error
              puts error.message, error.key == :missing, error.matchee == hash
            end
            """;
        const string hashDisplay = "{:present=>\"a\\n\\xFF\", :self=>{...}}";
        const string expected = "inspect callback\n" +
            hashDisplay + ": key not found: :missing\ntrue\ntrue\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expected, output.ToString());
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
