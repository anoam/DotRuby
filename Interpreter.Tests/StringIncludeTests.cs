using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringIncludeTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SearchesLiveLogicalBytesWithCRubyEncodingAndMalformedNeedleRules(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8","US-ASCII","BINARY"].each do |enc|
              ["UTF-8","US-ASCII","BINARY"].each do |nenc|
                ["", "abc", "a\x00b", "é😀é", "e\u0301", "\xFFa", "\xC3", "\xC3a", "\xE1\x80", "\xE1\x80A", "\xED\xA0\x80", "\xF4\x90\x80\x80", "\x80\x80\x80\x80\x80a", "\xC3\xA9\x80\x80\x80\x80", "\xE1\xC3\xA9", "\xF0\x9F\x98\x80\x80\xC3\xA9"].each do |raw|
                  ["", "a", "b", "abc", "z", "\x00", "é", "😀", "e", "\u0301", "\xFF", "\xC3", "\xA9", "\xE1\x80", "\xE1\x80A", "\xED\xA0\x80", "\xF4\x90\x80\x80", "\x80", "\x80a", "élonglong"].each do |nraw|
                    s=raw.b.force_encoding(enc); n=nraw.b.force_encoding(nenc)
                    saved=s.b; nsaved=n.b; hash={s=>7}
                    before=[s.bytes,s.encoding.name,s.length,s.valid_encoding?,s.inspect,n.bytes,n.encoding.name,n.length,n.valid_encoding?,n.inspect]
                    begin; puts s.include?(n) {raise "block called"}; rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
                    puts before==[s.bytes,s.encoding.name,s.length,s.valid_encoding?,s.inspect,n.bytes,n.encoding.name,n.length,n.valid_encoding?,n.inspect], saved.bytes==s.bytes, nsaved.bytes==n.bytes, hash[s]
                  end
                  s=raw.b.force_encoding(enc); start=0
                  while start<=s.bytesize
                    width=0
                    while width<=s.bytesize-start
                      n=s.byteslice(start,width).force_encoding(nenc)
                      begin;puts s.include?(n);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
                      width=width+1
                    end
                    start=start+1
                  end
                end
              end
            end
            s="";s << "aé😀z";puts s.include?("é😀"),s.include?("\x00"),s.include?("z\x00")
            s.clear;puts s.include?("a"),s.include?("");s << "new";puts s.include?("old"),s.include?("new")
            """;
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Exact CRuby 3.3.5 stdout; raw 3.3.5/3.4.11 diagnostics retained in r3m10 handoff.
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("2253b711206762d63ffde78c0f6f9750ce2d7ee120ff8effcee1522aa7c1a1e0", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CoercesExactlyOnceBeforeSearchingAndUsesOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class IncludeNeedle
             def initialize(value,replacement,tag);@value=value;@replacement=replacement;@tag=tag;end
             def to_str
              $calls=$calls+1;puts "to_str"
              $s.replace(@replacement).force_encoding(@tag)
              $needle.replace(@value).force_encoding(@tag)
              $needle
             end
             private :to_str
             def to_s;raise "to_s called";end
            end
            $calls=0;$s="ab";$needle="before"
            puts $s.include?(IncludeNeedle.new("é","aéz","UTF-8")),$s,$needle,$calls
            puts $s.include?(IncludeNeedle.new("long","a","UTF-8")),$s,$needle,$calls
            puts $s.include?(IncludeNeedle.new("\xFF","\xFF","BINARY")),$s.encoding.name,$calls
            puts $s.include?(IncludeNeedle.new("\xFF","\xFF","UTF-8")),$s.encoding.name,$calls
            class IncludeSelf
             def to_str;$s.replace("new");$s;end
            end
            puts $s.include?(IncludeSelf.new),$s
            class IncludeBad
             def to_str;$s.replace("effects");nil;end
            end
            begin;$s.include?(IncludeBad.new);rescue TypeError=>e;puts e.class,e.message,$s;end
            class IncludeRaises
             def to_str;$s.clear;raise "conversion failed";end
            end
            begin;$s.include?(IncludeRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            class IncludeWrong
             def to_str;1;end
            end
            class IncludeStringOnly
             def to_s;"a";end
            end
            [nil,true,false,1,1.5,:a,[],{},Object.new,IncludeStringOnly.new,IncludeWrong.new].each do |n|
             begin;"abc".include?(n);rescue TypeError=>e;puts e.class,e.message;end
            end
            begin;"abc".include?;rescue ArgumentError=>e;puts e.message;end
            begin;"abc".include?(IncludeRaises.new,IncludeRaises.new);rescue ArgumentError=>e;puts e.message;end
            begin;"abc".include?(key:"a");rescue TypeError=>e;puts e.message;end
            begin;"é".include?("\xFFlong".b);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            begin;"\xFF".force_encoding("US-ASCII").include?("éé");rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            s="é";n="é"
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
             def start_with?(*args);raise "start_with? called";end
             def end_with?(*args);raise "end_with? called";end
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
            end
            puts s.include?(n) {raise "block called"}
            def include_argument;puts "evaluated";"a";end
            puts "abc".include?(include_argument)
            class << s
             def include?(*args);"singleton";end
            end
            puts s.include?(nil)
            class String;def include?(*args);"class override";end;end
            puts "abc".include?(nil),s.include?(nil)
            class String;private :include?;end
            begin;"abc".include?("a");rescue NoMethodError;puts "private";end
            """;
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Exact CRuby 3.3.5 stdout; raw 3.3.5/3.4.11 diagnostics retained in r3m10 handoff.
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("08133642bef00d8c879f1288ac5e4518bf131a9f0e935abe2af0132b740f681f", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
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
        Run("class IncludeSubclass < String;end;$subclass=IncludeSubclass;$seed='x'");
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
            Run("puts $s.include?($needle),$s.include?(''),$before==[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect],$saved.bytes==$s.bytes,$ncache==[$needle.length,$needle.inspect]");
            Assert.Equal((bytes.Length == 0 ? "false" : "true") + "\ntrue\ntrue\ntrue\ntrue\n", output.ToString());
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
        Run("puts $s.include?($needle),$s.include?('c'),$s.include?(\"\\xFF\"),$cache==[$s.length,$s.inspect,$needle.length,$needle.inspect]");
        Assert.Equal("true\ntrue\nfalse\ntrue\n", output.ToString());
        for (var i = 0; i < originals.Length; i++)
        {
            Assert.Equal(fieldValues[i], fields.Select(field => field.GetValue(originals[i])).ToArray());
            Assert.Equal(copies[i], buffers[i]);
            Assert.True((bool)backingField.GetValue(originals[i])!.GetType().GetProperty("CanMutate")!.GetValue(backingField.GetValue(originals[i]))!);
        }
        output.GetStringBuilder().Clear();
        Run("$saved=$s.b;$hash={$s=>7};puts $s.include?('bc'),$hash['abc'];$s.setbyte(0,65);puts $saved,$hash['abc'],$s.include?('abc'),$s.include?('Abc');$s.clear;puts $s.include?('abc'),$s.include?('')");
        Assert.Equal("true\n7\nabc\n7\nfalse\ntrue\nfalse\ntrue\n", output.ToString());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
