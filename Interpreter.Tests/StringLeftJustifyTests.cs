using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringLeftJustifyTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PadsRawScalarsAndPreservesInputs(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "BINARY"].each do |enc|
              ["", "a", "é😀", "\xE1\x80"].each do |raw|
                ["UTF-8", "US-ASCII", "BINARY"].each do |padenc|
                  ["", "é_😀", "\xA9\xC3"].each do |padraw|
                    [-1, 3, 8].each do |width|
                      s = raw.b.force_encoding(enc); pad = padraw.b.force_encoding(padenc)
                      before = [s.bytes, s.encoding.name, s.length, s.valid_encoding?, s.inspect]
                      saved = s.b; hash = {s => 7}; padsaved = pad.b
                      begin
                        r = s.ljust(width, pad) { raise "block called" }; second = s.ljust(width, pad)
                        puts r.inspect, r.encoding.name, r.length, r.valid_encoding?, r.class
                        r << "R"; puts second == s.ljust(width,pad), r == second
                      rescue ArgumentError, Encoding::CompatibilityError => e
                        puts e.class, e.message
                      end
                      puts before == [s.bytes, s.encoding.name, s.length, s.valid_encoding?, s.inspect], saved.bytes == s.bytes, padsaved.bytes == pad.bytes, hash[s]
                    end
                  end
                end
                [-1,0,1,3,8].each do |width|
                  s = raw.b.force_encoding(enc); r = s.ljust(width)
                  puts r.inspect, r.encoding.name, r.length, r.valid_encoding?
                end
              end
            end
            s="";s << "é😀";puts s.length,s.inspect
            r=s.ljust(5,"水_");saved=r.b;h={r=>9};s.setbyte(0,65);r.setbyte(0,66)
            puts r.inspect,saved.inspect,h[saved],s.inspect
            s.clear;puts s.ljust(3).inspect
            s << "\xA9\xC3";puts s.ljust(6,"\xA9\xC3").inspect
        """;
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Exact raw CRuby 3.3.5 stdout; fixtures retained in r4m1 handoff.
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("6fd7b87c5cdb5c15b6502a7a20d9b03019b08222fda1a377546c94ea66f939d5", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CoercesInOrderReadsLiveStateAndUsesOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class LeftWidth
             def initialize(value);@value=value;end
             def to_int;puts "to_int";$s.replace("é😀").force_encoding("UTF-8");$pad.replace("before");@value;end
             private :to_int
            end
            class LeftPad
             def to_str;puts "to_str";$s.replace("a").force_encoding("US-ASCII");$pad.replace("é_");$pad;end
             private :to_str
            end
            $s="start";$pad="start"
            puts $s.ljust(LeftWidth.new(5),LeftPad.new).inspect,$s,$s.encoding.name,$pad
            puts $s.ljust(LeftWidth.new(0),LeftPad.new).inspect,$s.encoding.name
            class LeftHuge
             def to_int;puts "huge to_int";$s.replace("effects");9223372036854775808;end
            end
            begin;$s.ljust(LeftHuge.new,LeftPad.new);rescue RangeError=>e;puts e.class,e.message,$s;end
            class LeftWrong
             def to_int;puts "wrong to_int";2.0;end
            end
            begin;"x".ljust(LeftWrong.new,LeftPad.new);rescue TypeError=>e;puts e.message;end
            class LeftBadPad
             def to_str;puts "bad to_str";$s.replace("bad effects");nil;end
            end
            begin;$s.ljust(0,LeftBadPad.new);rescue TypeError=>e;puts e.message,$s;end
            class LeftRaise
             def to_str;$s.clear;raise "pad raised";end
            end
            begin;$s.ljust(0,LeftRaise.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            [nil,true,false,"2",:x,[],{},Object.new].each do |width|
             begin;"x".ljust(width,LeftPad.new);rescue TypeError=>e;puts e.message;end
            end
            [nil,true,false,1,:x,[],{},Object.new].each do |pad|
             begin;"x".ljust(0,pad);rescue TypeError=>e;puts e.message;end
            end
            [-9223372036854775808,-9223372036854775809,9223372036854775807,9223372036854775808,-1.9,-0.5,0.9,2.9,1.0e100,-1.0e100,1.0/0.0,-1.0/0.0,0.0/0.0,9223372036854775808.0,-9223372036854775808.0].each do |width|
             begin;puts "x".ljust(width).inspect;rescue ArgumentError,RangeError=>e;puts e.class,e.message;end
            end
            begin;"x".ljust;rescue ArgumentError=>e;puts e.message;end
            begin;"x".ljust(LeftWidth.new(3),LeftPad.new,1);rescue ArgumentError=>e;puts e.message;end
            begin;"x".ljust(key:1);rescue TypeError=>e;puts e.message;end
            s="é"
            class << s
             def length;raise "length called";end
             def size;raise "size called";end
             def bytes;raise "bytes called";end
             def encoding;raise "encoding called";end
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
             def rjust(width,pad);raise "rjust called";end
             def marker;7;end
            end
            puts s.ljust(4,"_").inspect
            begin;s.ljust(0).marker;rescue NoMethodError;puts "fresh singleton";end
            class Integer;def to_int;raise "Integer override";end;end
            class Float;def to_int;raise "Float override";end;end
            puts "x".ljust(3),"x".ljust(3.9)
            class << s;def ljust(width);"singleton";end;end
            puts s.ljust(2)
            class String;private :ljust;end
            begin;"x".ljust(2);rescue NoMethodError;puts "private ljust";end
            puts s.ljust(2)
            class String;def ljust(width);"class";end;end
            puts "x".ljust(2),s.ljust(2)
        """;
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Exact raw CRuby 3.3.5 stdout; fixtures retained in r4m1 handoff.
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("1ab93d91519322c796c314752dfaaf0971dc8b7df92dc9c8e691b72aeee06bd0", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FreshMutableBaseResultsPreserveFrozenSubclassBorrowedBuffersAndLogicalSlices(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class LjustSubclass < String;end;$subclass=LjustSubclass;$seed='x'");
        var type = Reference(globals["$seed"]!).GetType();
        var tagProperty = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tagProperty.PropertyType, typeof(byte[])], null)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var encoding in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[] { 0xc3, 0xa9, 120 }, new byte[] { 0xff, 120 } })
        foreach (var width in new[] { -1, 0, 6 })
        foreach (var isFrozen in new[] { false, true })
        {
            Run("$seed=''.force_encoding('" + encoding + "')");
            var tag = tagProperty.GetValue(Reference(globals["$seed"]!))!;
            var source = constructor.Invoke([Reference(globals["$subclass"]!), tag, bytes]);
            globals["$s"] = wrap.Invoke(null, [source]);
            Run("$saved=$s.b;$before=[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect];class << $s;def marker;7;end;end");
            var backing = backingField.GetValue(source);
            frozen.SetValue(source, isFrozen);
            Run("$r=$s.ljust(" + width + ");$second=$s.ljust(" + width + ");$binary=$r.b;$hash={$r=>9};$r << 'R';puts $r.class,$r.encoding.name;begin;$r.marker;rescue NoMethodError;puts 'fresh singleton';end;puts $before==[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect],$saved.bytes==$s.bytes,$hash[$second],$binary.bytes==$second.bytes");
            var result = Reference(globals["$r"]!);
            var second = Reference(globals["$second"]!);
            Assert.NotSame(source, result);
            Assert.NotSame(source, second);
            Assert.NotSame(result, second);
            Assert.False((bool)frozen.GetValue(result)!);
            Assert.Same(tag, tagProperty.GetValue(result));
            Assert.Same(backing, backingField.GetValue(source));
            Assert.Equal(bytes, (byte[])backing!.GetType().GetProperty("Bytes")!.GetValue(backing)!);
            Assert.Equal("String\n" + (encoding == "BINARY" ? "ASCII-8BIT" : encoding) + "\nfresh singleton\ntrue\ntrue\n9\ntrue\n", output.ToString());
            output.GetStringBuilder().Clear();
        }
        // Actual base String key snapshots and spare-capacity sources stay isolated.
        Run("$s='';$s << 'éx';$cache=[$s.length,$s.inspect];$binary=$s.b;$hash={$s=>7};$r=$s.ljust(5,'水_');$s.setbyte(0,65);$s.clear;$s << 'Q';puts $r.inspect,$binary.inspect,$hash['éx'],$s.ljust(0).inspect,$s.ljust(4,'ab').inspect");
        Assert.Equal("\"éx水_水\"\n\"\\xC3\\xA9x\"\n7\n\"Q\"\n\"Qaba\"\n", output.ToString());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
