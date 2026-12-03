using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringCaseCompareTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesPinnedNativeBytesCompatibilityAndMalformedCharacterOrder(bool json, bool optimize)
    {
        const string source = """
            raws=["", "a", "A", "ab", "AB", "aBz", "AbZ", "Z", "[", "@", "`", "{", "a\x00B", "A\x00b", "é", "É", "ß", "SS", "İ", "i", "Σ", "σ", "😀", "\xFF", "\xC3", "\xC3\xFF", "\xC3\xA9", "\xE1\x80", "\xE1\x80A", "\xE1\x80\x80", "\xED\xA0\x80", "\xF4\x90\x80\x80", "\x80A", "\x80a", "\xC0\x80", "\xF0\x9F\x98\x80"]
            ["UTF-8","US-ASCII","BINARY"].each do |enc|
             ["UTF-8","US-ASCII","BINARY"].each do |nenc|
              raws.each do |raw|
               raws.each do |nraw|
                s=raw.b.force_encoding(enc);n=nraw.b.force_encoding(nenc)
                saved=s.b;nsaved=n.b
                puts s.casecmp(n) {raise "block called"}
                puts s.bytes==saved.bytes,n.bytes==nsaved.bytes,s.encoding.name,n.encoding.name
               end
              end
             end
            end
            # Stale native VALID/BROKEN after interior deletion must affect compatibility.
            ["AéB", "A\xFFB"].each do |raw|
             ["UTF-8","US-ASCII","BINARY"].each do |enc|
              ["", "ab", "AB", "é", "\xFF"].each do |other|
               s=raw.b.force_encoding("UTF-8");s.valid_encoding?;s.slice!(1,1)
               n=other.b.force_encoding(enc)
               puts s.casecmp(n),n.casecmp(s),s.valid_encoding?,s.ascii_only?,n.valid_encoding?,n.ascii_only?
              end
             end
            end
            # Every unsigned byte and ASCII fold boundary, without text projection.
            i=0
            while i<256
             s="x";s.setbyte(0,i)
             ["UTF-8","US-ASCII","BINARY"].each do |enc|
              s.force_encoding(enc)
              ["A", "a", "Z", "z", "@", "[", "`", "{", "\x80", "\xFF"].each do |n|
               n=n.b.force_encoding(enc);puts s.casecmp(n),n.casecmp(s)
              end
             end
             i=i+1
            end
            """;
        AssertOracle(source, "927f192b8c10e03f78ac3d10df9cd23bd82aadd4f4a2e578dcbe58220bb71421", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UsesOptionalPrivateConversionLiveOperandsErrorsAndOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class CasecmpConversion
             def initialize(after,other,tag);@after=after;@other=other;@tag=tag;end
             def to_str
              $calls=$calls+1;puts "to_str"
              $s.replace(@after).force_encoding(@tag);$n.replace(@other).force_encoding(@tag);$n
             end
             private :to_str
             def to_s;raise "to_s called";end
            end
            $calls=0;$n="before"
            [["AbC","abc","UTF-8"],["é","É","UTF-8"],["\xC3\xFF","é","UTF-8"],["\xFFa","\xFFA","BINARY"],["\xFFa","\xFFA","US-ASCII"]].each do |args|
             a,b,c=args;$s="old";puts $s.casecmp(CasecmpConversion.new(a,b,c)),$s.inspect,$n.inspect,$s.encoding.name,$calls
            end
            class CasecmpSelf
             def to_str;$s.replace("new");$s;end
            end
            $s="before";puts $s.casecmp(CasecmpSelf.new),$s
            class CasecmpNil
             def to_str;puts "nil conversion";$s.replace("effects");nil;end
            end
            puts $s.casecmp(CasecmpNil.new),$s
            class CasecmpWrong
             def to_str;puts "wrong conversion";1;end
            end
            class CasecmpFalse
             def to_str;false;end
            end
            class CasecmpStringOnly
             def to_s;raise "to_s called";end
            end
            class CasecmpRaises
             def to_str;$s.clear;raise "conversion failed";end
            end
            class CasecmpBinary
             def to_str;$s.replace("é");"é".b;end
            end
            puts $s.casecmp(CasecmpBinary.new)
            [nil,true,false,1,1.5,:a,[],{},Object.new,CasecmpStringOnly.new,CasecmpNil.new,CasecmpWrong.new,CasecmpFalse.new].each do |n|
             begin;puts "abc".casecmp(n);rescue TypeError=>e;puts e.class,e.message;end
            end
            begin;$s.casecmp(CasecmpRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            begin;"abc".casecmp;rescue ArgumentError=>e;puts e.message;end
            begin;"abc".casecmp(CasecmpRaises.new,CasecmpRaises.new);rescue ArgumentError=>e;puts e.message;end
            puts "abc".casecmp(key:"a")
            s="AbC";n="abc"
            class << s
             def downcase;raise "downcase called";end
             def bytes;raise "bytes called";end
             def encoding;raise "encoding called";end
             def length;raise "length called";end
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
             def <=>(other);raise "comparison called";end
            end
            class << n
             def downcase;raise "downcase called";end
             def to_str;raise "to_str called";end
             def ascii_only?;raise "ascii_only? called";end
             def valid_encoding?;raise "valid_encoding? called";end
            end
            puts s.casecmp(n) {raise "block called"}
            def casecmp_argument;puts "evaluated";"abc";end
            puts s.casecmp(casecmp_argument)
            class << s;def casecmp(*args);"singleton";end;end
            puts s.casecmp(nil)
            class String;def casecmp(*args);"class override";end;end
            puts "abc".casecmp(nil),s.casecmp(nil)
            class String;private :casecmp;end
            begin;"abc".casecmp("a");rescue NoMethodError;puts "private";end
            """;
        AssertOracle(source, "a872fa142c82d8ef9e97fe90e8d0b7d37a60fa91645be7c3ecb5208ef95f3758", json, optimize, 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesFrozenSubclassBorrowedBytesCachesAndWritableCapacity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
        Run("class CasecmpSubclass < String;end;$subclass=CasecmpSubclass;$seed='x'");
        var type = Reference(globals["$seed"]!).GetType();
        var tagProperty = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tagProperty.PropertyType, typeof(byte[])], null)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var encoding in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[] { 0xc3, 0xa9, 65 }, new byte[] { 0xff, 65 }, new byte[] { 0xe1, 0x80, 65 } })
        {
            Run("$seed=''.force_encoding('" + encoding + "')");
            var tag = tagProperty.GetValue(Reference(globals["$seed"]!))!;
            var source = constructor.Invoke([Reference(globals["$subclass"]!), tag, bytes]);
            globals["$s"] = wrap.Invoke(null, [source]);
            Run("$saved=$s.b;$n=$s.b.force_encoding('" + encoding + "');$before=[$s.length,$s.inspect,$s.valid_encoding?,$s.ascii_only?,$n.length,$n.inspect,$n.valid_encoding?,$n.ascii_only?]");
            var other = Reference(globals["$n"]!);
            frozen.SetValue(source, true);
            frozen.SetValue(other, true);
            var originals = new[] { source, other };
            var before = originals.Select(text => fields.Select(field => field.GetValue(text)).ToArray()).ToArray();
            Run("puts $s.casecmp($n),$n.casecmp($s),$s.casecmp($s),$saved.bytes==$s.bytes,$before==[$s.length,$s.inspect,$s.valid_encoding?,$s.ascii_only?,$n.length,$n.inspect,$n.valid_encoding?,$n.ascii_only?]");
            Assert.Equal("0\n0\n0\ntrue\ntrue\n", output.ToString());
            for (var i = 0; i < originals.Length; i++)
                Assert.Equal(before[i], fields.Select(field => field.GetValue(originals[i])).ToArray());
            var backing = backingField.GetValue(source)!;
            Assert.Same(bytes, backing.GetType().GetProperty("Bytes")!.GetValue(backing));
            output.GetStringBuilder().Clear();
        }
        Run("$s='';$s << 'AbC';$n='';$n << 'aBc';$cache=[$s.length,$s.inspect,$s.valid_encoding?,$n.length,$n.inspect,$n.valid_encoding?]");
        var texts = new[] { "$s", "$n" }.Select(name => Reference(globals[name]!)).ToArray();
        foreach (var text in texts)
        {
            var backing = backingField.GetValue(text)!;
            var buffer = (byte[])backing.GetType().GetProperty("Bytes")!.GetValue(backing)!;
            var count = (int)backing.GetType().GetProperty("Count")!.GetValue(backing)!;
            Assert.True(buffer.Length > count);
            buffer.AsSpan(count).Fill(0xff);
        }
        var states = texts.Select(text => fields.Select(field => field.GetValue(text)).ToArray()).ToArray();
        Run("puts $s.casecmp($n),$s.casecmp('ABCD'),$s.casecmp(\"AbC\\xFF\"),$cache==[$s.length,$s.inspect,$s.valid_encoding?,$n.length,$n.inspect,$n.valid_encoding?]");
        Assert.Equal("0\n-1\n-1\ntrue\n", output.ToString());
        for (var i = 0; i < texts.Length; i++)
        {
            Assert.Equal(states[i], fields.Select(field => field.GetValue(texts[i])).ToArray());
            var backing = backingField.GetValue(texts[i])!;
            Assert.True((bool)backing.GetType().GetProperty("CanMutate")!.GetValue(backing)!);
        }
        output.GetStringBuilder().Clear();
        Run("$saved=$s.b;$hash={$s=>7};puts $s.casecmp($n);$s.setbyte(0,90);puts $saved,$hash['AbC'],$s.casecmp($n)");
        Assert.Equal("0\nAbC\n7\n1\n", output.ToString());
    }

    private static void AssertOracle(string source, string hash, bool json, bool optimize, int repeat)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < repeat; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(hash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
