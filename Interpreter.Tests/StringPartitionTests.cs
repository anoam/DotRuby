using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringPartitionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeByteTuplesAndEncodingRules(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8","US-ASCII","BINARY"].each do |enc|
             ["UTF-8","US-ASCII","BINARY"].each do |nenc|
              ["", "abcabc", "aaaaa", "ababa", "a\x00b", "aé😀éz", "e\u0301", "\xFFa", "\xC3", "\xE1\x80", "\xE1\x80a", "\xC3\xA9\x80a", "\xED\xA0\x80a", "\xF4\x90\x80\x80a", "\x80\x80a"].each do |raw|
               ["", "a", "aa", "aba", "bc", "abcabc", "aaaaa", "ababa", "z", "\x00", "é", "😀", "\u0301", "\xFF", "\xC3", "\xA9", "\xE1\x80", "\x80", "élonglong"].each do |nraw|
                s=raw.b.force_encoding(enc);n=nraw.b.force_encoding(nenc)
                begin
                 a,b,c=s.partition(n) {raise "block called"}
                 [a,b,c].each do |v|;puts v.bytes,v.encoding.name,v.class;end
                 puts s.bytes,n.bytes
                rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
               end
              end
             end
            end
            """;
        AssertOracle(source, "47a32c9189acf6e906d3ccf847a92f5e28b02e4e3a6dbd5a4367fc6dd2d3220c", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreservesCoercionEffectsErrorsAndOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class PartitionNeedle
             def initialize(after,needle,tag);@after=after;@needle=needle;@tag=tag;end
             def to_str
              $calls=$calls+1;puts "to_str"
              $s.replace(@after).force_encoding(@tag);$n.replace(@needle).force_encoding(@tag);$n
             end
             private :to_str
             def to_s;raise "to_s called";end
            end
            $calls=0;$n="n"
            [["abcdef","f","UTF-8"],["a","","UTF-8"],["éab","é","UTF-8"],["\xFFa","a","UTF-8"],["\xFFa","\xFF","UTF-8"],["\xFFa","\xFF","BINARY"]].each do |args|
             after,needle,tag=args;$s="old"
             a,b,c=$s.partition(PartitionNeedle.new(after,needle,tag));puts a.inspect,b.inspect,c.inspect,$s.inspect,$n.inspect,$calls
             b.replace("changed");puts $n.inspect
            end
            class PartitionSelf
             def to_str;$s.replace("new");$s;end
            end
            $s="old";a,b,c=$s.partition(PartitionSelf.new);puts a.inspect,b.inspect,c.inspect;b.clear;puts $s.inspect
            class PartitionBinary
             def to_str;$s.replace("é");"\xFFlong".b;end
            end
            $s="abc";begin;$s.partition(PartitionBinary.new);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            class PartitionBad
             def to_str;puts "bad needle";1;end
            end
            class PartitionMissing
             def to_s;"a";end
            end
            class PartitionRaises
             def to_str;$s.clear;raise "needle raised";end
            end
            [nil,true,false,1,1.5,:a,[],{},Object.new,PartitionMissing.new,PartitionBad.new].each do |n|
             begin;"abc".partition(n);rescue TypeError=>e;puts e.class,e.message;end
            end
            $s="abc";begin;$s.partition(PartitionRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            begin;"abc".partition;rescue ArgumentError=>e;puts e.message;end
            begin;"abc".partition(PartitionBad.new,PartitionBad.new);rescue ArgumentError=>e;puts e.message;end
            begin;"abc".partition(key:"a");rescue TypeError=>e;puts e.message;end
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
             def rindex(*args);raise "rindex called";end
             def include?(*args);raise "include? called";end
             def split(*args);raise "split called";end
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
            end
            a,b,c=s.partition(n) {raise "block called"};puts a.inspect,b.inspect,c.inspect
            def partition_argument;puts "evaluated";"a";end
            a,b,c="abc".partition(partition_argument);puts a.inspect,b.inspect,c.inspect
            class << s
             def partition(*args);"singleton";end
            end
            puts s.partition(nil)
            class String;def partition(*args);"class override";end;end
            puts "abc".partition(nil),s.partition(nil)
            class String;private :partition;end
            begin;"abc".partition("a");rescue NoMethodError;puts "private";end
            """;
        AssertOracle(source, "1e6401ab35ebed130f2e4cc671312f11f3e8299a5552d29bafd3616d79ea949a", json, optimize, 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesReadOnlyStorageAndReturnsFreshBasePartsWithExactSeparator(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class PartitionSubclass < String;end;$subclass=PartitionSubclass;$seed='x';$base=String");
        var type = Reference(globals["$seed"]!).GetType();
        var tagProperty = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tagProperty.PropertyType, typeof(byte[])], null)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var classProperty = type.GetProperty("Class")!;
        foreach (var encoding in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[] { 0xc3, 0xa9, 120 }, new byte[] { 0xff, 120 }, new byte[] { 0xe1, 0x80, 120 } })
        {
            Run("$seed=''.force_encoding('" + encoding + "')");
            var tag = tagProperty.GetValue(Reference(globals["$seed"]!))!;
            var source = constructor.Invoke([Reference(globals["$subclass"]!), tag, bytes]);
            var needle = constructor.Invoke([Reference(globals["$subclass"]!), tag, new byte[] { 120 }]);
            globals["$s"] = wrap.Invoke(null, [source]);
            globals["$needle"] = wrap.Invoke(null, [needle]);
            Run("$saved=$s.b;$before=[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect];$needle.valid_encoding?;$ncache=[$needle.length,$needle.inspect]");
            frozen.SetValue(source, true);frozen.SetValue(needle, true);
            var sourceBefore = fields.Select(field => field.GetValue(source)).ToArray();
            var needleBefore = fields.Select(field => field.GetValue(needle)).ToArray();
            Run("a,b,c=$s.partition($needle);$a=a;$b=b;$c=c;puts $before==[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect],$ncache==[$needle.length,$needle.inspect],$saved.bytes==$s.bytes");
            Assert.Equal("true\ntrue\ntrue\n", output.ToString());
            Assert.Equal(sourceBefore, fields.Select(field => field.GetValue(source)).ToArray());
            Assert.Equal(needleBefore, fields.Select(field => field.GetValue(needle)).ToArray());
            foreach (var name in new[] { "$a", "$c" })
            {
                var part = Reference(globals[name]!);
                Assert.NotSame(source, part);Assert.NotSame(needle, part);
                Assert.Same(Reference(globals["$base"]!), classProperty.GetValue(part));
                Assert.Same(tag, tagProperty.GetValue(part));
                Assert.False((bool)frozen.GetValue(part)!);
            }
            if (bytes.Length != 0) Assert.Same(needle, Reference(globals["$b"]!));
            else
            {
                Assert.NotSame(needle, Reference(globals["$b"]!));
                Assert.NotSame(Reference(globals["$b"]!), Reference(globals["$c"]!));
                Assert.Same(Reference(globals["$base"]!), classProperty.GetValue(Reference(globals["$b"]!)));
            }
            var backing = backingField.GetValue(source)!;
            Assert.Same(bytes, backing.GetType().GetProperty("Bytes")!.GetValue(backing));
            Run("$a << 'A';$c << 'C';puts $before==[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect]");
            Assert.EndsWith("true\n",output.ToString());
            output.GetStringBuilder().Clear();
        }
        Run("$s='';$s << 'abc';$needle='';$needle << 'b';$cache=[$s.length,$s.inspect,$needle.length,$needle.inspect]");
        var originals = new[] { "$s", "$needle" }.Select(name => Reference(globals[name]!)).ToArray();
        foreach (var text in originals)
        {
            var backing = backingField.GetValue(text)!;
            var buffer = (byte[])backing.GetType().GetProperty("Bytes")!.GetValue(backing)!;
            var count = (int)backing.GetType().GetProperty("Count")!.GetValue(backing)!;
            Assert.True(buffer.Length > count);buffer.AsSpan(count).Fill(0xff);
        }
        var fieldValues = originals.Select(text => fields.Select(field => field.GetValue(text)).ToArray()).ToArray();
        var buffers = originals.Select(text => (byte[])backingField.GetValue(text)!.GetType().GetProperty("Bytes")!.GetValue(backingField.GetValue(text))!).ToArray();
        var copies = buffers.Select(buffer => buffer.ToArray()).ToArray();
        Run("a,b,c=$s.partition($needle);puts a.inspect,b.inspect,c.inspect;a,b,c=$s.partition('');$a=a;$b=b;$c=c;puts $a.inspect,$b.inspect,$c.inspect;puts $cache==[$s.length,$s.inspect,$needle.length,$needle.inspect]");
        Assert.Equal("\"a\"\n\"b\"\n\"c\"\n\"\"\n\"\"\n\"abc\"\ntrue\n", output.ToString());
        for (var i = 0; i < originals.Length; i++)
        {
            Assert.Equal(fieldValues[i], fields.Select(field => field.GetValue(originals[i])).ToArray());
            Assert.Equal(copies[i], buffers[i]);
            Assert.True((bool)backingField.GetValue(originals[i])!.GetType().GetProperty("CanMutate")!.GetValue(backingField.GetValue(originals[i]))!);
        }
        output.GetStringBuilder().Clear();
        Run("$saved=$s.b;$hash={$s=>7};a,b,c=$s.partition($needle);$a=a;$b=b;$c=c;$s.setbyte(0,65);$needle.replace('N');puts $a,$b,$c,$saved,$hash['abc'];$s.clear;puts $a,$c");
        Assert.Equal("a\nN\nc\nabc\n7\na\nc\n",output.ToString());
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
