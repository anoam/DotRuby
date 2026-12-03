using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringSliceTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SlicesCharactersRangesAndActualStringsAcrossEncodings(bool json, bool optimize)
    {
        const string source = """
            def report(r)
             if r==nil;puts 'nil';else;puts r.inspect,r.encoding.name,r.length,r.valid_encoding?;r.clear;end
            end
            ['UTF-8','US-ASCII','BINARY'].each do |enc|
             ['', 'abc', 'aé😀z', "a\x00b", "\xFFa", "\xC3", "\xE1\x80", "\xC3\xA9\x80a", "\xED\xA0\x80a", "\xF4\x90\x80\x80a", 'a'*100+"\xC3\xA9\x80", 'a'*100+"\xE1\x80"].each do |raw|
              s=raw.b.force_encoding(enc);copy=s.b;h={s=>7};before=s.inspect
              [-9223372036854775808,-120,-9,-4,-3,-2,-1,0,1,2,3,4,8,120,9223372036854775807,1.9,-1.9].each do |pos|
               report(s.slice(pos));report(s[pos])
               [-1,0,1,2,5,9223372036854775807].each do |len|;report(s.slice(pos,len));report(s[pos,len]);end
              end
              [(0..1),(0...1),(-2..-1),(4..4),(5..8),(-9..-1),(3..1),(..1),(...1),(1..),(1...),(nil..nil),(nil...nil),(..-10),(..-9223372036854775808),(..1.9),(1.9..)].each do |range|
               report(s.slice(range));report(s[range])
              end
              ['UTF-8','US-ASCII','BINARY'].each do |nenc|
               ['', 'a','é',"\xFF", "\xA9", "\x80", 'x'*150].each do |nraw|
                n=nraw.b.force_encoding(nenc)
                begin;report(s.slice(n));report(s[n]);rescue Encoding::CompatibilityError=>e;puts e.class;end
               end
              end
              puts s.inspect==before,s==copy,h[copy]
             end
            end
            """;
        AssertOracle(source, "47f81809769b46730010bc17f4a67f3aeafc22e2222667ff8a10761467abe1ac", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NormalizesRangesBeforeCallbacksAndNumericSlicesAfterCallbacks(bool json, bool optimize)
    {
        const string source = """
            def report(r);puts r==nil ? 'nil' : r.inspect;end
            class SliceIndex
             def initialize(n,after,tag);@n=n;@after=after;@tag=tag;end
             def to_int;puts @after;$s.replace(@after).force_encoding(@tag);@n;end
             private :to_int
             def <=>(other);0;end
            end
            ['abc','éab',''].each do |initial|
             ['aé😀z','x',''].each do |after|
              ['UTF-8','US-ASCII','BINARY'].each do |tag|
               [-5,-3,-2,-1,0,1,2,3,4,6].each do |pos|
                $s=initial.b.force_encoding('UTF-8');report($s.slice(SliceIndex.new(pos,after,tag)));puts $s.encoding.name
                $s=initial.b.force_encoding('UTF-8');report($s.slice(SliceIndex.new(pos,after,tag),SliceIndex.new(3,'XYZ','UTF-8')))
                $s=initial.b.force_encoding('UTF-8');report($s.slice((SliceIndex.new(pos,after,tag)..SliceIndex.new(-1,'XYZ','UTF-8'))))
                $s=initial.b.force_encoding('UTF-8');report($s.slice((SliceIndex.new(pos,after,tag)...)))
                $s=initial.b.force_encoding('UTF-8');report($s.slice((..SliceIndex.new(pos,after,tag))))
               end
              end
             end
            end
            """;
        AssertOracle(source, "8d33070e2e4676ac525de7409511b27c768d1440976200d9d24e2e00857b8ccf", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReportsNativeConversionErrorsAndKeepsAliasesIndependent(bool json, bool optimize)
    {
        const string source = """
            class SliceBad
             def to_int;puts 'bad index';1.0;end
             def to_str;raise 'to_str called';end
            end
            class SliceOnlyString
             def to_str;raise 'to_str called';end
            end
            class SliceHuge
             def to_int;9223372036854775808;end
            end
            class SliceGood
             def to_int;puts 'good index';0;end
             private :to_int
            end
            [nil,true,false,'a',:a,[],{},Object.new,SliceBad.new,SliceOnlyString.new,SliceHuge.new,9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |arg|
             begin;puts 'abc'.slice(arg).inspect;rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;puts 'abc'.slice(arg,SliceGood.new).inspect;rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;puts 'abc'.slice(SliceGood.new,arg).inspect;rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [(..'z'),('a'..'z'),(..9223372036854775808),(9223372036854775808..)].each do |arg|
             begin;puts 'abc'.slice(arg).inspect;rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            begin;'a'.slice;rescue ArgumentError=>e;puts e.message;end
            begin;'a'.slice(SliceBad.new,SliceGood.new,1);rescue ArgumentError=>e;puts e.message;end
            s='abc';n='a'.b
            class << n;def to_str;raise 'to_str called';end;end
            class << s
             def bytes;raise 'bytes called';end
             def length;raise 'length called';end
             def bytesize;raise 'bytesize called';end
             def index(*args);raise 'index called';end
             def byteslice(*args);raise 'byteslice called';end
             def to_s;raise 'to_s called';end
            end
            puts s.slice(0).inspect,s[0,2].inspect,s[n].encoding.name
            class << s;def slice(*args);'singleton slice';end;end
            puts s.slice(0),s[0].inspect
            class << s;def [](*args);'singleton bracket';end;end
            puts s[0]
            class String;def slice(*args);'class slice';end;end
            puts 'abc'.slice(0),'abc'[0]
            class String;private :slice;end
            begin;'a'.slice(0);rescue NoMethodError;puts 'private slice';end
            puts 'a'[0]
            class String;def [](*args);'class bracket';end;end
            puts 'abc'[0]
            class String;private :[];end
            begin;'a'[0];rescue NoMethodError;puts 'private bracket';end
            """;
        AssertOracle(source, "3324360b93683665047f15f988b60bf8559ad0aa98152d4c1cb38d298b3a6473", json, optimize, 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SaturatesInclusiveLongMaxFollowingCurrentTargetSources(bool json, bool optimize)
    {
        // Expected values derive from current 3.3.14/3.4.13 range.c, not the
        // installed older interpreters, which wrap LONG_MAX instead.
        const string source = """
            ['UTF-8','US-ASCII','BINARY'].each do |enc|
             ['','abc','aé😀z',"\xFFa"].each do |raw|
              s=raw.b.force_encoding(enc)
              raise 'max all' if s.slice((0..9223372036854775807))!=s || s[(..9223372036854775807)]!=s
              raise 'max exclude' if s.slice((0...9223372036854775807))!=s
              if s.length>0
               raise 'max from1' if s[(1..9223372036854775807)]!=s.slice(1,9223372036854775807)
               raise 'max negative' if s[(-1..9223372036854775807)]!=s.slice(-1)
              end
              raise 'bad start' if s[(9223372036854775807..)]!=nil || s[(-9223372036854775808..)]!=nil
              raise 'min end' if s[(..-9223372036854775808)]!=''.force_encoding(enc)
             end
            end
            """;
        using var script = new RubyInterpreter(TextWriter.Null,optimize ? new IdentityOptimizer() : null).PrepareBytecode(source,useJson:json);
        script.Execute();script.Execute();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReturnsFreshBaseStringsWithoutMetadataAndPreservesBorrowedSnapshotsAndFrozenFields(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class SliceSubclass < String;end;$subclass=SliceSubclass;$seed='é';$base=String");
        var type = Reference(globals["$seed"]!).GetType();
        var tag = type.GetProperty("Encoding")!.GetValue(Reference(globals["$seed"]!))!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tag.GetType(), typeof(byte[])], null)!;
        var borrowed = new byte[] { 0xc3, 0xa9, 97 };
        var text = constructor.Invoke([Reference(globals["$subclass"]!), tag, borrowed]);
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        globals["$s"] = wrap.Invoke(null, [text]);
        Run("class << $s;def marker;7;end;end;$cache=[$s.length,$s.inspect];$snapshot=$s.b;$hash={$s.to_s=>9};$result=$s.slice(0,9);$needle=$s");
        var result = Reference(globals["$result"]!);
        Assert.NotSame(text,result);
        Assert.Same(Reference(globals["$base"]!),type.GetProperty("Class")!.GetValue(result));
        Run("begin;$result.marker;raise 'copied singleton';rescue NoMethodError;end;$result.setbyte(0,88);raise 'borrowed/snapshot' if $s!='éa' || $snapshot.bytes!=[195,169,97] || $hash['éa']!=9;$selected=$s[$needle];$selected << '!';raise 'selector/source' if $selected!='éa!' || $needle!='éa'");
        Assert.Equal(new byte[] { 0xc3,0xa9,97 },borrowed);
        Assert.Same(Reference(globals["$base"]!),type.GetProperty("Class")!.GetValue(Reference(globals["$selected"]!)));
        type.GetProperty("Value")!.GetValue(text);
        type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(text,true);
        var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var before=fields.Select(f=>f.GetValue(text)).ToArray();
        Run("$r=$s.slice(0,9);$r << '!';$r=$s[0..9];$r.clear;$r=$s[$s];$r.clear;$r=$s.slice(2,0);$r << '!';raise 'frozen source' if $s!='éa' || $s.length!=2 || $s.marker!=7");
        Assert.Equal(before,fields.Select(f=>f.GetValue(text)).ToArray());
        Run("$s='';$s << 'abc';$s.length;$s.inspect");
        var backing=type.GetField("backing",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var original=backing.GetValue(Reference(globals["$s"]!))!;
        var buffer=(byte[])original.GetType().GetProperty("Bytes")!.GetValue(original)!;
        Assert.True(buffer.Length>3);buffer.AsSpan(3).Fill(255);
        Run("$r=$s[0,99];$r << 'X';raise 'capacity' if $r!='abcX' || $s!='abc';$s << 'Y';raise 'independent' if $r!='abcX'");
        Assert.Same(original,backing.GetValue(Reference(globals["$s"]!)));
        Assert.All(buffer[4..],b=>Assert.Equal((byte)255,b));
    }

    private static void AssertOracle(string source, string hash, bool json, bool optimize, int repeats)
    {
        // Matrix uses CRuby 3.4.11/current3.3.14 invalid-byte/LONG_MIN fixes.
        // Callback/errors groups use CRuby 3.3.5 START then LENGTH policy.
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < repeats; run++)
        {
            output.GetStringBuilder().Clear();script.Execute();
            Assert.Equal(hash,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
