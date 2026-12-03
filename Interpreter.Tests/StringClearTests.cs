using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringClearTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ClearsBytesPreservingIdentityEncodingAndSnapshots(bool json, bool optimize)
    {
        const string source = """
            ["é😀", "\xFF\xC3", "ASCII".force_encoding("US-ASCII"),
             "\xFF\x00".force_encoding("US-ASCII"), "\xFF\x00".b,
             "", "".force_encoding("US-ASCII"), "".b].each do |s|
              $receiver = s
              $alias = s
              before = s.b
              original = s.b.force_encoding(s.encoding)
              hash = {s => 7}
              encoding = s.encoding
              puts s.inspect, s.length, s.valid_encoding?
              puts s if s.valid_encoding? && s.encoding.name != "ASCII-8BIT"
              class << s
                def marker; "receiver method"; end
              end
              $result = s.clear { raise "block called" }
              puts $result.marker, $alias.inspect, s.encoding == encoding
              puts s.bytes == [], s.bytesize, s.length, s.valid_encoding?, s
              puts before.bytes == original.bytes, hash[original]
              puts s.clear.marker, s.length
            end
            puts "é😀".inspect
            """;
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(ExpectedBytes, output.ToString());
            var globals = Globals(runtime);
            Assert.Same(Reference(globals["$receiver"]!), Reference(globals["$alias"]!));
            Assert.Same(Reference(globals["$receiver"]!), Reference(globals["$result"]!));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ChecksArityArgumentEffectsBlocksAndOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            def argument
              puts "argument evaluated"
              1
            end
            s = "kept"
            begin; s.clear(argument); rescue ArgumentError => e; puts e.message; end
            begin; s.clear(1, 2); rescue ArgumentError => e; puts e.message; end
            begin; s.clear(value: 1); rescue ArgumentError => e; puts e.message; end
            puts s
            class << s
              def clear; "singleton override"; end
            end
            puts s.clear, s
            class String
              def clear; "class override"; end
            end
            puts "kept".clear
            class String
              private :clear
            end
            begin; "kept".clear; rescue NoMethodError; puts "private clear"; end
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Class definitions persist across prepared executions: isolate overrides.
        script.Execute();
        Assert.Equal(ExpectedDispatch, output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenEmptyAndNonemptySnapshotsRejectWithoutMutation(bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using (var setup = runtime.PrepareBytecode("$hash = {\"\\xFF\\n\".b => 1, \"\" => 2}", useJson: json))
            setup.Execute();
        var globals = Globals(runtime);
        var hash = Reference(globals["$hash"]!);
        var entries = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().ToArray();
        const string source = """
            begin; $frozen.clear { raise "block called" }; rescue FrozenError => e; puts e.message; end
            begin; $frozen.clear(1); rescue ArgumentError => e; puts e.message; end
            puts $frozen.inspect, $frozen.length, $frozen.encoding.name, $hash[$frozen]
            """;
        using var script = runtime.PrepareBytecode(source, useJson: json);
        foreach (var entry in entries)
        {
            globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
            var text = Reference(globals["$frozen"]!);
            // Warm both observations before checking rejection preserves every field.
            text.GetType().GetProperty("Length", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(text);
            var fields = text.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var before = fields.Select(field => field.GetValue(text)).ToArray();
            script.Execute();
            Assert.Equal(before, fields.Select(field => field.GetValue(text)).ToArray());
        }
        Assert.Equal(ExpectedFrozen, output.ToString());
    }

    private const string ExpectedBytes = "\"é😀\"\n2\ntrue\né😀\nreceiver method\n\"\"\ntrue\ntrue\n0\n0\ntrue\n\ntrue\n7\nreceiver method\n0\n\"\\xFF\\xC3\"\n2\nfalse\nreceiver method\n\"\"\ntrue\ntrue\n0\n0\ntrue\n\ntrue\n7\nreceiver method\n0\n\"ASCII\"\n5\ntrue\nASCII\nreceiver method\n\"\"\ntrue\ntrue\n0\n0\ntrue\n\ntrue\n7\nreceiver method\n0\n\"\\xFF\\x00\"\n2\nfalse\nreceiver method\n\"\"\ntrue\ntrue\n0\n0\ntrue\n\ntrue\n7\nreceiver method\n0\n\"\\xFF\\x00\"\n2\ntrue\nreceiver method\n\"\"\ntrue\ntrue\n0\n0\ntrue\n\ntrue\n7\nreceiver method\n0\n\"\"\n0\ntrue\n\nreceiver method\n\"\"\ntrue\ntrue\n0\n0\ntrue\n\ntrue\n7\nreceiver method\n0\n\"\"\n0\ntrue\n\nreceiver method\n\"\"\ntrue\ntrue\n0\n0\ntrue\n\ntrue\n7\nreceiver method\n0\n\"\"\n0\ntrue\nreceiver method\n\"\"\ntrue\ntrue\n0\n0\ntrue\n\ntrue\n7\nreceiver method\n0\n\"é😀\"\n";
    private const string ExpectedDispatch = "argument evaluated\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\nkept\nsingleton override\nkept\nclass override\nprivate clear\n";
    private const string ExpectedFrozen = "can't modify frozen String: \"\\xFF\\n\"\nwrong number of arguments (given 1, expected 0)\n\"\\xFF\\n\"\n2\nASCII-8BIT\n1\ncan't modify frozen String: \"\"\nwrong number of arguments (given 1, expected 0)\n\"\"\n0\nUTF-8\n2\n";

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
