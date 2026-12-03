using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringInsertTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InsertsCharacterPositionsAcrossEncodingsMalformedBytesAndSelf(bool json, bool optimize)
    {
        const string source = """
            ['UTF-8','US-ASCII','BINARY'].each do |enc|
             ['UTF-8','US-ASCII','BINARY'].each do |venc|
              ['', 'abc', 'aé😀z', "a\x00b", "\xFFa", "\xC3", "\xE1\x80", "\xC3\xA9\x80a", "\xED\xA0\x80a", "\xF4\x90\x80\x80a"].each do |raw|
               ['', 'X', 'é', "\xFF", "\xA9", "\x80\x80"].each do |vraw|
                [-9223372036854775808,-9,-6,-4,-3,-2,-1,0,1,2,3,4,6,9,9223372036854775807,1.9,-1.9].each do |pos|
                 s=raw.b.force_encoding(enc);v=vraw.b.force_encoding(venc);copy=s.b;h={s=>7};before=s.b
                 begin;r=s.insert(pos,v) {raise 'block called'};puts r==s,s.inspect,s.encoding.name,s.length,s.valid_encoding?,v.inspect,copy.bytes==before.bytes,h[before];rescue IndexError,Encoding::CompatibilityError=>e;puts e.class,e.message,s.inspect;end
                end
               end
               [-5,-2,-1,0,1,2,5].each do |pos|
                s=raw.b.force_encoding(enc)
                begin;puts s.insert(pos,s).inspect,s.encoding.name,s.length,s.valid_encoding?;rescue IndexError=>e;puts e.message;end
               end
              end
             end
            end
            """;
        AssertOracle(source, "c0ffc2b5ea4599c5937c97c2c6884d43643a8d266651100710be4a05b78d7ae8", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CapturesSingleByteModeAfterIndexAndObservesLiveValueCallbacks(bool json, bool optimize)
    {
        const string source = """
            class InsertIndex
             def initialize(after,pos,tag);@after=after;@pos=pos;@tag=tag;end
             def to_int;puts 'index';$s.replace(@after).force_encoding(@tag);@pos;end
             private :to_int
            end
            class InsertValue
             def initialize(after,tag,value,freeze);@after=after;@tag=tag;@value=value;@freeze=freeze;end
             def to_str;puts 'value';$s.replace(@after).force_encoding(@tag);$s.freeze if @freeze;@value;end
             private :to_str
            end
            ['abc','éab',''.b].each do |initial|
             ['aé😀z','x',''].each do |after|
              [-5,-3,-2,-1,0,1,2,3,4,6].each do |pos|
               $s=initial.b.force_encoding('UTF-8');puts initial.inspect,after.inspect,pos
               begin;puts $s.insert(pos,InsertValue.new(after,'UTF-8','X',false)).inspect;rescue Exception=>e;puts e.class,e.message;end
              end
             end
            end
            [-5,-2,-1,0,2,9].each do |pos|
             $s='abc';begin;puts $s.insert(InsertIndex.new('éab',pos,'UTF-8'),InsertValue.new('zéz','UTF-8','X',false)).inspect;rescue Exception=>e;puts e.class,e.message;end
            end
            ['UTF-8','US-ASCII','BINARY'].each do |initialtag|
             ['UTF-8','US-ASCII','BINARY'].each do |aftertag|
              [-4,-2,-1,0,1,2,3,4].each do |pos|
               $s='abc'.b.force_encoding(initialtag)
               begin;puts $s.insert(pos,InsertValue.new('éz',aftertag,'X',false)).inspect,$s.encoding.name;rescue Exception=>e;puts e.class,e.message;end
              end
             end
            end
            """;
        AssertOracle(source, "29a98b9355d4a28c5f37c7a0b6101bfea66d7bd3b204f89b0df12001eb705310", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CoercesWithNativeErrorOrderAndUsesOrdinaryLookup(bool json, bool optimize)
    {
        const string source = """
            class InsertBadInt
             def to_int;puts 'bad index';1.0;end
            end
            class InsertHuge
             def to_int;9223372036854775808;end
            end
            class InsertBadValue
             def to_str;puts 'bad value';false;end
            end
            class InsertRaises
             def to_str;$s.replace('effect');raise 'conversion failed';end
            end
            class InsertOnly
             def to_s;raise 'to_s called';end
             def to_i;raise 'to_i called';end
            end
            [nil,true,false,'0',:a,[],{},Object.new,InsertBadInt.new,InsertOnly.new,InsertHuge.new,9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |idx|
             begin;'a'.insert(idx,InsertBadValue.new);rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [-9,-2,-1,0,1,9].each do |idx|
             [nil,true,false,65,1.5,:a,[],{},Object.new,InsertOnly.new,InsertBadValue.new].each do |v|
              begin;'a'.insert(idx,v);rescue TypeError=>e;puts e.message;end
             end
            end
            $s='a';begin;$s.insert(0,InsertRaises.new);rescue RuntimeError=>e;puts e.message,$s;end
            begin;'a'.insert;rescue ArgumentError=>e;puts e.message;end
            begin;'a'.insert(InsertBadInt.new);rescue ArgumentError=>e;puts e.message;end
            begin;'a'.insert(InsertBadInt.new,InsertBadValue.new,1);rescue ArgumentError=>e;puts e.message;end
            s='direct';class << s;def to_str;raise 'String conversion called';end;end
            puts 'a'.insert(-1,s)
            class Integer
             def to_str;'integer';end
            end
            puts 'a'.insert(-1,65),'a'.insert(0,65)
            s='ab'
            class << s
             def length;raise 'length called';end
             def size;raise 'size called';end
             def bytes;raise 'bytes called';end
             def bytesize;raise 'bytesize called';end
             def encoding;raise 'encoding called';end
             def to_s;raise 'to_s called';end
             def concat(*v);raise 'concat called';end
             def prepend(*v);raise 'prepend called';end
             def []=(*v);raise 'setter called';end
             def marker;7;end
            end
            s.insert(1,'X');s.insert(-1,'Y');puts s.inspect,s.marker
            class << s
             def insert(i,v);'singleton override';end
            end
            puts s.insert(0,'x')
            class String
             def insert(i,v);'class override';end
            end
            puts 'a'.insert(0,'x')
            class String
             private :insert
            end
            begin;'a'.insert(0,'x');rescue NoMethodError;puts 'private insert';end
            """;
        AssertOracle(source, "66953b69783c659db10f7c31947cde729f028befdab081f9ddd7240292f2a287", json, optimize, 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesIdentityMetadataBorrowedBuffersSnapshotsAndLogicalCapacity(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class InsertSubclass < String;end;$subclass=InsertSubclass;$seed='é';$base=String");
        var type = Reference(globals["$seed"]!).GetType();
        var tag = type.GetProperty("Encoding")!.GetValue(Reference(globals["$seed"]!))!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tag.GetType(), typeof(byte[])], null)!;
        var borrowed = new byte[] { 0xc3, 0xa9, 97 };
        var text = constructor.Invoke([Reference(globals["$subclass"]!), tag, borrowed]);
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        globals["$s"] = wrap.Invoke(null, [text]);
        Run("class << $s;def marker;7;end;end;$cache=[$s.length,$s.inspect];$snapshot=$s.b;$hash={$s.to_s=>9};$result=$s.insert(1,$s)");
        Assert.Same(text, Reference(globals["$result"]!));
        Assert.Same(Reference(globals["$subclass"]!), type.GetProperty("Class")!.GetValue(text));
        Assert.Equal(new byte[] { 0xc3, 0xa9, 97 }, borrowed);
        Run("raise 'bytes/cache/meta' if $s.bytes!=[195,169,195,169,97,97] || $s.length!=4 || $s.marker!=7;raise 'snapshot/hash' if $snapshot.bytes!=[195,169,97] || $hash['éa']!=9;$s << '!'");
        var backing = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Run("$s='';$s << 'abc';$value='';$value << 'X';$cache=[$s.length,$s.inspect,$value.length,$value.inspect]");
        byte[] Buffer(string name)
        {
            var b = backing.GetValue(Reference(globals[name]!))!;
            return (byte[])b.GetType().GetProperty("Bytes")!.GetValue(b)!;
        }
        var original = Buffer("$s");var value = Buffer("$value");
        Assert.True(original.Length>3);Assert.True(value.Length>1);
        original.AsSpan(3).Fill(255);value.AsSpan(1).Fill(254);
        Run("$snapshot=$s.b;$hash={$s=>9};$v_snapshot=$value.b;$result=$s.insert(1,$value);raise 'logical bytes' if $s!='aXbc' || $s.length!=4 || $value!='X';raise 'snapshots' if $snapshot!='abc' || $v_snapshot!='X' || $hash['abc']!=9;$value << '?';$s << '!'");
        Assert.Equal(new byte[] { 97,98,99 }, original[..3]);
        Assert.All(original[3..], b=>Assert.Equal((byte)255,b));
        Assert.Equal((byte)88,value[0]);Assert.All(value[1..],b=>Assert.Equal((byte)254,b));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenChecksFollowConversionsCompatibilityAndBoundsAndPreservePrimedFields(bool json)
    {
        using var output = new StringWriter { NewLine="\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute(); }
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("$s='é';$s.length;$hash={$s=>7};class FrozenInsertValue;def to_str;puts 'value';'X';end;private :to_str;end");
        var text=Reference(globals["$s"]!);var type=text.GetType();
        type.GetProperty("Value")!.GetValue(text);
        type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(text,true);
        var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var before=fields.Select(f=>f.GetValue(text)).ToArray();
        Run("""
            [-9,-2,-1,0,1,9].each do |pos|
             begin;$s.insert(pos,FrozenInsertValue.new);rescue FrozenError,IndexError=>e;puts e.class,e.message;end
            end
            begin;$s.insert(9,nil);rescue TypeError=>e;puts e.class,e.message;end
            begin;$s.insert(9,"\xFF".b);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            begin;$s.insert(0,'');rescue FrozenError=>e;puts e.class,e.message;end
            begin;$s.insert(-1,'');rescue FrozenError=>e;puts e.class,e.message;end
            """);
        Assert.Equal("value\nIndexError\nindex -8 out of string\nvalue\nFrozenError\ncan't modify frozen String: \"é\"\nvalue\nFrozenError\ncan't modify frozen String: \"é\"\nvalue\nFrozenError\ncan't modify frozen String: \"é\"\nvalue\nFrozenError\ncan't modify frozen String: \"é\"\nvalue\nIndexError\nindex 9 out of string\nTypeError\nno implicit conversion of nil into String\nEncoding::CompatibilityError\nincompatible character encodings: UTF-8 and ASCII-8BIT\nFrozenError\ncan't modify frozen String: \"é\"\nFrozenError\ncan't modify frozen String: \"é\"\n",output.ToString());
        Assert.Equal(before,fields.Select(f=>f.GetValue(text)).ToArray());
    }

    private static void AssertOracle(string source, string hash, bool json, bool optimize, int repeats)
    {
        // Raw CRuby 3.3.5; 3.4.11 differs only in established diagnostics.
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < repeats; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(hash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
