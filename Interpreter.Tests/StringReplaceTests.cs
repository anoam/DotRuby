using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringReplaceTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReplacesBytesAndEncodingPreservingIdentityAndIndependentSnapshots(bool json, bool optimize)
    {
        const string source = """
            $receiver = "oldé"
            $alias = $receiver
            copy = $receiver.b
            hash = {$receiver => 7}
            puts $receiver, $receiver.length
            class << $receiver
              def marker; "receiver method"; end
            end
            ["é😀", "\xFF\x00".b, "\xC3\xA9".force_encoding("US-ASCII"), "".b].each do |value|
              before = value.b
              source_hash = {value => 9}
              puts value.length, value.inspect
              $result = $receiver.replace(value) { raise "block called" }
              puts $result.marker, $result.class, $alias.inspect
              puts $receiver.bytes == value.bytes, $receiver.encoding == value.encoding
              puts $receiver.length, $receiver.bytesize, $receiver.valid_encoding?
              puts value.bytes == before.bytes, source_hash[value]
              $receiver.replace("temporary")
              puts value.bytes == before.bytes, source_hash[value]
            end
            puts copy.inspect, copy.encoding.name, hash["oldé"]
            $receiver.replace("é😀")
            puts $receiver, $receiver.length
            $result = $receiver.replace($receiver)
            puts $receiver, $receiver.length
            source = "source"
            $receiver.replace(source)
            source.setbyte(0, 88)
            puts $receiver, source
            $receiver.setbyte(0, 89)
            puts $receiver, source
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
    public void CoercesPrivatelyOnceAndRetainsCallbackMutationsOnSuccessAndFailure(bool json, bool optimize)
    {
        const string source = """
            class Source
              def to_str
                puts "coerced"
                $target.chomp!("=")
                $target.force_encoding("BINARY")
                $source.setbyte(0, 255)
                $source.force_encoding("US-ASCII")
                $source
              end
              private :to_str
              def to_s; raise "to_s called"; end
            end
            $target = "old="
            $source = "AB"
            puts $target.length, $target
            $target.replace(Source.new)
            puts $target.inspect, $target.encoding.name, $target.length, $target.valid_encoding?
            puts $source.inspect, $source.encoding.name
            class SelfSource
              def to_str
                puts "self source"
                $target.chomp!("=")
                $target
              end
            end
            $target = "self="
            $target.replace(SelfSource.new)
            puts $target
            class Bad
              def to_str
                $target.chomp!("=")
                $target.force_encoding("BINARY")
                nil
              end
            end
            class Explodes
              def to_str
                $target.chomp!("=")
                raise "callback failed"
              end
            end
            $target = "kept=="
            begin; $target.replace(Bad.new); rescue TypeError => e; puts e.message; end
            puts $target, $target.encoding.name
            begin; $target.replace(Explodes.new); rescue RuntimeError => e; puts e.message; end
            puts $target, $target.encoding.name
            class String
              def to_str; raise "String to_str called"; end
            end
            $target.replace("direct")
            puts $target
            """;
        AssertRepeated(source, ExpectedCallbacks, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ChecksArityTypesAndOrdinaryOverrides(bool json, bool optimize)
    {
        const string source = """
            class Wrong
              def to_str; 1; end
            end
            class StringOnly
              def to_s; raise "to_s called"; end
            end
            [nil, true, false, 1, :s, [], {}, Object.new, Wrong.new, StringOnly.new].each do |value|
              begin; "old".replace(value); rescue TypeError => e; puts e.message; end
            end
            begin; "old".replace; rescue ArgumentError => e; puts e.message; end
            begin; "old".replace(1, 2); rescue ArgumentError => e; puts e.message; end
            begin; "old".replace(value: 1); rescue TypeError => e; puts e.message; end
            class String
              def replace(value); puts "override"; value; end
            end
            puts "old".replace("new")
            """;
        AssertRepeated(source, ExpectedErrors, json, optimize, repeats: 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenSnapshotRejectsBeforeCoercionAndSelfAndPreservesAllFields(bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using (var setup = runtime.PrepareBytecode("$hash = {\"\\xFF\\n\".b => 1}", useJson: json))
            setup.Execute();
        var globals = Globals(runtime);
        var hash = Reference(globals["$hash"]!);
        var entry = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().Single();
        globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
        var text = Reference(globals["$frozen"]!);
        var fields = text.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var before = fields.Select(field => field.GetValue(text)).ToArray();
        const string source = """
            class Coerce
              def to_str; raise "coercion called"; end
            end
            ["new", $frozen, nil, Coerce.new].each do |value|
              begin; $frozen.replace(value); rescue FrozenError => e; puts e.message; end
            end
            begin; $frozen.replace; rescue ArgumentError => e; puts e.message; end
            begin; $frozen.replace(Coerce.new, 1); rescue ArgumentError => e; puts e.message; end
            puts $hash["\xFF\n".b]
            """;
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(ExpectedFrozen, output.ToString());
        Assert.Equal(before, fields.Select(field => field.GetValue(text)).ToArray());
    }

    private const string ExpectedBytes = "oldé\n4\n2\n\"é😀\"\nreceiver method\nString\n\"é😀\"\ntrue\ntrue\n2\n6\ntrue\ntrue\n9\ntrue\n9\n2\n\"\\xFF\\x00\"\nreceiver method\nString\n\"\\xFF\\x00\"\ntrue\ntrue\n2\n2\ntrue\ntrue\n9\ntrue\n9\n2\n\"\\xC3\\xA9\"\nreceiver method\nString\n\"\\xC3\\xA9\"\ntrue\ntrue\n2\n2\nfalse\ntrue\n9\ntrue\n9\n0\n\"\"\nreceiver method\nString\n\"\"\ntrue\ntrue\n0\n0\ntrue\ntrue\n9\ntrue\n9\n\"old\\xC3\\xA9\"\nASCII-8BIT\n7\né😀\n2\né😀\n2\nsource\nXource\nYource\nXource\n";
    private const string ExpectedCallbacks = "4\nold=\ncoerced\n\"\\xFFB\"\nUS-ASCII\n2\nfalse\n\"\\xFFB\"\nUS-ASCII\nself source\nself\ncan't convert Bad to String (Bad#to_str gives NilClass)\nkept=\nASCII-8BIT\ncallback failed\nkept\nASCII-8BIT\ndirect\n";
    private const string ExpectedErrors = "no implicit conversion of nil into String\nno implicit conversion of true into String\nno implicit conversion of false into String\nno implicit conversion of Integer into String\nno implicit conversion of Symbol into String\nno implicit conversion of Array into String\nno implicit conversion of Hash into String\nno implicit conversion of Object into String\ncan't convert Wrong to String (Wrong#to_str gives Integer)\nno implicit conversion of StringOnly into String\nwrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\nno implicit conversion of Hash into String\noverride\nnew\n";
    private const string ExpectedFrozen = "can't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\nwrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\n1\n";

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private static void AssertRepeated(string source, string expected, bool json, bool optimize, int repeats = 2)
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null).PrepareBytecode(source, useJson: json);
        for (var run = 0; run < repeats; run++)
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
