using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringSizeTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CountsLogicalCharactersAndTracksMutationCaches(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "BINARY"].each do |enc|
              ["", "a", "\x00", "é水😀", "e\u0301", "\xFF", "\xC3", "\xE1\x80", "\xC3\xA9\xFF", "\xED\xA0\x80", "\xF4\x90\x80\x80"].each do |raw|
                s = raw.b.force_encoding(enc)
                copy = s.b
                hash = {s => 7}
                before = [s.bytes, s.encoding.name, s.valid_encoding?, s.inspect]
                puts s.size, s.size, s.size == s.length, s.size.class
                puts before == [s.bytes, s.encoding.name, s.valid_encoding?, s.inspect], copy.bytes == s.bytes, hash[s]
                puts s.size { raise "block called" }
              end
            end
            s = ""
            s << "é😀"
            puts s.size, s.bytesize
            saved = s.b
            h = {s => 9}
            s.setbyte(0, 255)
            puts s.size, s.valid_encoding?
            s.setbyte(0, 195)
            puts s.size, s.valid_encoding?
            s.force_encoding("BINARY")
            puts s.size
            s.force_encoding("US-ASCII")
            puts s.size
            s.force_encoding("UTF-8")
            puts s.size
            s << "x"
            puts s.size, saved.size, h["é😀"]
            s.replace("\xA9\xC3")
            puts s.size
            s.reverse!
            puts s.size, s.valid_encoding?
            s.clear
            puts s.size
            s.replace("e\u0301")
            puts s.size
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(ExpectedMatrix, output.ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void KeepsNativeLengthAliasIndependentAndUsesOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            def argument(s)
              puts "argument evaluated"
              s.replace("é")
              1
            end
            s = "old"
            begin; s.size(argument(s)); rescue ArgumentError => e; puts e.message; end
            begin; s.size(1, 2); rescue ArgumentError => e; puts e.message; end
            begin; s.size(value: 1); rescue ArgumentError => e; puts e.message; end
            puts s.size
            class << s
              def length; raise "length called"; end
              def bytes; raise "bytes called"; end
              def bytesize; raise "bytesize called"; end
              def encoding; raise "encoding called"; end
              def to_s; raise "to_s called"; end
              def to_str; raise "to_str called"; end
            end
            puts s.size
            class String
              def length; 99; end
            end
            puts "é😀".size, "é😀".length, s.size
            class << s
              def size; "singleton override"; end
            end
            puts s.size
            class String
              private :size
            end
            begin; "x".size; rescue NoMethodError; puts "private size"; end
            puts "x".length, s.size
            class String
              def size; "class override"; end
            end
            puts "x".size, s.size
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        // Prepared execution retains class definitions, so isolate overrides.
        script.Execute();
        Assert.Equal(ExpectedDispatch, output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsFrozenSubclassBorrowedAndLogicalStorage(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class SizeSubclass < String;end;$subclass=SizeSubclass;$seed='éx'");
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var borrowed = new byte[] { 0xc3, 0xa9, 120 };
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var source = constructor.Invoke([Reference(globals["$subclass"]!), encoding, borrowed]);
        globals["$s"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$saved=$s.b;$hash={$s=>7};puts $s.size,$s.inspect");
        type.GetProperty("Value")!.GetValue(source);
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backing = backingField.GetValue(source);
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        Run("puts $s.size,$s.class,$saved.size,$hash['éx'];begin;$s.size(nil);rescue ArgumentError=>e;puts e.message;end");
        Assert.Same(backing, backingField.GetValue(source));
        Assert.Equal(new byte[] { 0xc3, 0xa9, 120 }, borrowed);
        Assert.Equal("éx", type.GetProperty("Value")!.GetValue(source));
        Assert.Equal("2\n\"éx\"\n2\nSizeSubclass\n3\n7\nwrong number of arguments (given 1, expected 0)\n", output.ToString());
        Run("$s='';$s << 'éx'");
        source = Reference(globals["$s"]!);
        backing = backingField.GetValue(source)!;
        var bytes = (byte[])backing.GetType().GetProperty("Bytes")!.GetValue(backing)!;
        Assert.True(bytes.Length > 3);
        output.GetStringBuilder().Clear();
        Run("puts $s.size,$s.size,$s.bytesize;$s.clear;puts $s.size");
        Assert.Equal("2\n2\n3\n0\n", output.ToString());
    }

    private const string ExpectedMatrix = "0\n0\ntrue\nInteger\ntrue\ntrue\n7\n0\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n3\n3\ntrue\nInteger\ntrue\ntrue\n7\n3\n2\n2\ntrue\nInteger\ntrue\ntrue\n7\n2\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n2\n2\ntrue\nInteger\ntrue\ntrue\n7\n2\n2\n2\ntrue\nInteger\ntrue\ntrue\n7\n2\n3\n3\ntrue\nInteger\ntrue\ntrue\n7\n3\n4\n4\ntrue\nInteger\ntrue\ntrue\n7\n4\n0\n0\ntrue\nInteger\ntrue\ntrue\n7\n0\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n9\n9\ntrue\nInteger\ntrue\ntrue\n7\n9\n3\n3\ntrue\nInteger\ntrue\ntrue\n7\n3\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n2\n2\ntrue\nInteger\ntrue\ntrue\n7\n2\n3\n3\ntrue\nInteger\ntrue\ntrue\n7\n3\n3\n3\ntrue\nInteger\ntrue\ntrue\n7\n3\n4\n4\ntrue\nInteger\ntrue\ntrue\n7\n4\n0\n0\ntrue\nInteger\ntrue\ntrue\n7\n0\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n9\n9\ntrue\nInteger\ntrue\ntrue\n7\n9\n3\n3\ntrue\nInteger\ntrue\ntrue\n7\n3\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n1\n1\ntrue\nInteger\ntrue\ntrue\n7\n1\n2\n2\ntrue\nInteger\ntrue\ntrue\n7\n2\n3\n3\ntrue\nInteger\ntrue\ntrue\n7\n3\n3\n3\ntrue\nInteger\ntrue\ntrue\n7\n3\n4\n4\ntrue\nInteger\ntrue\ntrue\n7\n4\n2\n6\n3\nfalse\n2\ntrue\n6\n6\n2\n3\n6\n9\n2\n1\ntrue\n0\n2\n";
    private const string ExpectedDispatch = "argument evaluated\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\n1\n1\n2\n99\n1\nsingleton override\nprivate size\n99\nsingleton override\nclass override\nsingleton override\n";

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
