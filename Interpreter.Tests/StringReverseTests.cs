using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringReverseTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ByteAndEncodingMatrixMatchesCruby(bool json, bool optimize)
    {
        const string source = """
            ['UTF-8','US-ASCII','ASCII-8BIT','BINARY'].each do |encoding|
             ['', 'a', 'abc', 'é水😀', "e\u0301", "👩‍💻", "\xA9\xC3", "\xC3", "\xE2\x82", "\xF0\x9F\x98", "\xE2\x82x", "\x80\x80", "\xF0\x80\x80\x80", "\xED\xA0\x80", "\xF4\x90\x80\x80", "\xC3\xA9\xFFx"].each do |value|
              s=value.b.force_encoding(encoding);saved=s.b;h={s=>7};puts s.inspect,s.length,s.valid_encoding?
              r=s.reverse {raise 'block called'};puts r.inspect,r.encoding.name,r.length,r.valid_encoding?,r.reverse.inspect
              b=value.b.force_encoding(encoding);z=b.reverse! {raise 'block called'};puts b==r,z==b,z==nil
              r << 'Z';puts s.bytes==value.bytes,saved.bytes==value.bytes,h[value.b.force_encoding(encoding)]
              z << 'Q';puts b.inspect
             end
            end
            s='';s << 'éx';saved=s.b;h={s=>7};puts s.length,s.inspect
            r=s.reverse;z=s.reverse!;puts r.inspect,s.inspect,s.length,s.valid_encoding?,saved.inspect,h['éx'];s << 'Z';r.setbyte(0,89);puts r.inspect,s.inspect,saved.inspect,h['éx']
            s='';z=s.reverse!;z << 'a';puts s.inspect
            s='x';z=s.reverse!;z << 'a';puts s.inspect
            """;
        // Exact raw stdout from CRuby 3.3.5 and 3.4.11, retained in handoff.
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("741782bb387c23ebb3eb9b849ed64f0de3e10125c31e6f50704c579136fbfdb2", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ArityNativeBypassAndDispatchMatchCruby(bool json, bool optimize)
    {
        const string source = """
            class Argument
             def to_str;raise 'to_str called';end
             def to_s;raise 'to_s called';end
            end
            ['','x','abc'].each do |value|
             s=value.b.force_encoding('UTF-8')
             begin;s.reverse(Argument.new);rescue ArgumentError=>e;puts e.message;end
             begin;s.reverse!(Argument.new,nil);rescue ArgumentError=>e;puts e.message;end
             begin;s.reverse(key: 1);rescue ArgumentError=>e;puts e.message;end
            end
            s='abc'
            class << s
             def bytes;raise 'bytes called';end
             def length;raise 'length called';end
             def valid_encoding?;raise 'valid_encoding called';end
             def encoding;raise 'encoding called';end
             def to_str;raise 'to_str called';end
             def to_s;raise 'to_s called';end
             def marker;7;end
            end
            r=s.reverse;puts r.class,r.inspect
            begin;r.marker;rescue NoMethodError;puts 'fresh singleton';end
            puts s.reverse!.inspect
            class << s;def reverse(*args);'singleton';end;def reverse!(*args);'bang singleton';end;end
            puts s.reverse(nil),s.reverse!(nil)
            class String;def reverse(*args);'class';end;def reverse!(*args);'bang class';end;end
            puts 'a'.reverse(nil),'a'.reverse!(nil)
            class String;private :reverse;private :reverse!;end
            begin;'a'.reverse;rescue NoMethodError;puts 'private';end
            begin;'a'.reverse!;rescue NoMethodError;puts 'bang private';end
            """;
        // Exact raw stdout from CRuby 3.3.5 and 3.4.11, retained in handoff.
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("c0fa6deeda2936d871078931d37bc84f1ca07457cd857cabc72e65f2064d71e4", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesBorrowedStorageSnapshotsAndCachesAndReturnsBaseStrings(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = Globals(runtime);
        Run("class ReverseSubclass < String;end;$subclass=ReverseSubclass;$seed=\"éx\"");
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var borrowed = new byte[] { 0xc3, 0xa9, 120 };
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var source = constructor.Invoke([Reference(globals["$subclass"]!), encoding, borrowed]);
        globals["$s"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$saved=$s.b;$hash={$s.to_s=>7};puts $s.length,$s.inspect");
        type.GetProperty("Value")!.GetValue(source);
        Run("""
            $copy=$s.reverse
            puts $copy.class,$s.inspect,$copy.inspect
            $result=$s.reverse!
            puts $s.inspect,$s.length,$s.valid_encoding?,$saved.inspect,$hash['éx']
            $copy << '!';$s << 'Z'
            puts $copy.inspect,$s.inspect,$saved.inspect,$hash['éx']
            """);
        Assert.Same(source, Reference(globals["$result"]!));
        Assert.NotSame(source, Reference(globals["$copy"]!));
        Assert.Equal(new byte[] { 0xc3, 0xa9, 120 }, borrowed);
        Assert.Equal("xéZ", type.GetProperty("Value")!.GetValue(source));
        Assert.Equal("2\n\"éx\"\nString\n\"éx\"\n\"xé\"\n\"xé\"\n2\ntrue\n\"\\xC3\\xA9x\"\n7\n\"xé!\"\n\"xéZ\"\n\"\\xC3\\xA9x\"\n7\n", output.ToString());
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        output.GetStringBuilder().Clear();
        Run("""
            $copy=$s.reverse;$copy << '!';puts $copy.class,$copy,$s
            begin;$s.reverse!;rescue FrozenError=>e;puts e.message;end
            begin;$s.reverse!(nil);rescue ArgumentError=>e;puts e.message;end
            """);
        Assert.Equal("String\nZéx!\nxéZ\ncan't modify frozen ReverseSubclass: \"xéZ\"\nwrong number of arguments (given 1, expected 0)\n", output.ToString());
        output.GetStringBuilder().Clear();
        Run("""
            $s="\xA9\xC3".b.force_encoding('UTF-8');$saved=$s.b;$hash={$s=>9}
            puts $s.length,$s.valid_encoding?;$result=$s.reverse!
            puts $s.inspect,$s.length,$s.valid_encoding?,$saved.inspect,$hash["\xA9\xC3".b.force_encoding('UTF-8')]
            puts $s.reverse.inspect
            $s='';$s << 'éx';$s.reverse!;puts $s.inspect,$s.bytesize
            $s='';$result=$s.reverse!;$copy=$s.reverse;$copy << '!';puts $s.inspect,$copy.inspect
            """);
        Assert.Same(Reference(globals["$s"]!), Reference(globals["$result"]!));
        Assert.NotSame(Reference(globals["$s"]!), Reference(globals["$copy"]!));
        Assert.Equal("2\nfalse\n\"é\"\n1\ntrue\n\"\\xA9\\xC3\"\n9\n\"é\"\n\"xé\"\n3\n\"\"\n\"!\"\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenCheckFollowsArityEvenForEmptyAndUnchangedStrings(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = Globals(runtime);
        foreach (var value in new[] { "", "x", "aba", "é😀" })
        {
            Run("$s='" + value + "'");
            var text = Reference(globals["$s"]!);
            text.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(text, true);
            output.GetStringBuilder().Clear();
            Run("""
                begin;$s.reverse!(nil);rescue ArgumentError=>e;puts e.message;end
                begin;$s.reverse!;rescue FrozenError=>e;puts e.message;end
                $copy=$s.reverse;$copy << '!';puts $copy.class
                """);
            Assert.NotSame(text, Reference(globals["$copy"]!));
            Assert.Equal("wrong number of arguments (given 1, expected 0)\ncan't modify frozen String: \"" + value + "\"\nString\n", output.ToString());
        }
    }

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
