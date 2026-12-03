using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringChrTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FirstCharacterBytesEncodingAndMutationsMatchCruby(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "ASCII-8BIT", "BINARY"].each do |enc|
              ["", "a", "\x00", "\x7F", "é水😀", "😀", "e\u0301", "\u{10FFFF}", "\x80", "\xFF", "\xC3", "\xE1\x80", "\xC0\xAF", "\xED\xA0\x80", "\xF4\x90\x80\x80", "\xF0\x9F\x98", "a\xFF", "\x00\xFF", "\xC3\xA9\xFF", "\xF0\x9F\x98\x80\xC3"].each do |raw|
                s = raw.b.force_encoding(enc)
                saved = s.b; hash = {s => 7}
                before = [s.bytes, s.encoding.name, s.valid_encoding?, s.inspect, s.length]
                r = s.chr { raise "block called" }; second = s.chr
                puts r.inspect, r.encoding.name, r.length, r.valid_encoding?, r.class
                r << "Z"
                puts second.inspect, s.chr.inspect
                puts before == [s.bytes, s.encoding.name, s.valid_encoding?, s.inspect, s.length], saved.bytes == s.bytes, hash[s]
              end
            end
            s = ""; s << "é😀"; saved = s.b; h = {s => 9}
            puts s.length,s.inspect,s.chr.inspect
            first = s.chr; first.setbyte(0,65); puts first.inspect,s.chr.inspect
            s.setbyte(0,255);puts s.chr.inspect
            s.force_encoding("BINARY");puts s.chr.inspect,s.chr.encoding.name
            s.force_encoding("US-ASCII");puts s.chr.inspect,s.chr.encoding.name
            s.setbyte(0,65);s.force_encoding("UTF-8");puts s.chr.inspect
            s.replace("😀");puts s.chr.inspect,saved.inspect,h["é😀"]
            s.reverse!;puts s.chr.inspect
            s.clear;puts s.chr.inspect
            s << "\xC3";puts s.chr.inspect
            s << "\xA9";puts s.chr.inspect
            """;
        // SHA256 of exact raw CRuby 3.3.5/3.4.11 stdout retained in r3m3 handoff.
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Prepared scripts retain class overrides; dispatch fixtures run once.
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("a97675ccc848ab1f3a923f1cbcc98eb34411de22fdb41ed79f77888b6197777b",
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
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
            class Argument
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
            end
            def argument(s);puts "argument evaluated";s.replace("é");Argument.new;end
            s = ""
            begin;s.chr(argument(s));rescue ArgumentError=>e;puts e.message;end
            ["", "\xFF", "x"].each do |value|
             begin;value.chr(Argument.new,nil);rescue ArgumentError=>e;puts e.message;end
             begin;value.chr(key: 1);rescue ArgumentError=>e;puts e.message;end
            end
            puts s.chr.inspect
            class << s
             def ord;raise "ord called";end
             def length;raise "length called";end
             def size;raise "size called";end
             def bytes;raise "bytes called";end
             def bytesize;raise "bytesize called";end
             def encoding;raise "encoding called";end
             def valid_encoding?;raise "valid_encoding? called";end
             def to_s;raise "to_s called";end
             def to_str;raise "to_str called";end
             def marker;7;end
            end
            r=s.chr;puts r.inspect,r.class
            begin;r.marker;rescue NoMethodError;puts "fresh singleton";end
            class << s;def chr;"singleton";end;end
            puts s.chr
            class String;private :chr;end
            begin;"x".chr;rescue NoMethodError;puts "private chr";end
            puts s.chr
            class String;def chr;"class";end;end
            puts "x".chr,s.chr
            """;
        // SHA256 of exact raw CRuby 3.3.5/3.4.11 stdout retained in r3m3 handoff.
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Prepared scripts retain class overrides; dispatch fixtures run once.
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("4f6fe9aeae1590507f97a7becef3081d9250ba6e1301ddd76904444ebedeb520",
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReturnsFreshMutableBaseStringsFromFrozenSubclassAndPreservesSnapshots(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class ChrSubclass < String;end;$subclass=ChrSubclass;$seed='éx'");
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encodingType = type.GetProperty("Encoding")!.PropertyType;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encodingType, typeof(byte[])], null)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var encoding in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[] { 0xc3, 0xa9, 120 }, new byte[] { 0xff, 120 } })
        {
            Run("$seed=''.force_encoding('" + encoding + "')");
            var tag = type.GetProperty("Encoding")!.GetValue(Reference(globals["$seed"]!))!;
            var source = constructor.Invoke([Reference(globals["$subclass"]!), tag, bytes]);
            globals["$s"] = wrap.Invoke(null, [source]);
            Run("$saved=$s.b;$hash={$s=>7};$before=[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect];class << $s;def marker;7;end;end");
            var backing = backingField.GetValue(source);
            frozen.SetValue(source, true);
            Run("$r=$s.chr;$second=$s.chr;$binary=$r.b;$result_hash={$r=>9};$r << 'Z';puts $r.class,$r.encoding.name;begin;$r.marker;rescue NoMethodError;puts 'fresh singleton';end;puts $before==[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect],$saved.bytes==$s.bytes,$hash[$s],$result_hash[$second],$binary.bytes==$second.bytes");
            var result = Reference(globals["$r"]!);
            var second = Reference(globals["$second"]!);
            Assert.NotSame(source, result);
            Assert.NotSame(source, second);
            Assert.NotSame(result, second);
            Assert.False((bool)frozen.GetValue(result)!);
            Assert.Same(backing, backingField.GetValue(source));
            Assert.Equal(bytes, (byte[])backing!.GetType().GetProperty("Bytes")!.GetValue(backing)!);
            var width = bytes.Length == 0 ? 0 : encoding == "UTF-8" && bytes[0] == 0xc3 ? 2 : 1;
            var secondBacking = backingField.GetValue(second)!;
            Assert.Equal(bytes[..width], (byte[])secondBacking.GetType().GetProperty("Bytes")!.GetValue(secondBacking)!);
            Assert.Equal("String\n" + (encoding == "BINARY" ? "ASCII-8BIT" : encoding) + "\nfresh singleton\ntrue\ntrue\n7\n9\ntrue\n", output.ToString());
            output.GetStringBuilder().Clear();
        }
        Run("$s='';$s << 'éx'");
        var owned = Reference(globals["$s"]!);
        var ownedBacking = backingField.GetValue(owned)!;
        Assert.True(((byte[])ownedBacking.GetType().GetProperty("Bytes")!.GetValue(ownedBacking)!).Length > 3);
        Run("$r=$s.chr;$second=$s.chr;$s.setbyte(0,65);puts $r.inspect,$second.inspect,$s.chr.inspect;$s.clear;$empty=$s.chr;$other=$s.chr;$empty << '!';puts $empty.inspect,$other.inspect,$s.inspect");
        Assert.Equal("\"é\"\n\"é\"\n\"A\"\n\"!\"\n\"\"\n\"\"\n", output.ToString());
        Assert.NotSame(Reference(globals["$s"]!), Reference(globals["$other"]!));
        Assert.NotSame(Reference(globals["$empty"]!), Reference(globals["$other"]!));
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
