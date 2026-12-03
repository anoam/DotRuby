using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringAsciiOnlyTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadsRawBytesAcrossEncodingsWithoutChangingSnapshotsOrCaches(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "BINARY"].each do |enc|
              ["", "abc\x00\x7F", "é😀", "\x80", "\xFF", "\xC3", "\xE1\x80"].each do |s|
                s.force_encoding(enc)
                before = [s.bytes, s.encoding, s.length, s.valid_encoding?, s.inspect]
                binary = s.b
                hash = {s => 7}
                result = s.ascii_only? { raise "block called" }
                puts result, result.class, before == [s.bytes, s.encoding, s.length, s.valid_encoding?, s.inspect]
                puts binary.bytes == s.bytes, hash[s], s.ascii_only?
              end
            end
            s = "é"
            puts s.ascii_only?
            s.setbyte(0, 65)
            s.setbyte(1, 127)
            puts s.ascii_only?
            s.force_encoding("US-ASCII")
            puts s.ascii_only?
            s.setbyte(0, 255)
            puts s.ascii_only?, s.valid_encoding?
            s.clear
            puts s.ascii_only?
            $hash = {"abc" => 1, "\xFF".force_encoding("US-ASCII") => 2, "".b => 3}
            """;
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(ExpectedBytes, output.ToString());
        }

        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var hash = Reference(globals["$hash"]!);
        var entries = (IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!;
        using var query = runtime.PrepareBytecode("$frozen.ascii_only? { raise \"block called\" }", useJson: json);
        foreach (var entry in entries)
        {
            globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
            var value = Reference(globals["$frozen"]!);
            value.GetType().GetProperty("Length", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value);
            if ((bool)value.GetType().GetProperty("ValidEncoding", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value)!)
                value.GetType().GetProperty("Value")!.GetValue(value);
            var fields = value.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var before = fields.Select(field => field.GetValue(value)).ToArray();
            query.Execute();
            Assert.Equal(before, fields.Select(field => field.GetValue(value)).ToArray());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ChecksArityArgumentEffectsAndOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            def argument
              puts "argument evaluated"
              1
            end
            s = "kept"
            begin; s.ascii_only?(argument); rescue ArgumentError => e; puts e.message; end
            begin; s.ascii_only?(1, 2); rescue ArgumentError => e; puts e.message; end
            begin; s.ascii_only?(value: 1); rescue ArgumentError => e; puts e.message; end
            puts s
            class << s
              def ascii_only?; "singleton override"; end
            end
            puts s.ascii_only?, s
            class String
              def ascii_only?; "class override"; end
            end
            puts "é".ascii_only?
            class String
              private :ascii_only?
            end
            begin; "kept".ascii_only?; rescue NoMethodError; puts "private ascii_only?"; end
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Prepared execution retains method definitions: isolate overrides.
        script.Execute();
        Assert.Equal(ExpectedDispatch, output.ToString());
    }

    private const string ExpectedBytes = "true\nTrueClass\ntrue\ntrue\n7\ntrue\ntrue\nTrueClass\ntrue\ntrue\n7\ntrue\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\ntrue\nTrueClass\ntrue\ntrue\n7\ntrue\ntrue\nTrueClass\ntrue\ntrue\n7\ntrue\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\ntrue\nTrueClass\ntrue\ntrue\n7\ntrue\ntrue\nTrueClass\ntrue\ntrue\n7\ntrue\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\n";
    private const string ExpectedDispatch = "argument evaluated\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\nkept\nsingleton override\nkept\nclass override\nprivate ascii_only?\n";

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
