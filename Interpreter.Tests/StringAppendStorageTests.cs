using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringAppendStorageTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OwnedCapacityIsReusedAndSharedSnapshotsDetach(bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        object Value(string name) => ((IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!)[name]!;
        object Text(string name) => Value(name).GetType().GetProperty("Reference")!.GetValue(Value(name))!;
        object Backing(string name) => Text(name).GetType().GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Text(name))!;
        byte[] Buffer(string name) => (byte[])Backing(name).GetType().GetProperty("Bytes")!.GetValue(Backing(name))!;

        Run("$s = \"\"; $s << \"x\"");
        var first = Buffer("$s");
        Assert.True(first.Length > 2);
        // Unused capacity is deliberately nonzero: every reader must use Count.
        Array.Fill(first, (byte)255, 1, first.Length - 1);
        Run("$s << \"y\"; puts $s, $s.bytesize, $s.length, $s.valid_encoding?, $s.empty?, $s.inspect, $s.dump, $s.bytes == [120,121], $s == \"xy\", $s.end_with?(\"y\"), $s.start_with?(\"xy\"), $s.byteslice(0,99)");
        Assert.Same(first, Buffer("$s"));
        Assert.Equal("xy\n2\n2\ntrue\nfalse\n\"xy\"\n\"xy\"\ntrue\ntrue\ntrue\ntrue\nxy\n", output.ToString());
        output.GetStringBuilder().Clear();
        Run("$b=$s.b; $hash={$s => 7}; $s << $s; $b << \"!\"; puts $s, $b, $hash[\"xy\"], $hash[$s]");
        Assert.NotSame(first, Buffer("$s"));
        Assert.NotSame(first, Buffer("$b"));
        Assert.Equal("xyxy\nxy!\n7\n\n", output.ToString());
        output.GetStringBuilder().Clear();
        Run("$s.clear; puts $s.empty?, $s.bytesize; $s << \"é\"; puts $s.length; $s << \"😀\"; puts $s, $s.length, $s.bytesize");
        Assert.Equal("true\n0\n1\né😀\n2\n6\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BorrowedReplacementAndLiteralArraysArePreserved(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        using var script = runtime.PrepareBytecode("$s=\"\\xFF\".b; $s << \"a\"; $s << \"b\"", useJson: json);
        script.Execute();
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Text() => globals["$s"]!.GetType().GetProperty("Reference")!.GetValue(globals["$s"])!;
        var value = Text();
        var type = value.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(value)!;
        byte[] borrowed = [65,66];
        type.GetMethod("ReplaceBytes", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(value, [borrowed,encoding]);
        using (var append = runtime.PrepareBytecode("$s << \"C\"; $s << \"D\"", useJson: json)) append.Execute();
        Assert.Equal(new byte[] {65,66}, borrowed);
        Assert.Equal("ABCD", type.GetProperty("Value")!.GetValue(value));
        script.Execute();
        Assert.Equal(3, type.GetProperty("ByteSize", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Text()));
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
