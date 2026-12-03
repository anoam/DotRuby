using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringEmptyTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadsEmptinessWithoutChangingStorageSnapshotsOrCaches(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "BINARY"].each do |enc|
              ["", "abc", "\x00", "é😀", "\xFF", "\xC3", "\xE1\x80"].each do |s|
                s.force_encoding(enc)
                before = [s.bytes, s.encoding, s.length, s.valid_encoding?, s.inspect]
                binary = s.b
                hash = {s => 7}
                result = s.empty? { raise "block called" }
                puts result, result.class, before == [s.bytes, s.encoding, s.length, s.valid_encoding?, s.inspect]
                puts binary.bytes == s.bytes, hash[s], s.empty?
              end
            end
            s = "é"
            puts s.empty?
            s.setbyte(0, 255)
            s.force_encoding("US-ASCII")
            puts s.empty?, s.valid_encoding?
            s.clear
            puts s.empty?
            s.replace("\x00".b)
            puts s.empty?
            s.replace("")
            puts s.empty?
            $hash = {"abc" => 1, "\xFF".force_encoding("US-ASCII") => 2, "".b => 3}
            $cold_empty = ""
            $cold_text = "é"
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
        // Text-only UTF-8 values must stay cold: querying emptiness does not
        // materialize backing bytes or populate the character-length cache.
        using var coldQuery = runtime.PrepareBytecode("$cold_empty.empty?; $cold_text.empty?", useJson: json);
        var coldValues = new[] { Reference(globals["$cold_empty"]!), Reference(globals["$cold_text"]!) };
        var coldFields = coldValues[0].GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var coldBefore = coldValues.Select(value => coldFields.Select(field => field.GetValue(value)).ToArray()).ToArray();
        foreach (var value in coldValues)
        {
            Assert.Null(value.GetType().GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value));
            Assert.Equal(0, value.GetType().GetField("cachedUtf8Length", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value));
        }
        coldQuery.Execute();
        for (var i = 0; i < coldValues.Length; i++)
            Assert.Equal(coldBefore[i], coldFields.Select(field => field.GetValue(coldValues[i])).ToArray());
        var hash = Reference(globals["$hash"]!);
        var entries = (IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!;
        using var query = runtime.PrepareBytecode("$frozen.empty? { raise \"block called\" }", useJson: json);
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
            def argument(s)
              puts "argument evaluated"
              s.clear
              1
            end
            s = "kept"
            begin; s.empty?(argument(s)); rescue ArgumentError => e; puts e.message; end
            begin; s.empty?(1, 2); rescue ArgumentError => e; puts e.message; end
            begin; s.empty?(value: 1); rescue ArgumentError => e; puts e.message; end
            puts s.empty?
            class << s
              def length; raise "length called"; end
              def bytesize; raise "bytesize called"; end
              def bytes; raise "bytes called"; end
              def to_s; raise "to_s called"; end
              def to_str; raise "to_str called"; end
            end
            puts s.empty?
            s.replace("\xFF".force_encoding("US-ASCII"))
            puts s.empty?
            class << s
              def empty?; "singleton override"; end
            end
            puts s.empty?
            class String
              def empty?; "class override"; end
            end
            puts "é".empty?
            class String
              private :empty?
            end
            begin; "kept".empty?; rescue NoMethodError; puts "private empty?"; end
            """;
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Prepared execution retains method definitions: isolate overrides.
        script.Execute();
        Assert.Equal(ExpectedDispatch, output.ToString());
    }

    private const string ExpectedBytes = "true\nTrueClass\ntrue\ntrue\n7\ntrue\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\ntrue\nTrueClass\ntrue\ntrue\n7\ntrue\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\ntrue\nTrueClass\ntrue\ntrue\n7\ntrue\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nFalseClass\ntrue\ntrue\n7\nfalse\nfalse\nfalse\nfalse\ntrue\nfalse\ntrue\n";
    private const string ExpectedDispatch = "argument evaluated\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\ntrue\ntrue\nfalse\nsingleton override\nclass override\nprivate empty?\n";

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
