using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringRpartitionTests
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
                 a,b,c=s.rpartition(n) {raise "block called"}
                 [a,b,c].each do |v|;puts v.bytes,v.encoding.name,v.class;end
                 puts s.bytes,n.bytes
                rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
               end
              end
             end
            end
            """;
        AssertOracle(source, "12ae05ca29080525e3ccda0a45a6928c78876b1a9f4ebcd1640a89f07339d187", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreservesCoercionEffectsErrorsAndOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class RpartitionNeedle
             def initialize(after,needle,tag);@after=after;@needle=needle;@tag=tag;end
             def to_str
              $calls=$calls+1;puts "to_str"
              $s.replace(@after).force_encoding(@tag);$n.replace(@needle).force_encoding(@tag);$n
             end
             private :to_str
             def to_s;raise "to_s called";end
            end
            $calls=0;$n="n"
            [["abf","f","UTF-8"],["a","","UTF-8"],["éab","é","UTF-8"],["\xFFa","a","UTF-8"],["\xFFa","\xFF","UTF-8"],["\xFFa","\xFF","BINARY"]].each do |args|
             after,needle,tag=args;$s="old"
             a,b,c=$s.rpartition(RpartitionNeedle.new(after,needle,tag));puts a.inspect,b.inspect,c.inspect,$s.inspect,$n.inspect,$calls
             b.replace("changed");puts $n.inspect
            end
            class RpartitionSelf
             def to_str;$s.replace("new");$s;end
            end
            $s="old";a,b,c=$s.rpartition(RpartitionSelf.new);puts a.inspect,b.inspect,c.inspect;b.clear;puts $s.inspect
            class RpartitionBinary
             def to_str;$s.replace("é");"\xFFlong".b;end
            end
            $s="abc";begin;$s.rpartition(RpartitionBinary.new);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            class RpartitionBad
             def to_str;puts "bad needle";1;end
            end
            class RpartitionMissing
             def to_s;"a";end
            end
            class RpartitionRaises
             def to_str;$s.clear;raise "needle raised";end
            end
            [nil,true,false,1,1.5,:a,[],{},Object.new,RpartitionMissing.new,RpartitionBad.new].each do |n|
             begin;"abc".rpartition(n);rescue TypeError=>e;puts e.class,e.message;end
            end
            $s="abc";begin;$s.rpartition(RpartitionRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            begin;"abc".rpartition;rescue ArgumentError=>e;puts e.message;end
            begin;"abc".rpartition(RpartitionBad.new,RpartitionBad.new);rescue ArgumentError=>e;puts e.message;end
            begin;"abc".rpartition(key:"a");rescue TypeError=>e;puts e.message;end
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
             def partition(*args);raise "partition called";end
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
            end
            a,b,c=s.rpartition(n) {raise "block called"};puts a.inspect,b.inspect,c.inspect
            def rpartition_argument;puts "evaluated";"a";end
            a,b,c="abc".rpartition(rpartition_argument);puts a.inspect,b.inspect,c.inspect
            class << s
             def rpartition(*args);"singleton";end
            end
            puts s.rpartition(nil)
            class String;def rpartition(*args);"class override";end;end
            puts "abc".rpartition(nil),s.rpartition(nil)
            class String;private :rpartition;end
            begin;"abc".rpartition("a");rescue NoMethodError;puts "private";end
            """;
        AssertOracle(source, "d71af77f1db6a366b09e7ee67cd8debf513cbd0766edbf06f7d96ebdc078a812", json, optimize, 1);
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
        Run("class RpartitionSubclass < String;end;$subclass=RpartitionSubclass;$seed='x';$base=String");
        var type = Reference(globals["$seed"]!).GetType();
        var tagProperty = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tagProperty.PropertyType, typeof(byte[])], null)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var classProperty = type.GetProperty("Class")!;
        var metadata = typeof(RubyObject).GetField("instanceVariables", BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var encoding in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[] { 0xc3, 0xa9, 120 }, new byte[] { 0xff, 120 }, new byte[] { 0xe1, 0x80, 120 } })
        {
            Run("$seed=''.force_encoding('" + encoding + "')");
            var tag = tagProperty.GetValue(Reference(globals["$seed"]!))!;
            var source = constructor.Invoke([Reference(globals["$subclass"]!), tag, bytes]);
            var needle = constructor.Invoke([Reference(globals["$subclass"]!), tag, new byte[] { 120 }]);
            globals["$s"] = wrap.Invoke(null, [source]);
            globals["$needle"] = wrap.Invoke(null, [needle]);
            Run("class << $s;def mark;@marker=1;end;end;class << $needle;def mark;@marker=2;end;end;$s.mark;$needle.mark;$saved=$s.b;$before=[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect];$needle.valid_encoding?;$ncache=[$needle.length,$needle.inspect]");
            frozen.SetValue(source, true);frozen.SetValue(needle, true);
            var sourceBefore = fields.Select(field => field.GetValue(source)).ToArray();
            var needleBefore = fields.Select(field => field.GetValue(needle)).ToArray();
            Run("a,b,c=$s.rpartition($needle);$a=a;$b=b;$c=c;puts $before==[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect],$ncache==[$needle.length,$needle.inspect],$saved.bytes==$s.bytes");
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
                Assert.Null(metadata.GetValue(part));
            }
            Assert.NotSame(Reference(globals["$a"]!), Reference(globals["$c"]!));
            Assert.NotNull(metadata.GetValue(source));Assert.NotNull(metadata.GetValue(needle));
            if (bytes.Length != 0) Assert.Same(needle, Reference(globals["$b"]!));
            else
            {
                Assert.NotSame(needle, Reference(globals["$b"]!));
                Assert.NotSame(Reference(globals["$a"]!), Reference(globals["$b"]!));
                Assert.Same(tag, tagProperty.GetValue(Reference(globals["$b"]!)));
                Assert.False((bool)frozen.GetValue(Reference(globals["$b"]!))!);
                Assert.Null(metadata.GetValue(Reference(globals["$b"]!)));
                Assert.NotSame(Reference(globals["$b"]!), Reference(globals["$c"]!));
                Assert.Same(Reference(globals["$base"]!), classProperty.GetValue(Reference(globals["$b"]!)));
            }
            var backing = backingField.GetValue(source)!;
            Assert.Same(bytes, backing.GetType().GetProperty("Bytes")!.GetValue(backing));
            Run("$a << 'A';$c << 'C';puts $before==[$s.bytes,$s.encoding.name,$s.length,$s.valid_encoding?,$s.inspect]");
            Assert.EndsWith("true\n",output.ToString());
            output.GetStringBuilder().Clear();
        }
        Run("$s='é';$needle=''.b");
        frozen.SetValue(Reference(globals["$needle"]!),true);
        Run("a,b,c=$s.rpartition($needle);$a=a;$b=b;$c=c;puts a.encoding.name,b.encoding.name,c.encoding.name,a.inspect,c.inspect");
        Assert.Equal("UTF-8\nASCII-8BIT\nUTF-8\n\"é\"\n\"\"\n",output.ToString());
        Assert.Same(Reference(globals["$needle"]!),Reference(globals["$b"]!));
        output.GetStringBuilder().Clear();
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
        Run("a,b,c=$s.rpartition($needle);puts a.inspect,b.inspect,c.inspect;a,b,c=$s.rpartition('');$a=a;$b=b;$c=c;puts $a.inspect,$b.inspect,$c.inspect;puts $cache==[$s.length,$s.inspect,$needle.length,$needle.inspect]");
        Assert.Equal("\"a\"\n\"b\"\n\"c\"\n\"abc\"\n\"\"\n\"\"\ntrue\n", output.ToString());
        for (var i = 0; i < originals.Length; i++)
        {
            Assert.Equal(fieldValues[i], fields.Select(field => field.GetValue(originals[i])).ToArray());
            Assert.Equal(copies[i], buffers[i]);
            Assert.True((bool)backingField.GetValue(originals[i])!.GetType().GetProperty("CanMutate")!.GetValue(backingField.GetValue(originals[i]))!);
        }
        output.GetStringBuilder().Clear();
        Run("$saved=$s.b;$hash={$s=>7};a,b,c=$s.rpartition($needle);$a=a;$b=b;$c=c;$s.setbyte(0,65);$needle.replace('N');puts $a,$b,$c,$saved,$hash['abc'];$s.clear;puts $a,$c");
        Assert.Equal("a\nN\nc\nabc\n7\na\nc\n",output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UsesLiveReverseSearchAfterConversionFollowingCruby34(bool json, bool optimize)
    {
        const string source = """
            class RpartitionGrowth
             def initialize(after,needle,tag);@after=after;@needle=needle;@tag=tag;end
             def to_str;$s.replace(@after).force_encoding(@tag);@needle.b.force_encoding(@tag);end
            end
            [["","éxé","é","UTF-8"],["a","xax","x","UTF-8"],["a","abcdefz","z","UTF-8"],["a","abcdefz","q","UTF-8"],["a","abcdefz","","UTF-8"],["abcdef","a","a","UTF-8"],["abcdef","a","","UTF-8"],["a","éxé","é","UTF-8"],["a","\xFFx\xFF","\xFF","BINARY"]].each do |args|
             before,after,needle,tag=args;$s=before
             a,b,c=$s.rpartition(RpartitionGrowth.new(after,needle,tag));[a,b,c].each do |v|;puts v.inspect,v.encoding.name;end
            end
            """;
        AssertOracle(source, "ac6631cc0513fdca1d191694c10234649c6e5bf07af3b62314d3c25d1d3a6fa8", json, optimize, 2);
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
