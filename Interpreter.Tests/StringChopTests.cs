using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringChopTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TailGroupingEncodingAndMutationsMatchCruby(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "ASCII-8BIT", "BINARY"].each do |enc|
             ["", "a", "abc", "é水😀", "e\u0301", "👩‍💻", "\u{10FFFF}", "\x00", "\x7F", "\x80", "\xFF", "\xC3", "\xE1\x80", "\xF0\x9F\x98", "\xC0\xAF", "\xED\xA0\x80", "\xF4\x90\x80\x80", "a\x80", "a\x80\x80", "a\xFF\x80", "\xC3\xA9\x80", "a\xC3\x80\x80\x80\x80\x80", "\x80\xC3", "\xE2\x82x", "\r", "\n", "\r\n", "x\r\n", "\r\r\n", "\r\x80\n", "\r\n\x80", "\r\x80\n\x80", "\r\xFF\n", "\r\xC3\x80\n"].each do |raw|
              s=raw.b.force_encoding(enc);saved=s.b;h={s=>7};before=[s.bytes,s.encoding.name,s.length,s.valid_encoding?,s.inspect]
              r=s.chop {raise "block called"};second=s.chop
              puts r.inspect,r.encoding.name,r.length,r.valid_encoding?,r.class
              r << "Z";puts second.inspect,s.chop.inspect,before==[s.bytes,s.encoding.name,s.length,s.valid_encoding?,s.inspect],saved.bytes==s.bytes,h[s]
              bang=raw.b.force_encoding(enc);z=bang.chop! {raise "block called"}
              puts bang.inspect,bang.encoding.name,bang.length,bang.valid_encoding?,z==nil,z==bang
              unless z==nil;z << "Q";puts bang.inspect;end
             end
            end
            s="";s << "é😀";saved=s.b;h={s=>9};puts s.length,s.inspect
            puts s.chop.inspect;s.chop!;puts s.inspect,s.length,s.valid_encoding?,saved.inspect,h["é😀"]
            s << "水";puts s.chop.inspect;s.setbyte(0,255);puts s.chop.inspect
            s.force_encoding("BINARY");puts s.chop.inspect,s.chop.encoding.name
            s.force_encoding("US-ASCII");puts s.chop.inspect,s.chop.encoding.name
            s.replace("\r\n");puts s.chop.inspect;s.chop!;puts s.chop! == nil
            s << "\xC3";s << "\xA9";s.force_encoding("UTF-8");puts s.chop.inspect
            """;
        // Exact raw CRuby 3.3.5/3.4.11 stdout retained in r3m4 handoff.
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Class definitions persist; dispatch fixtures execute once.
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("597bf647583bb9bfc30809d2faae4c4303859c74d8c99456bf2c8f03f0387d7f",
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ArityCallbacksAndOrdinaryDispatchMatchCruby(bool json, bool optimize)
    {
        const string source = """
            class Argument
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
            end
            def argument(s);puts "argument evaluated";s.replace("éx");Argument.new;end
            s="";begin;s.chop(argument(s));rescue ArgumentError=>e;puts e.message;end
            begin;s.chop!(argument(s));rescue ArgumentError=>e;puts e.message;end
            ["", "x", "\xFF"].each do |value|
             begin;value.chop(Argument.new,nil);rescue ArgumentError=>e;puts e.message;end
             begin;value.chop!(Argument.new,nil);rescue ArgumentError=>e;puts e.message;end
             begin;value.chop(key: 1);rescue ArgumentError=>e;puts e.message;end
             begin;value.chop!(key: 1);rescue ArgumentError=>e;puts e.message;end
            end
            class << s
             def chr;raise "chr called";end
             def reverse;raise "reverse called";end
             def chomp;raise "chomp called";end
             def length;raise "length called";end
             def size;raise "size called";end
             def bytes;raise "bytes called";end
             def bytesize;raise "bytesize called";end
             def encoding;raise "encoding called";end
             def valid_encoding?;raise "validity called";end
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
             def marker;7;end
            end
            r=s.chop;puts r.class,r.inspect
            begin;r.marker;rescue NoMethodError;puts "fresh singleton";end
            puts s.chop!.inspect
            class << s;def chop(*args);"singleton";end;def chop!(*args);"bang singleton";end;end
            puts s.chop(nil),s.chop!(nil)
            class String;def chop(*args);"class";end;def chop!(*args);"bang class";end;end
            puts "a".chop(nil),"a".chop!(nil)
            class String;private :chop;private :chop!;end
            begin;"a".chop;rescue NoMethodError;puts "private";end
            begin;"a".chop!;rescue NoMethodError;puts "bang private";end
            puts s.chop,s.chop!
            """;
        // Exact raw CRuby 3.3.5/3.4.11 stdout retained in r3m4 handoff.
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Class definitions persist; dispatch fixtures execute once.
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("190d842452dfdc2ddd64ac4835f4016e7f3d0c2ae4b4eb0ee1e1f7b45c5f6b2d",
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesBorrowedStorageSnapshotsCachesAndSubclassIdentity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = Globals(runtime);
        Run("class ChopSubclass < String;end;$subclass=ChopSubclass;$seed='é水😀'");
        var type = Reference(globals["$seed"]!).GetType();
        var tag = type.GetProperty("Encoding")!.GetValue(Reference(globals["$seed"]!))!;
        var borrowed = Encoding.UTF8.GetBytes("é水😀");
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tag.GetType(), typeof(byte[])], null)!;
        var source = constructor.Invoke([Reference(globals["$subclass"]!), tag, borrowed]);
        globals["$s"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$saved=$s.b;$hash={$s.to_s=>7};puts $s.length,$s.inspect;class << $s;def marker;7;end;end");
        Assert.Equal("é水😀", type.GetProperty("Value")!.GetValue(source));
        Run("""
            $copy=$s.chop;$second=$s.chop;$result=$s.chop!
            puts $copy.class,$copy.inspect,$s.class,$s.inspect,$s.length,$s.valid_encoding?,$s.marker
            begin;$copy.marker;rescue NoMethodError;puts 'fresh singleton';end
            $result_saved=$copy.b;$result_hash={$copy=>9};$copy << '!';$s << 'Z'
            puts $copy.inspect,$s.inspect,$saved.inspect,$hash['é水😀'],$second.inspect,$result_saved.inspect,$result_hash[$second]
            """);
        Assert.Same(source, Reference(globals["$result"]!));
        Assert.NotSame(source, Reference(globals["$copy"]!));
        Assert.NotSame(Reference(globals["$copy"]!), Reference(globals["$second"]!));
        Assert.Equal(Encoding.UTF8.GetBytes("é水😀"), borrowed);
        Assert.Equal("é水Z", type.GetProperty("Value")!.GetValue(source));
        Assert.Equal("3\n\"é水😀\"\nString\n\"é水\"\nChopSubclass\n\"é水\"\n2\ntrue\n7\nfresh singleton\n\"é水!\"\n\"é水Z\"\n\"\\xC3\\xA9\\xE6\\xB0\\xB4\\xF0\\x9F\\x98\\x80\"\n7\n\"é水\"\n\"\\xC3\\xA9\\xE6\\xB0\\xB4\"\n9\n", output.ToString());
        output.GetStringBuilder().Clear();
        Run("$s='';$s << 'é水😀'");
        var owned = Reference(globals["$s"]!);
        var backing = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owned)!;
        Assert.True(((byte[])backing.GetType().GetProperty("Bytes")!.GetValue(backing)!).Length > 9);
        Run("$copy=$s.chop;$result=$s.chop!;puts $s.inspect,$s.bytesize,$s.length;$s.clear;puts $s.chop! == nil;$empty=$s.chop;$other=$s.chop;$empty << '!';puts $empty.inspect,$other.inspect,$s.inspect");
        Assert.NotSame(Reference(globals["$empty"]!), Reference(globals["$other"]!));
        Assert.Equal("\"é水\"\n5\n2\ntrue\n\"!\"\n\"\"\n\"\"\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenCheckFollowsArityEvenWhenEmptyAndNonBangIsFreshMutable(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = Globals(runtime);
        foreach (var encoding in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var value in new[] { "", "x", "éx" })
        {
            Run("$s='" + value + "'.b.force_encoding('" + encoding + "')");
            var source = Reference(globals["$s"]!);
            var frozen = source.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
            frozen.SetValue(source, true);
            Run("""
                begin;$s.chop!(nil);rescue ArgumentError=>e;puts e.message;end
                begin;$s.chop!;rescue FrozenError;puts 'frozen';end
                $copy=$s.chop;$second=$s.chop;$copy << '!';puts $copy.class,$copy.encoding.name
                """);
            var copy = Reference(globals["$copy"]!);
            Assert.NotSame(source, copy);
            Assert.NotSame(copy, Reference(globals["$second"]!));
            Assert.False((bool)frozen.GetValue(copy)!);
            Assert.Equal("wrong number of arguments (given 1, expected 0)\nfrozen\nString\n" + (encoding == "BINARY" ? "ASCII-8BIT" : encoding) + "\n", output.ToString());
            output.GetStringBuilder().Clear();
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
