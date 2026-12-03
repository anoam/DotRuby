using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringOrdTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadsOnlyFirstScalarAndTracksMutations(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "BINARY"].each do |enc|
              ["", "a", "\x00", "\x7F", "é水😀", "😀", "e\u0301", "\u{10FFFF}", "\x80", "\xFF", "\xC3", "\xE1\x80", "\xC0\xAF", "\xED\xA0\x80", "\xF4\x90\x80\x80", "a\xFF", "\x00\xFF", "\xC3\xA9\xFF", "\xF0\x9F\x98\x80\xC3"].each do |raw|
                s = raw.b.force_encoding(enc)
                copy = s.b
                hash = {s => 7}
                before = [s.bytes, s.encoding.name, s.valid_encoding?, s.inspect, s.length]
                begin
                  puts s.ord, s.ord.class
                  puts s.ord { raise "block called" }
                rescue ArgumentError => e
                  puts e.class, e.message
                end
                puts before == [s.bytes, s.encoding.name, s.valid_encoding?, s.inspect, s.length], copy.bytes == s.bytes, hash[s]
              end
            end
            s = ""
            s << "é😀"
            puts s.length, s.inspect, s.ord
            saved = s.b
            h = {s => 9}
            s.setbyte(0, 255)
            begin; puts s.ord; rescue ArgumentError => e; puts e.message; end
            s.force_encoding("BINARY")
            puts s.ord
            s.force_encoding("US-ASCII")
            begin; puts s.ord; rescue ArgumentError => e; puts e.message; end
            s.setbyte(0, 65)
            puts s.ord
            s.force_encoding("UTF-8")
            puts s.ord
            s.replace("😀")
            puts s.ord, saved.ord, h["é😀"]
            s.reverse!
            puts s.ord
            s.clear
            begin; puts s.ord; rescue ArgumentError => e; puts e.message; end
            s << "\xC3"
            begin; puts s.ord; rescue ArgumentError => e; puts e.message; end
            s << "\xA9"
            puts s.ord
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("ArgumentError\nempty string\ntrue\ntrue\n7\n97\nInteger\n97\ntrue\ntrue\n7\n0\nInteger\n0\ntrue\ntrue\n7\n127\nInteger\n127\ntrue\ntrue\n7\n233\nInteger\n233\ntrue\ntrue\n7\n128512\nInteger\n128512\ntrue\ntrue\n7\n101\nInteger\n101\ntrue\ntrue\n7\n1114111\nInteger\n1114111\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in UTF-8\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in UTF-8\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in UTF-8\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in UTF-8\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in UTF-8\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in UTF-8\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in UTF-8\ntrue\ntrue\n7\n97\nInteger\n97\ntrue\ntrue\n7\n0\nInteger\n0\ntrue\ntrue\n7\n233\nInteger\n233\ntrue\ntrue\n7\n128512\nInteger\n128512\ntrue\ntrue\n7\nArgumentError\nempty string\ntrue\ntrue\n7\n97\nInteger\n97\ntrue\ntrue\n7\n0\nInteger\n0\ntrue\ntrue\n7\n127\nInteger\n127\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\n101\nInteger\n101\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\n97\nInteger\n97\ntrue\ntrue\n7\n0\nInteger\n0\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\ninvalid byte sequence in US-ASCII\ntrue\ntrue\n7\nArgumentError\nempty string\ntrue\ntrue\n7\n97\nInteger\n97\ntrue\ntrue\n7\n0\nInteger\n0\ntrue\ntrue\n7\n127\nInteger\n127\ntrue\ntrue\n7\n195\nInteger\n195\ntrue\ntrue\n7\n240\nInteger\n240\ntrue\ntrue\n7\n101\nInteger\n101\ntrue\ntrue\n7\n244\nInteger\n244\ntrue\ntrue\n7\n128\nInteger\n128\ntrue\ntrue\n7\n255\nInteger\n255\ntrue\ntrue\n7\n195\nInteger\n195\ntrue\ntrue\n7\n225\nInteger\n225\ntrue\ntrue\n7\n192\nInteger\n192\ntrue\ntrue\n7\n237\nInteger\n237\ntrue\ntrue\n7\n244\nInteger\n244\ntrue\ntrue\n7\n97\nInteger\n97\ntrue\ntrue\n7\n0\nInteger\n0\ntrue\ntrue\n7\n195\nInteger\n195\ntrue\ntrue\n7\n240\nInteger\n240\ntrue\ntrue\n7\n2\n\"é😀\"\n233\ninvalid byte sequence in UTF-8\n255\ninvalid byte sequence in US-ASCII\n65\n65\n128512\n195\n9\n128512\nempty string\ninvalid byte sequence in UTF-8\n233\n", output.ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ChecksArityBypassesCallbacksAndUsesOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            def argument(s)
              puts "argument evaluated"
              s.replace("é")
              1
            end
            s = ""
            begin; s.ord(argument(s)); rescue ArgumentError => e; puts e.message; end
            ["", "\xFF", "x"].each do |value|
              begin; value.ord(1, 2); rescue ArgumentError => e; puts e.message; end
              begin; value.ord(value: 1); rescue ArgumentError => e; puts e.message; end
            end
            puts s.ord
            class << s
              def length; raise "length called"; end
              def size; raise "size called"; end
              def bytes; raise "bytes called"; end
              def bytesize; raise "bytesize called"; end
              def encoding; raise "encoding called"; end
              def valid_encoding?; raise "valid_encoding? called"; end
              def to_s; raise "to_s called"; end
              def to_str; raise "to_str called"; end
            end
            puts s.ord
            class << s
              def ord; "singleton override"; end
            end
            puts s.ord
            class String
              private :ord
            end
            begin; "x".ord; rescue NoMethodError; puts "private ord"; end
            puts s.ord
            class String
              def ord; "class override"; end
            end
            puts "x".ord, s.ord
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        // Prepared execution retains class definitions, so isolate overrides.
        script.Execute();
        Assert.Equal("argument evaluated\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\n233\n233\nsingleton override\nprivate ord\nsingleton override\nclass override\nsingleton override\n", output.ToString());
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
        Run("class OrdSubclass < String;end;$subclass=OrdSubclass;$seed='éx'");
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var borrowed = new byte[] { 0xc3, 0xa9, 0xff };
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var source = constructor.Invoke([Reference(globals["$subclass"]!), encoding, borrowed]);
        globals["$s"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$saved=$s.b;$hash={$s=>7};puts $s.ord,$s.length,$s.valid_encoding?");
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backing = backingField.GetValue(source);
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        Run("puts $s.ord,$s.class,$saved.ord,$hash[$s];begin;$s.ord(nil);rescue ArgumentError=>e;puts e.message;end");
        Assert.Same(backing, backingField.GetValue(source));
        Assert.Equal(new byte[] { 0xc3, 0xa9, 0xff }, borrowed);
        Assert.Equal("233\n2\nfalse\n233\nOrdSubclass\n195\n7\nwrong number of arguments (given 1, expected 0)\n", output.ToString());
        Run("$s='';$s << 'éx'");
        source = Reference(globals["$s"]!);
        backing = backingField.GetValue(source)!;
        var bytes = (byte[])backing.GetType().GetProperty("Bytes")!.GetValue(backing)!;
        Assert.True(bytes.Length > 3);
        output.GetStringBuilder().Clear();
        Run("puts $s.ord,$s.inspect,$s.length;$s.clear;begin;$s.ord;rescue ArgumentError=>e;puts e.message;end");
        Assert.Equal("233\n\"éx\"\n2\nempty string\n", output.ToString());
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        output.GetStringBuilder().Clear();
        Run("begin;$s.ord;rescue ArgumentError=>e;puts e.message;end");
        Assert.Equal("empty string\n", output.ToString());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
