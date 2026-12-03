using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringCompareTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeByteAndEncodingOrdering(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "BINARY"].each do |a|
              ["UTF-8", "US-ASCII", "BINARY"].each do |b|
                ["", "a", "A", "\x00", "é", "水", "😀", "\x80", "\xFF", "\xC3", "\xED\xA0\x80", "ab", "ab\x00"].each do |x|
                  ["", "a", "A", "\x00", "é", "水", "😀", "\x80", "\xFF", "\xC3", "\xED\xA0\x80", "ab", "ab\x00"].each do |y|
                    left=x.b.force_encoding(a);right=y.b.force_encoding(b)
                    saved=left.b;h={left=>7}
                    puts left<=>right,left.<=>(right){raise 'block'},left.bytes==saved.bytes,h[left]
                  end
                end
              end
            end
            s='a'.tr('^x','é')
            ["UTF-8", "US-ASCII", "BINARY"].each do |enc|
              t=s.b.force_encoding(enc)
              puts s<=>t,t<=>s,s.ascii_only?,t.ascii_only?
            end
            s='x';s.upcase!;s.slice!(0,1)
            t=''.b
            puts s<=>t,s.valid_encoding?,s.ascii_only?,t.valid_encoding?,t.ascii_only?
            """;
        AssertOracle(source, "a8f87ba097059022a6cd2f56eece6fe7a63ba1e14272c55b1c4d57c222df0964", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeConversionsInverseCallbacksAndErrors(bool json, bool optimize)
    {
        const string source = """
            def display(x)
              if x==nil;puts 'nil';else;puts x;end
            end
            class ComparisonArg
              def initialize(value);@value=value;end
              def to_str;puts 'to_str';$left.replace('b');@value;end
              private :to_str
              def <=>(other);puts 'inverse',other;42;end
              private :<=>
            end
            $left='a'
            display($left<=>ComparisonArg.new('b'))
            display($left<=>ComparisonArg.new(nil))
            begin;$left<=>ComparisonArg.new(7);rescue TypeError=>e;puts e.message;end
            display('x'<=>Object.new)
            display('x'<=>nil)
            display('x'<=>1)
            class EqualityArg
              def ==(other);puts 'equality',other;true;end
            end
            display('x'<=>EqualityArg.new)
            class FalseEqualityArg
              def ==(other);puts 'false equality';false;end
            end
            class RaisingEqualityArg
              def ==(other);raise 'equality error';end
            end
            display('x'<=>FalseEqualityArg.new)
            begin;'x'<=>RaisingEqualityArg.new;rescue RuntimeError=>e;puts e.message;end
            class ComparisonResult
              def initialize(a,b);@a=a;@b=b;end
              def >(n);puts 'greater',n;@a;end
              def <(n);puts 'less',n;@b;end
              private :>
              private :<
            end
            class InverseArg
              def initialize(value);@value=value;end
              def <=>(other);puts 'inverse';@value;end
              private :<=>
            end
            [nil,0,2,-9,99999999999999999999999999999,-99999999999999999999999999999,0.5,-0.5,0.0,ComparisonResult.new(true,true),ComparisonResult.new(false,true),ComparisonResult.new(nil,false),ComparisonResult.new(0,false)].each do |result|
              display('x'<=>InverseArg.new(result))
            end
            begin;'x'<=>InverseArg.new(false);rescue NoMethodError;puts 'missing greater';end
            class RecursiveArg
              def <=>(other);puts 'recursive';other<=>self;end
            end
            display('x'<=>RecursiveArg.new)
            class MutatingResult
              def >(n);puts 'greater mutates';$left.replace('tail');false;end
              def <(n);puts 'less mutates';$left.clear;true;end
            end
            $left='old';display($left<=>InverseArg.new(MutatingResult.new));puts $left.empty?
            class RaisingArg
              def to_str;raise 'convert error';end
              def <=>(other);raise 'inverse called';end
            end
            begin;'x'<=>RaisingArg.new;rescue RuntimeError=>e;puts e.message;end
            """;
        AssertOracle(source, "928786698bb4b1f796b923981f359def7b353a916f6fd99a623cccfc4f914a2a", json, optimize, 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UsesOrdinaryLookupAndNativeHelperBypass(bool json, bool optimize)
    {
        const string source = """
            def argument(s);puts 'argument';s.replace('z');'a';end
            s='a'
            begin;s.<=>;rescue ArgumentError=>e;puts e.message;end
            begin;s.<=>(argument(s),argument(s));rescue ArgumentError=>e;puts e.message;end
            puts s
            puts s.<=>(value: 1)==nil
            class << s
              def length;raise 'length';end
              def size;raise 'size';end
              def bytesize;raise 'bytesize';end
              def bytes;raise 'bytes';end
              def encoding;raise 'encoding';end
              def ascii_only?;raise 'ascii';end
              def valid_encoding?;raise 'valid';end
              def to_str;raise 'to_str';end
              def to_s;raise 'to_s';end
              def ==(other);raise 'equality';end
              def casecmp(other);raise 'casecmp';end
            end
            puts s<=>s,s<=>'z',s.<=>("\xFF".b){raise 'block'}
            class String
              def <=>(other);puts 'class override';7;end
            end
            puts s<=>'z'
            class << s
              def <=>(other);puts 'singleton override';9;end
            end
            puts s<=>'z'
            class String
              private :<=>
            end
            begin;'x'<=>'y';rescue NoMethodError;puts 'private';end
            puts s<=>'z'
            """;
        AssertOracle(source, "9a31bc122f30e6c2b139b7b13a50f69c7dafa97e24d6fb60b4957794507f37e5", json, optimize, 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreservesNativeGeneratedAndSavedCoderanges(bool json, bool optimize)
    {
        const string source = """
            s='a'.tr('^x','é')
            t=s.b
            puts s<=>t,t<=>s,s.ascii_only?,s.valid_encoding?,t.ascii_only?,t.valid_encoding?
            s='b'.tr('a-b',"\uD7FF-\uE002")
            t=s.b
            puts s.bytes,s<=>t,t<=>s,s.ascii_only?,s.valid_encoding?,t.valid_encoding?
            s='aéb';s.slice!(1,1);t=s.b
            puts s<=>t,t<=>s,s.ascii_only?,t.ascii_only?,s.valid_encoding?,t.valid_encoding?
            # A byte mismatch must skip cross-tag coderange observation entirely.
            s='a'.tr('^x','é');t='x'.b
            puts s<=>t,t<=>s,s.ascii_only?,s.valid_encoding?
            """;
        AssertOracle(source, "3a404eb3378ba912f4c3280684dcfa17af4bc122c56f5ce4e54742fb27efc31b", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void KeepsBuiltinInverseDefaultsIndependentFromEquality(bool json, bool optimize)
    {
        const string source = """
            class Integer
              def ==(other);raise 'integer equality called';end
            end
            class Float
              def ==(other);raise 'float equality called';end
            end
            class Array
              def ==(other);raise 'array equality called';end
            end
            class Symbol
              def ==(other);raise 'symbol equality called';end
            end
            class Module
              def ==(other);raise 'module equality called';end
            end
            puts ('x'<=>1)==nil,('x'<=>1.0)==nil,('x'<=>[])==nil,('x'<=>:x)==nil,('x'<=>String)==nil
            
            """;
        AssertOracle(source, "8d7664d3d1b2f334e2730a879a8abac018d4b3b4ea4c07b4363bef33452e7ec2", json, optimize, 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesColdSelfFrozenBorrowedSubclassCachesAndLogicalCapacity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class CompareSubclass < String;end;$subclass=CompareSubclass;$seed='';$s='é'");
        var type = Reference(globals["$s"]!).GetType();
        var encoding = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.PropertyType, typeof(byte[])], null)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var backingField = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var cold = Reference(globals["$s"]!);
        Assert.Null(backingField.GetValue(cold));
        var coldBefore = fields.Select(field => field.GetValue(cold)).ToArray();
        Run("puts $s<=>$s");
        Assert.Equal("0\n", output.ToString());
        Assert.Equal(coldBefore, fields.Select(field => field.GetValue(cold)).ToArray());
        output.GetStringBuilder().Clear();
        foreach (var tag in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[] { 0x80 }, new byte[] { 0xff }, new byte[] { 0xc3, 0xa9, 65 }, new byte[] { 0 } })
        {
            Run("$seed=''.force_encoding('" + tag + "')");
            var borrowed = bytes.ToArray();
            var value = constructor.Invoke([Reference(globals["$subclass"]!), encoding.GetValue(Reference(globals["$seed"]!)), borrowed]);
            globals["$s"] = wrap.Invoke(null, [value]);
            Run("$saved=$s.b;$n=$s.b.force_encoding('" + tag + "');$s.length;$s.inspect;$s.valid_encoding?;$s.ascii_only?;$n.length;$n.inspect;$n.valid_encoding?;$n.ascii_only?;class << $s;def metadata;7;end;end");
            var other = Reference(globals["$n"]!);
            frozen.SetValue(value, true);
            frozen.SetValue(other, true);
            var originals = new[] { value, other };
            var states = originals.Select(text => fields.Select(field => field.GetValue(text)).ToArray()).ToArray();
            Run("puts $s<=>$n,$n<=>$s,$s<=>$s,$s.metadata,$s.class,$saved.bytes==$s.bytes");
            Assert.Equal("0\n0\n0\n7\nCompareSubclass\ntrue\n", output.ToString());
            for (var i = 0; i < originals.Length; i++)
                Assert.Equal(states[i], fields.Select(field => field.GetValue(originals[i])).ToArray());
            var backing = backingField.GetValue(value)!;
            Assert.Same(borrowed, backing.GetType().GetProperty("Bytes")!.GetValue(backing));
            Assert.Equal(bytes, borrowed);
            output.GetStringBuilder().Clear();
        }
        Run("$s='';$s << 'abc';$n='abc';$s.length;$s.inspect;$s.valid_encoding?;$s.ascii_only?");
        var owned = Reference(globals["$s"]!);
        var ownedBacking = backingField.GetValue(owned)!;
        var buffer = (byte[])ownedBacking.GetType().GetProperty("Bytes")!.GetValue(ownedBacking)!;
        var count = (int)ownedBacking.GetType().GetProperty("Count")!.GetValue(ownedBacking)!;
        Assert.True(buffer.Length > count);
        buffer.AsSpan(count).Fill(0xff);
        var before = fields.Select(field => field.GetValue(owned)).ToArray();
        var savedBuffer = buffer.ToArray();
        Run("""puts $s<=>$n,$s<=>'abcd',$s<=>"abc\xFF",$s<=>'abb'""");
        Assert.Equal("0\n-1\n-1\n1\n", output.ToString());
        Assert.Equal(before, fields.Select(field => field.GetValue(owned)).ToArray());
        Assert.Equal(savedBuffer, buffer);
        Assert.True((bool)ownedBacking.GetType().GetProperty("CanMutate")!.GetValue(ownedBacking)!);
        output.GetStringBuilder().Clear();
        Run("$saved=$s.b;$hash={$s=>7};puts $s<=>$n;$s.setbyte(0,90);puts $saved,$hash['abc'],$s<=>$n");
        Assert.Equal("0\nabc\n7\n-1\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SupportsNativeNumericArrayAndRecursionProtocolFallbacks(bool json, bool optimize)
    {
        const string source = """
            s='a'
            class << s
             def coerce(x);puts 'coerce';[1,2];end
            end
            puts s <=> 1
            puts s <=> 1.5
            s='x'
            class << s
             def coerce(x);puts 'nil coerce';nil;end
             private :coerce
            end
            puts (s <=> 1) == nil
            s='x'
            class << s
             def coerce(x);puts 'bad coerce';[1];end
            end
            begin;puts s <=> 1;rescue=>e;puts e.class.name,e.message;end
            class NativePair
             def <=>(x);puts 'pair comparison';-12;end
             private :<=>
            end
            s='x'
            class << s
             def coerce(x);puts 'private pair';[NativePair.new,nil];end
             private :coerce
            end
            puts s <=> 1
            
            s='a'
            class << s
             def to_ary;puts 'to_ary';[];end
             private :to_ary
            end
            puts s <=> []
            puts s <=> [1]
            class EntryCmp
             def <=>(x);puts 'entry compare';-8;end
             private :<=>
            end
            s='a'
            class << s
             def to_ary;puts 'entries';[nil];end
            end
            puts s <=> [EntryCmp.new]
            s='a'
            class << s
             def to_ary;puts 'nil array';nil;end
            end
            puts (s <=> []) == nil
            s='a'
            class << s
             def to_ary;puts 'bad array';7;end
            end
            begin;puts s <=> [];rescue=>e;puts e.class.name,e.message;end
            
            # Guard is receiver-only and expires before comparison-result callbacks.
            class SimpleInverse
              def <=>(other);puts 'simple inverse';3;end
            end
            class NestedInverse
              def <=>(other);puts 'nested inverse';other<=>SimpleInverse.new;end
            end
            puts ('x'<=>NestedInverse.new)==nil
            class ReentrantResult
              def >(zero);puts 'greater reentry';puts $receiver<=>SimpleInverse.new;false;end
              def <(zero);puts 'less reentry';puts $receiver<=>SimpleInverse.new;true;end
            end
            class ReentrantInverse
              def <=>(other);ReentrantResult.new;end
            end
            $receiver='x';puts $receiver<=>ReentrantInverse.new
            class RaisingInverse
              def <=>(other);raise 'inverse error';end
            end
            begin;$receiver<=>RaisingInverse.new;rescue RuntimeError=>e;puts e.message;end
            puts $receiver<=>SimpleInverse.new
            # Exact integer/float comparisons after coercion, including beyond 53 bits.
            s='numeric'
            class << s
              def coerce(x);$pair;end
              private :coerce
            end
            [[9007199254740993,9007199254740992.0],[-9007199254740993,-9007199254740992.0],[1,1.5],[-1,-1.5],[0,0.0],[1.0/0,1],[0.0/0,1],[1,0.0/0]].each do |pair|
              $pair=pair
              result=s<=>1
              if result==nil;puts 'nil';else;puts result;end
            end
            """;
        AssertOracle(source, "d80145a38b92b60ae489f9d991e289ced13f39451235b3017a56e80f531715eb", json, optimize, 1);
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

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
