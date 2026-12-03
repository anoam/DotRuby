using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringRindexTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SearchesCharacterOffsetsAndReturnsCharacterIndicesWithNativeEncodingRules(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8","US-ASCII","BINARY"].each do |enc|
             ["UTF-8","US-ASCII","BINARY"].each do |nenc|
              ["", "abcabc", "aaaaa", "ababa", "a\x00b", "aé😀éz", "e\u0301", "\xFFa", "\xC3", "\xE1\x80", "\xE1\x80a", "\xC3\xA9\x80a", "\xED\xA0\x80a", "\xF4\x90\x80\x80a", "\x80\x80\x80\x80\x80a", "\xC3\xA9\x80\x80\x80\x80a"].each do |raw|
               ["", "a", "aa", "aba", "bc", "abcabc", "aaaaa", "ababa", "z", "\x00", "é", "😀", "\u0301", "\xFF", "\xC3", "\xA9", "\xE1\x80", "\x80", "élonglong"].each do |nraw|
                [-9223372036854775808,-9,-6,-3,-1,0,1,2,3,5,6,9,9223372036854775807,1.9,-1.9].each do |offset|
                 s=raw.b.force_encoding(enc);n=nraw.b.force_encoding(nenc)
                 begin;puts s.rindex(n,offset) {raise "block called"};rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
                end
                s=raw.b.force_encoding(enc);n=nraw.b.force_encoding(nenc)
                begin;puts s.rindex(n);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
               end
              end
             end
            end
            """;
        AssertOracle(source, "41645e1414dfc9e9629ecf241efc335ece58296d0fe563f8daf644c2d77d34a3", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreservesSavedLengthCallbackOrderLiveOperandsErrorsAndOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class RindexNeedle
             def initialize(after,needle,tag);@after=after;@needle=needle;@tag=tag;end
             def to_str
              $calls=$calls+1;puts "to_str"
              $s.replace(@after).force_encoding(@tag);$n.replace(@needle).force_encoding(@tag);$n
             end
             private :to_str
             def to_s;raise "to_s called";end
            end
            class RindexOffset
             def initialize(after,needle,tag,pos);@after=after;@needle=needle;@tag=tag;@pos=pos;end
             def to_int
              $calls=$calls+1;puts "to_int"
              $s.replace(@after).force_encoding(@tag);$n.replace(@needle).force_encoding(@tag);@pos
             end
             private :to_int
             def to_i;raise "to_i called";end
            end
            $calls=0;$n="n"
            $s="".b
            puts $s.rindex("",RindexOffset.new("abcd","ignored","UTF-8",0)),$s.inspect,$calls
            $s="".b
            puts $s.rindex("",RindexOffset.new("abcd","ignored","UTF-8",1)),$s.inspect,$calls
            $s="abc".b
            puts $s.rindex("",RindexOffset.new("abcdef","ignored","UTF-8",4)),$s.inspect,$calls
            $s="abc".b
            puts $s.rindex("",RindexOffset.new("abcdef","ignored","UTF-8",-1)),$s.inspect,$calls
            $s="abcdef".b
            puts $s.rindex("",RindexOffset.new("a","ignored","UTF-8",-1)),$s.inspect,$calls
            $s="abcdef".b
            puts $s.rindex("",RindexOffset.new("a","ignored","UTF-8",3)),$s.inspect,$calls
            $s="abc".b
            puts $s.rindex("",RindexOffset.new("","ignored","UTF-8",0)),$s.inspect,$calls
            [-7,-3,-1,0,1,3,4,6,7].each do |pos|
             $s="abc".b.force_encoding("UTF-8")
             puts $s.rindex(RindexNeedle.new("abcdef","f","UTF-8"),pos),$s.inspect,$calls
            end
            [-7,-3,-1,0,1,3,4,6,7].each do |pos|
             $s="abcdef".b.force_encoding("UTF-8")
             puts $s.rindex(RindexNeedle.new("a","","UTF-8"),pos),$s.inspect,$calls
            end
            [-7,-3,-1,0,1,3,4,6,7].each do |pos|
             $s="abc".b.force_encoding("UTF-8")
             puts $s.rindex(RindexNeedle.new("ééééé","é","UTF-8"),pos),$s.inspect,$calls
            end
            $s="start";$n="n"
            puts $s.rindex(RindexNeedle.new("éab","b","UTF-8"),RindexOffset.new("zaéb","é","UTF-8",1)),$s,$n,$calls
            $s="abc";$n="b"
            puts $s.rindex($n,RindexOffset.new("aéz","é","UTF-8",1)),$s,$n
            class RindexBinaryNeedle
             def to_str;$s.replace("é");$n.replace("\xFF").force_encoding("BINARY");$n;end
            end
            [0,1,2,3,6,7].each do |pos|
             $s="abcdef"
             begin;puts $s.rindex(RindexBinaryNeedle.new,pos);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            end
            class RindexSelf
             def to_str;$s.replace("new");$s;end
            end
            $s="old";puts $s.rindex(RindexSelf.new),$s
            $s="abc";puts $s.rindex(RindexNeedle.new("abcdef","f","UTF-8")),$s.inspect
            $s="abc";puts $s.rindex(RindexNeedle.new("abcdef","","UTF-8")),$s.inspect
            $s="abcdef";puts $s.rindex(RindexNeedle.new("é","","UTF-8")),$s.inspect
            class RindexBad
             def to_str;puts "bad needle";1;end
            end
            class RindexMissing
             def to_s;"a";end
            end
            class RindexWrongInt
             def to_int;puts "wrong int";"1";end
            end
            class RindexRaises
             def to_str;$s.clear;raise "needle raised";end
            end
            class RindexOffsetRaises
             def to_int;$s.clear;raise "offset raised";end
            end
            [nil,true,false,1,1.5,:a,[],{},Object.new,RindexMissing.new,RindexBad.new].each do |n|
             begin;puts "abc".rindex(n);rescue TypeError=>e;puts e.class,e.message;end
             begin;puts "abc".rindex(n,99);rescue TypeError=>e;puts e.class,e.message;end
             puts "abc".rindex(n,-99)
            end
            [nil,true,false,"1",:a,[],{},Object.new,RindexWrongInt.new,9223372036854775808,-9223372036854775809,1.0/0.0,-1.0/0.0,0.0/0.0,9223372036854775808.0,-9223372036854775808.0].each do |pos|
             begin;puts "abc".rindex(RindexBad.new,pos);rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            $s="abc"
            begin;$s.rindex(RindexRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            $s="abc"
            begin;$s.rindex(RindexBad.new,RindexOffsetRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            begin;"abc".rindex;rescue ArgumentError=>e;puts e.message;end
            begin;"abc".rindex(RindexBad.new,RindexOffsetRaises.new,1);rescue ArgumentError=>e;puts e.message;end
            begin;"abc".rindex(key:"a");rescue TypeError=>e;puts e.message;end
            n="é";s="aé😀z"
            class << n
             def to_str;raise "String to_str called";end
             def valid_encoding?;raise "valid_encoding? called";end
             def bytes;raise "needle bytes called";end
             def encoding;raise "needle encoding called";end
            end
            class << s
             def length;raise "length called";end
             def size;raise "size called";end
             def bytes;raise "bytes called";end
             def encoding;raise "encoding called";end
             def index(*args);raise "index called";end
             def include?(*args);raise "include? called";end
             def start_with?(*args);raise "start_with? called";end
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
            end
            puts s.rindex(n,0) {raise "block called"}
            def rindex_argument;puts "evaluated";"a";end
            puts "abc".rindex(rindex_argument)
            class << s
             def rindex(*args);"singleton";end
            end
            puts s.rindex(nil)
            class String;def rindex(*args);"class override";end;end
            puts "abc".rindex(nil),s.rindex(nil)
            class String;private :rindex;end
            begin;"abc".rindex("a");rescue NoMethodError;puts "private";end
            """;
        AssertOracle(source, "4e6a5d16c20b944be092c3357b35be58bf1f61035dacea8c0b4423c43617b099", json, optimize, 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsFrozenSubclassBorrowedStorageAndPreservesCachesSnapshotsAndSpareCapacity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class RindexSubclass < String;end;$subclass=RindexSubclass;$seed='x'");
        var type = Reference(globals["$seed"]!).GetType();
        var tagProperty = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tagProperty.PropertyType, typeof(byte[])], null)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var encoding in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[] { 0xc3, 0xa9, 120 }, new byte[] { 0xff, 120 }, new byte[] { 0xe1, 0x80, 120 } })
        {
            Run("$seed=''.force_encoding('" + encoding + "')");
            var tag = tagProperty.GetValue(Reference(globals["$seed"]!))!;
            var source = constructor.Invoke([Reference(globals["$subclass"]!), tag, bytes]);
            globals["$s"] = wrap.Invoke(null, [source]);
            Run("$saved=$s.b;$before=[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect];$needle='x'.force_encoding('" + encoding + "');$ncache=[$needle.length,$needle.inspect]");
            var needle = Reference(globals["$needle"]!);
            frozen.SetValue(source, true);
            frozen.SetValue(needle, true);
            var sourceBefore = fields.Select(field => field.GetValue(source)).ToArray();
            var needleBefore = fields.Select(field => field.GetValue(needle)).ToArray();
            Run("puts $s.rindex($needle),$s.rindex(''),$before==[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect],$saved.bytes==$s.bytes,$ncache==[$needle.length,$needle.inspect]");
            Assert.Equal((bytes.Length == 0 ? "" : encoding == "UTF-8" && bytes[0] == 0xc3 ? "1" : (bytes.Length - 1).ToString()) + "\n" + (encoding == "UTF-8" && bytes.Length > 0 && bytes[0] == 0xc3 ? 2 : bytes.Length) + "\ntrue\ntrue\ntrue\n", output.ToString());
            Assert.Equal(sourceBefore, fields.Select(field => field.GetValue(source)).ToArray());
            Assert.Equal(needleBefore, fields.Select(field => field.GetValue(needle)).ToArray());
            var backing = backingField.GetValue(source)!;
            Assert.Same(bytes, backing.GetType().GetProperty("Bytes")!.GetValue(backing));
            output.GetStringBuilder().Clear();
        }
        // Both strings have unshared writable backing with nonlogical high bytes.
        Run("$s='';$s << 'abc';$needle='';$needle << 'b';$cache=[$s.length,$s.inspect,$needle.length,$needle.inspect]");
        foreach (var name in new[] { "$s", "$needle" })
        {
            var text = Reference(globals[name]!);
            var backing = backingField.GetValue(text)!;
            var buffer = (byte[])backing.GetType().GetProperty("Bytes")!.GetValue(backing)!;
            var count = (int)backing.GetType().GetProperty("Count")!.GetValue(backing)!;
            Assert.True(buffer.Length > count);
            buffer.AsSpan(count).Fill(0xff);
        }
        var originals = new[] { "$s", "$needle" }.Select(name => Reference(globals[name]!)).ToArray();
        var fieldValues = originals.Select(text => fields.Select(field => field.GetValue(text)).ToArray()).ToArray();
        var buffers = originals.Select(text => (byte[])backingField.GetValue(text)!.GetType().GetProperty("Bytes")!.GetValue(backingField.GetValue(text))!).ToArray();
        var copies = buffers.Select(buffer => buffer.ToArray()).ToArray();
        Run("puts $s.rindex($needle),$s.rindex('c'),$s.rindex(\"\\xFF\"),$cache==[$s.length,$s.inspect,$needle.length,$needle.inspect]");
        Assert.Equal("1\n2\n\ntrue\n", output.ToString());
        for (var i = 0; i < originals.Length; i++)
        {
            Assert.Equal(fieldValues[i], fields.Select(field => field.GetValue(originals[i])).ToArray());
            Assert.Equal(copies[i], buffers[i]);
            Assert.True((bool)backingField.GetValue(originals[i])!.GetType().GetProperty("CanMutate")!.GetValue(backingField.GetValue(originals[i]))!);
        }
        output.GetStringBuilder().Clear();
        Run("$saved=$s.b;$hash={$s=>7};puts $s.rindex('bc'),$hash['abc'];$s.setbyte(0,65);puts $saved,$hash['abc'],$s.rindex('abc'),$s.rindex('Abc');$s.clear;puts $s.rindex('abc'),$s.rindex('')");
        Assert.Equal("1\n7\nabc\n7\n\n0\n\n0\n", output.ToString());
    }

    private static void AssertOracle(string source, string expectedHash, bool json, bool optimize, int repeats)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < repeats; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            // CRuby 3.3.5 exact output; both raw reference versions retained in r4m3 handoff.
            Assert.Equal(expectedHash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
