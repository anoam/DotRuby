using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashToHTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        foreach (var item in cases)
            yield return [item.Name, item.Source, item.Expected, false, json, optimize, exits];
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool retained, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });

        Run(runtime, source, json);
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
    private static void Run(RubyInterpreter runtime, string source, bool json)
    { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
    private static readonly (string Name, string Source, string Expected)[] cases =
    [
        ("pair_capture", """
$pair=nil;$q='same';$h={a:11,b:22};7.times{|i|$h[i]=i}
class << $q;def eql?(v);$pair[1]=999;super;end;private :eql?;end
r=$h.to_h{|k,v|$pair=[k==:b ? $q : (k==:a ? 'same' : k),v];$pair};puts r.keys,r.values
""", "424463eef4eaaa49db13cdf6e157f3c039ef3c12bdab8c60ddf1071bb0008c42"),
        ("basic", """
h={a:1,b:2,c:3};r=h.to_h;r[:a]=17;puts h[:a],r.class
class << h;def marker;23;end;end;puts h.to_h.marker
r=h.to_h{|k,v|[v,k]};puts r.keys,r.values,h.keys,h.values,r.default,r.default_proc,r.compare_by_identity?
r=h.to_h{|k,v|['same',v]};puts r.keys,r.values
empty={};r=empty.to_h{raise 'empty'};puts r.class
h.to_h{|k|puts k;[k,19]};h.to_h{|k,v,extra|puts k,v,extra;[k,v]}
x=[];h={a:x,b:x};r=h.to_h{|k,v|[k,v]};r[:a]<<29;puts x,h[:b],r[:b]
h={a:nil,b:false,c:0};r=h.to_h{|k,v|[v,k]};puts r.keys,r.values
""", "484e0dfec96ef518e91a3f4aa4c06e02f82f471156305f11adcc2d1dec5ccf70"),
        ("metadata", """
class Child<Hash;def mark;@mark=[];end;def marker;@mark;end;end
h=Child.new([]);h.mark;h.marker<<17;h[:a]=7;class << h;def singleton_marker;23;end;end
r=h.to_h;puts r.class,r.default,r.default_proc,r.keys,r.values,h.class,h.marker,h.singleton_marker
r.default<<29;puts h.default
begin;puts r.marker;rescue NoMethodError;puts 'no subclass';end
begin;puts r.singleton_marker;rescue NoMethodError;puts 'no singleton';end
h=Child.new{|a,b|a[b]=[]};h[:a]=false;r=h.to_h;r[:missing]<<31;puts r[:missing],h[:missing],r.default_proc.class
r=h.to_h{|k,v|[k,v]};puts r.class,r.default,r.default_proc,r.compare_by_identity?
a='same';b='same';h=Child.new(41);h.compare_by_identity;h[a]=1;h[b]=2;r=h.to_h;puts r.length,r.compare_by_identity?,r.default,r[a],r[b]
r=h.to_h{|k,v|[k,v]};puts r.length,r.compare_by_identity?,r.default,r.keys,r.values
""", "1d756b99feda866b1a34f80665576edbb7538bb33da2a5e5811705d87213d68c"),
        ("conversion", """
class Pair;def initialize(x);@x=x;end;def to_ary;puts 'convert';@x;end;private :to_ary;end
h={a:1};r=h.to_h{|k,v|Pair.new([v,k])};puts r.keys,r.values
pair=[:x,17];class << pair;def to_ary;raise 'array conversion';end;def size;raise 'size';end;def length;raise 'length';end;def [](x);raise 'index';end;end
puts h.to_h{|k,v|pair}.keys,h.to_h{|k,v|pair}.values
[Object.new,nil,false,true,7,'str'].each{|x|begin;h.to_h{|k,v|x};rescue TypeError=>e;puts e.message;end}
[nil,false,7,'str',{}].each{|x|begin;h.to_h{|k,v|Pair.new(x)};rescue TypeError=>e;puts e.message;end}
[[],[1],[1,2,3]].each{|x|begin;h.to_h{|k,v|Pair.new(x)};rescue ArgumentError=>e;puts e.message;end}
class Pair;def to_ary;raise 'conversion failed';end;end
begin;h.to_h{|k,v|Pair.new(nil)};rescue RuntimeError=>e;puts e.message;end
""", "94250f172aa2389c8e82c9ed5362bae01f0f8fc18cb2dbfa443600fefa03708d"),
        ("guards", """
$h={a:1,b:2,c:3};r=$h.to_h{|k,v|if k==:a;$h[:a]=7;$h[:b]=19;$h.delete(:c);$h.default=23;end;[k,v]};puts r.keys,r.values,$h.keys,$h.values,$h.default
$h={a:1,b:2};r=$h.to_h{|k,v|$h.clear;[k,v]};puts r.keys,r.values,$h.length;$h[:after]=29;puts $h[:after]
$h={a:1,b:2};r=$h.to_h{|k,v|$h.replace($h);[k,v]};puts r.values
$h={a:1,b:2};r=$h.to_h{|k,v|if k==:a
begin;$h[:new]=7;rescue RuntimeError=>e;puts e.message;end
begin;$h.replace({z:9});rescue RuntimeError=>e;puts e.message;end
begin;$h.rehash;rescue RuntimeError=>e;puts e.message;end
begin;$h.compare_by_identity;rescue RuntimeError=>e;puts e.message;end
end;[k,v]};puts r.values;$h[:after]=31;puts $h[:after]
$h={a:1,b:2};$h.each{|pair|r=$h.to_h{|k,v|[k,v]};puts r.length};$h[:after]=37;puts $h[:after]
""", "ace8a8ab13c9d4594b58c853defdeb1db7c7f63f4e3598023efb1896fab74b5d"),
        ("conversion_mutation", """
class Pair
 def initialize(k,v);@k=k;@v=v;end
 def to_ary
  if @k==:a;$h[:a]=17;$h[:b]=23;$h.delete(:c);end
  [@k,@v]
 end
 private :to_ary
end
$h={a:1,b:2,c:3};r=$h.to_h{|k,v|Pair.new(k,v)};puts r.keys,r.values,$h.keys,$h.values
class Pair;def to_ary;$h.clear;[@k,@v];end;end
$h={a:1,b:2};r=$h.to_h{|k,v|Pair.new(k,v)};puts r.keys,r.values,$h.length;$h[:after]=29;puts $h[:after]
class Pair;def to_ary;$h[:new]=7;[@k,@v];end;end
$h={a:1};begin;$h.to_h{|k,v|Pair.new(k,v)};rescue RuntimeError=>e;puts e.message;end;$h[:after]=31;puts $h[:after]
class Pair;def to_ary;$h.delete(:b);$h.default=41;raise 'pair failure';end;end
$h={a:1,b:2};begin;$h.to_h{|k,v|Pair.new(k,v)};rescue RuntimeError=>e;puts e.message;end;puts $h.keys,$h.default;$h[:after]=43;puts $h[:after]
""", "59b64093a98c4aaa6091948b209aea8d25c1dfa22e8b411c9bb6b5950980eec1"),
        ("control", """
h={a:1,b:2};puts(h.to_h{|k,v|break 17});puts h.keys;h[:after]=19;puts h[:after]
h={a:1,b:2};r=h.to_h{|k,v|next [k,v+7]};puts r.values
n=0;h={a:1};r=h.to_h{|k,v|n=n+1;redo if n==1;[k,n]};puts r.values,n
$h={a:1,b:2};def outer;$h.to_h{|k,v|$h.delete(:b);return 23};end;puts outer,$h.keys;$h[:after]=29;puts $h[:after]
$h={a:1,b:2};begin;$h.to_h{|k,v|$h.delete(:b);raise 'block failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;$h[:after]=31;puts $h.keys
""", "65b78abe54a747996624301e0ba89d46ead65eb6647ae7d525a2cb92764a30a7"),
        ("strings", """
key='abc';h={a:1,b:2};r=h.to_h{|k,v|[key,v]};key<<'x';puts r.keys,r.values,r['abc'],r[key]
h={}.compare_by_identity;a='same';b='same';h[a]=1;h[b]=2;r=h.to_h{|k,v|[k,v]};puts r.keys,r.values,r.compare_by_identity?;a<<'!';puts r.keys,h.keys
key="a\xFFb";key.slice!(-2);r=h.to_h{|k,v|[key,v]};puts r.keys,r.values,r['ab'],r['ab'.b]
class String;def hash;raise 'hash';end;def eql?(v);raise 'base eql';end;end
r={a:1,b:2}.to_h{|k,v|['same',v]};puts r.keys,r.values
""", "385be45c01f7dc5e187855d81d9849e43e2d43eff8d26da9bcc1205b35340473"),
        ("eql_mutation", """
$q='same';$h={a:1,b:2,c:3};6.times{|i|$h[i]=i}
class << $q;def eql?(v);$h[:b]=17;$h[:c]=23;$h.delete(0);super;end;private :eql?;end
r=$h.to_h{|k,v|[k==:b ? $q : (k==:a ? 'same' : k),v]};puts r.keys,r.values,$h.keys,$h.values
class << $q;def eql?(v);$h.clear;super;end;end
$h={a:1,b:2,c:3};6.times{|i|$h[i]=i};r=$h.to_h{|k,v|[k==:b ? $q : (k==:a ? 'same' : k),v]};puts r.keys,r.values,$h.length;$h[:after]=29;puts $h[:after]
class << $q;def eql?(v);$h.delete(:c);raise 'eql failure';end;end
$h={a:1,b:2,c:3};6.times{|i|$h[i]=i};begin;$h.to_h{|k,v|[k==:b ? $q : (k==:a ? 'same' : k),v]};rescue RuntimeError=>e;puts e.message;end;puts $h.keys;$h[:after]=31;puts $h[:after]
""", "fccd7775a96ea78652c1e812fe5bbd84f0ad0efe19682028866f66390d6eefb9"),
        ("bypass", """
h=Hash.new{|a,b|raise 'default proc'};h[:a]=7;h[:b]=11
class << h
 def each;raise 'each';end
 def each_pair;raise 'each_pair';end
 def keys;raise 'keys';end
 def values;raise 'values';end
 def [](k);raise 'get';end
 def default(k=nil);raise 'default';end
 def size;raise 'size';end
 def length;raise 'length';end
 def dup;raise 'dup';end
 def initialize_copy(x);raise 'copy';end
 def to_a;raise 'to_a';end
 def to_hash;raise 'to_hash';end
end
class Hash;def initialize;raise 'initialize';end;def []=(k,v);raise 'set';end;end
r=h.to_h{|k,v|[k,v]};puts r.keys,r.values,r.default_proc
class Child<Hash;end
""", "e09da9a11292c1f497e08bc64e05743c121b27418174b056d6fc780fd0b9fffd"),
        ("dispatch", """
h={a:7};begin;h.to_h(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.to_h(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.to_h(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.to_h(**{}).keys
module Wrap;def to_h;puts 'wrap';super;end;end;class Child<Hash;prepend Wrap;def with_block;to_h{|k,v|[v,k]};end;end
h=Child.new;h[:a]=17;puts h.to_h.keys,h.with_block.keys
class Child;private :to_h;def hidden;to_h;end;end;puts h.hidden.keys
begin;h.to_h;rescue NoMethodError;puts 'private';end
class << h;def to_h;23;end;end;puts h.to_h
""", "5512bdc0b9c00986d505edfca21d1d46370bf18e64f1f1d950713298cd027845")
    ];
    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static object Property(object value, string name) => value.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value)!;
    private static object? Field(object value, string name) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value);
    private static void InstallKeys(RubyInterpreter runtime, bool json)
    {
        Run(runtime, "class Key<String;def hash;raise 'hash';end;end;$class=Key;$seed='abc'", json);
        var globals = Globals(runtime); var seed = Reference(globals["$seed"]!); var type = seed.GetType();
        var encoding = Property(seed, "Encoding");
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        foreach (var name in new[] { "a", "b", "c" })
        {
            var key = constructor.Invoke([Reference(globals["$class"]!), encoding, Encoding.UTF8.GetBytes(name)]);
            globals["$" + name] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public,
                null, [typeof(RubyObject)], null)!.Invoke(null, [key]);
        }
    }
    [Theory][InlineData(false, false)][InlineData(false, true)][InlineData(true, false)][InlineData(true, true)]
    public void PreparedCallsObserveCurrentMethodAndPrivateVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:7}", json);
        using var prepared = runtime.PrepareBytecode("puts $h.to_h.class", useJson: json);
        prepared.Execute(); Run(runtime, "class Hash;def to_h;17;end;end", json); prepared.Execute();
        Run(runtime, "class Hash;private :to_h;end", json); Assert.Throws<RubyRaisedException>(() => prepared.Execute());
        Run(runtime, "class << $h;def to_h;[];end;end", json); prepared.Execute();
        Assert.Equal("Hash\nInteger\nArray\n", output.ToString());
    }
    private static object? PropertyOrNull(object value, string name) => value.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value);
    private static object[] LiveEntries(object hash) => ((IEnumerable)Field(hash, "entries")!).Cast<object>().Where(e => (bool)Property(e, "IsLive")).ToArray();
    [Theory][InlineData(false)][InlineData(true)]
    public void NoBlockRetainsBaseIdentityAndCopiesSubclassPayloadDefaultsWithoutMetadata(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null); InstallKeys(runtime, json);
        foreach (var subclass in new[] { false, true })
        foreach (var identity in new[] { false, true })
        foreach (var retained in new[] { false, true })
        foreach (var proc in new[] { false, true })
        foreach (var empty in new[] { false, true })
        {
            Run(runtime, "class Child<Hash;def marker;@marker=[];end;end;$h="+(subclass ? "Child" : "Hash")+
                (proc ? ".new{|a,b|a[b]=[]}" : ".new([])")+";class << $h;def singleton_marker;17;end;def set_marker;@marker=[];end;end;$h.set_marker", json);
            if (retained) Run(runtime, "9.times{|i|$h[i]=i};$h.clear", json);
            if (identity) Run(runtime, "$h.compare_by_identity", json);
            if (!empty) Run(runtime, "$h[$a]=[];$h[$b]=[];$b.slice!(0);$b<<'a'", json);
            var source = Reference(Globals(runtime)["$h"]!);
            source.GetType().GetProperty("IsKeywordArguments")!.SetValue(source, true);
            Run(runtime, "$r=$h.to_h", json);
            var result = Reference(Globals(runtime)["$r"]!);
            Assert.Equal(!subclass, ReferenceEquals(source, result));
            Assert.Equal("Hash", ((RubyClass)Property(result, "Class")).Name);
            Assert.Equal(identity, Property(result, "ComparesByIdentity"));
            Assert.Equal(Field(source, "hasStAssociationLookup"), Field(result, "hasStAssociationLookup"));
            Assert.Equal(Property(source, "DefaultValue"), Property(result, "DefaultValue"));
            Assert.Equal(Property(source, "DefaultProc"), Property(result, "DefaultProc"));
            Assert.Equal(!subclass, Property(result, "IsKeywordArguments"));
            if (subclass)
            {
                Assert.Null(PropertyOrNull(result, "SingletonClass"));
                Assert.Null(typeof(RubyObject).GetField("instanceVariables", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(result));
                var before = LiveEntries(source);var after = LiveEntries(result);Assert.Equal(before.Length, after.Length);
                for (var i=0;i<before.Length;i++)
                {
                    Assert.NotSame(before[i], after[i]);
                    Assert.Equal(Property(before[i], "Key"), Property(after[i], "Key"));
                    Assert.Equal(Property(before[i], "Value"), Property(after[i], "Value"));
                    Assert.Equal(Property(before[i], "StringHash"), Property(after[i], "StringHash"));
                }
            }
            Assert.Equal(0, Field(source, "checkedIterationDepth"));
            Run(runtime, "$a='a';$b='b'", json); InstallKeys(runtime, json);
        }
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void BlockOutputPhaseUsesInitialLogicalCountAndStartsNormalWithoutMetadata(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        foreach (var identity in new[] { false, true })
        foreach (var retained in new[] { false, true })
        foreach (var size in new[] { 0, 1, 8, 9, 12 })
        foreach (var collapse in new[] { false, true })
        {
            Run(runtime, "class Child<Hash;def mark;@mark=[];end;end;$h=Child.new{|a,b|raise 'default'};$h.mark;class << $h;def marker;17;end;end", json);
            if (retained) Run(runtime, "9.times{|i|$h[i]=i};$h.clear", json);
            if (identity) Run(runtime, "$h.compare_by_identity", json);
            Run(runtime, size+".times{|i|$h[i]=i};$r=$h.to_h{|k,v|["+(collapse ? "'same'" : "k")+",v]}", json);
            var source = Reference(Globals(runtime)["$h"]!);var result=Reference(Globals(runtime)["$r"]!);
            Assert.NotSame(source,result);Assert.Equal("Hash",((RubyClass)Property(result,"Class")).Name);
            Assert.False((bool)Property(result,"ComparesByIdentity"));
            Assert.Equal(size>8,Field(result,"hasStAssociationLookup"));
            Assert.Equal(collapse && size>0?1:size,Property(result,"Count"));
            Assert.True((bool)Property(Property(result,"DefaultValue"),"IsUnset"));
            Assert.True((bool)Property(Property(result,"DefaultProc"),"IsUnset"));
            Assert.Null(PropertyOrNull(result,"SingletonClass"));
            Assert.Null(typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(result));
            Assert.False((bool)Property(result,"IsKeywordArguments"));
            Assert.Equal(0,Field(source,"checkedIterationDepth"));Assert.Equal(0,Field(source,"traversalDepth"));
        }
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void ConversionFailureReleasesGuardAndDeletedPayload(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime,"$h={a:[],b:[]};class Pair;def to_ary;$h.delete(:b);raise 'failed';end;private :to_ary;end",json);
        var source=Reference(Globals(runtime)["$h"]!);var dead=LiveEntries(source)[1];
        Assert.Throws<RubyRaisedException>(()=>Run(runtime,"$h.to_h{|k,v|Pair.new}",json));
        Assert.False((bool)Property(dead,"IsLive"));
        Assert.True((bool)Property(Property(dead,"Key"),"IsUnset"));Assert.True((bool)Property(Property(dead,"Value"),"IsUnset"));
        Assert.Equal(0,Field(source,"checkedIterationDepth"));Assert.Equal(0,Field(source,"traversalDepth"));
        Assert.Null(Field(source,"checkedInsertionError"));Run(runtime,"$h[:after]=17;$h.rehash",json);
    }
}
