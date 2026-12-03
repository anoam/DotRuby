using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashFetchValuesTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        foreach (var item in cases)
            yield return [item.Name, item.Source, item.Expected, json, optimize, exits];
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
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
        ("basic", """
h={a:nil,b:false,c:7};r=h.fetch_values(:c,:a,:b,:c);puts r.class,r.length,r
empty={};a=empty.fetch_values;b=empty.fetch_values;a<<9;puts a.length,b.length
x=[];h={a:x,b:x};r=h.fetch_values(:a,:b,:a);r[0]<<17;puts x,h[:a],r[1],r[2]
h={nil=>23,false=>29,9223372036854775808=>31};puts h.fetch_values(false,nil,9223372036854775808)
q=[];h={};r=h.fetch_values(q,q){|key|key<<37;key};puts q,r[0],r[1]
""", "9cd036f03047f851c9fa0feb7cd0bf26d1236d60872ca299ec958bf8cf42c764"),
        ("keywords", """
h={};puts h.fetch_values(**{}).length,h.fetch_values.length
puts h.fetch_values(a:1){|k|k[:a]}
puts h.fetch_values(:a,**{}){|k|k}
class Convert;def to_int;raise 'int';end;def to_str;raise 'str';end;def to_hash;raise 'hash';end;end
puts h.fetch_values(Convert.new){17}
args=[:a,:b,:a];h={a:7};r=h.fetch_values(*args){|k|args.clear;19};puts r,args.length
""", "2a64a972ead8b414d9507648f2cec1777b985c67af6e3e320a381723cdcfd909"),
        ("bypass", """
h=Hash.new{|a,b|raise 'default proc'};h[:a]=nil;h[:b]=false
class << h
 def fetch(*a);raise 'fetch';end
 def [](*a);raise 'get';end
 def values_at(*a);raise 'values_at';end
 def default(*a);raise 'default';end
 def default_proc;raise 'proc';end
 def each;raise 'each';end
 def each_pair;raise 'each_pair';end
 def key?(*a);raise 'key';end
 def length;raise 'length';end
end
module Warning;class << self;def warn(*a);raise 'warning';end;end;end
puts h.fetch_values(:a,:b,:missing){|k|k}
begin;h.fetch_values(:bad);rescue KeyError=>e;puts e.message,e.key;end
""", "a979e576bd83ebecef84d5b9335f18d8f884051bc73ca44faf686a4b3d1c87a3"),
        ("mutation", """
h={a:1};r=h.fetch_values(:missing,:missing,:a){|k|h[k]=17;23};puts r,h.keys,h.values
h={a:1,b:2};r=h.fetch_values(:x,:a,:b,:x){|k|h.clear;h[:a]=29;31};puts r,h.keys,h.values
h={a:1};r=h.fetch_values(:x,:a,:z){|k|h.replace({a:37,z:41});43};puts r,h.keys,h.values
h={a:1};r=h.fetch_values(:x,:a){|k|h.rehash;47};puts r
s='same';h={s=>53};r=h.fetch_values(:x,'same',s){|k|h.compare_by_identity;59};puts r,h.compare_by_identity?
h={};r=h.fetch_values(:x,:y){|k|h.default=61;h[:side]=67;71};puts r,h[:side],h.default
""", "4348abe4faee95c6c2feebe2756e320384ea08221922ddef92ca550dce8d2942"),
        ("control", """
h={a:1};puts(h.fetch_values(:a,:x,:y){|k|break 17});puts h.keys
puts h.fetch_values(:x,:y){|k|next k}
n=0;puts h.fetch_values(:x,:y){|k|n=n+1;redo if n==1;n};puts n
$h={a:1};def outer;$h.fetch_values(:x,:y){|k|$h[:side]=23;return 29};end;puts outer,$h[:side]
h={};begin;h.fetch_values(:x,:y,:z){|k|h[k]=31;raise 'block failure' if k==:y;37};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts h.keys,h.values
""", "aa0db3c243d55d86165acf6a8ede7cb7b95b4e650e0a7b98b510485565fe3f18"),
        ("errors", """
h={a:1};begin;h.fetch_values(:a,:missing,:later);rescue KeyError=>e;puts e.class,e.message,e.key,e.receiver.keys,e.message.encoding.name;end
q='x';h={};begin;h.fetch_values(q);rescue IndexError=>e;e.key<<'!';e.receiver[:side]=7;puts q,h[:side],e.class;end
['a'*62,'a'*63,'a'*64,'a'*65,'a'*66,'a'*100,'é'*70,'😀'*70].each do |q|
 class << q;def inspect;self;end;end
 begin;h.fetch_values(q);rescue KeyError=>e;puts e.message,e.message.encoding.name;end
end
q=Object.new;class << q;def inspect;puts 'inspect';'custom';end;private :inspect;end
begin;h.fetch_values(q);rescue KeyError=>e;puts e.message;end
class KeyError;def initialize(*a,**kw);raise 'initializer';end;end
begin;h.fetch_values(:missing);rescue KeyError=>e;puts e.message,e.key;end
""", "7998e5a2585fa9663fcb1fd2e5ce03f8cbd259ffaad2eeb7493c1cacc81fe703"),
        ("eql", """
$h={'abc'=>7};$q='abc';$calls=0
class << $q;def eql?(stored);$calls+=1;$h[:side]=17;super;end;private :eql?;end
puts $h.fetch_values($q,$q),$calls,$h[:side]
class << $q;def eql?(stored);$h[:side]=23;raise 'eql failed';end;end
begin;$h.fetch_values(:side,$q,:later);rescue RuntimeError=>e;puts e.message;end;puts $h[:side]
$h={'abc'=>31};$q='abc'
class << $q;def eql?(stored);$h[:next]=37;super;end;end
puts $h.fetch_values($q,:next)
class String;def hash;raise 'hash';end;def eql?(q);raise 'base eql';end;end
puts({'abc'=>nil}.fetch_values('abc'))
""", "a7e2f924ccaa524493b8e5e132c3dc29ffc7c76931a39ba8917b61ca70914b80"),
        ("identity", """
a='same';b='same';h={}.compare_by_identity;h[a]=nil;h[b]=false;puts h.fetch_values(b,a,b)
puts h.fetch_values('same',a){|k|k<<'!';17};puts a,b
q='abc';h={q=>19};q<<'!';puts h.fetch_values('abc',q){|k|23}
h={};12.times{|i|h[i]=i};h['abc']=29;puts h.fetch_values('abc',11,0,'abc')
h.clear;puts h.fetch_values(:a,:a){|k|h[k]=31;37}
""", "f29f5c5a93e230bd80c020b7b6d73c41e7b88153f5894d4081c2a51ec972dd34"),
        ("dispatch", """
module Wrap;def fetch_values(*a);puts 'wrap';super;end;end
class Child<Hash;prepend Wrap;end
h=Child.new;h[:a]=7;puts h.fetch_values(:a,:b){|k|17}
class Child;private :fetch_values;def hidden(*a);fetch_values(*a){|k|23};end;end
puts h.hidden(:a,:b)
begin;h.fetch_values(:a);rescue NoMethodError;puts 'private';end
class << h;def fetch_values(*a);31;end;end;puts h.fetch_values(:a)
""", "50410d1fd4e0d8cf4504681a79f52c2064c0f8c74d783a360e3bd5ff039e2f0c")
    ];

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static object Property(object value, string name) => value.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value)!;
    private static object? Field(object value, string name) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value);

    [Theory][InlineData(false)][InlineData(true)]
    public void FreshBaseArraysRetainExactPayloadsAndLeaveSourceMetadataAndGuards(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        foreach (var identity in new[] { false, true })
        foreach (var retained in new[] { false, true })
        {
            Run(runtime, "class Child<Hash;def mark;@marker=[];end;end;$h=Child.new{|a,b|raise 'default'};$h.mark;class << $h;def marker;17;end;end;$x=[]", json);
            if (retained) Run(runtime, "9.times{|i|$h[i]=i};$h.clear", json);
            if (identity) Run(runtime, "$h.compare_by_identity", json);
            Run(runtime, "$h[:a]=$x;$h[:nil]=nil;$h[:false]=false;$h[:cycle]=$h;$r=$h.fetch_values(:a,:a,:nil,:false,:cycle);$empty=$h.fetch_values;$other=$h.fetch_values(**{})", json);
            var globals = Globals(runtime);var source = Reference(globals["$h"]!);
            var result = Reference(globals["$r"]!);var empty = Reference(globals["$empty"]!);var other = Reference(globals["$other"]!);
            Assert.Equal("Array", ((RubyClass)Property(result, "Class")).Name);
            Assert.NotSame(empty, other);Assert.Equal(0, Property(empty,"Count"));Assert.Equal(0, Property(other,"Count"));
            var buffer=(Array)Field(result,"buffer")!;
            Assert.Equal(5,Property(result,"Count"));
            Assert.Same(Reference(globals["$x"]!),Reference(buffer.GetValue(0)!));
            Assert.Same(Reference(globals["$x"]!),Reference(buffer.GetValue(1)!));
            Assert.Same(source,Reference(buffer.GetValue(4)!));
            Assert.False((bool)Property(buffer.GetValue(2)!,"IsUnset"));Assert.False((bool)Property(buffer.GetValue(3)!,"IsUnset"));
            Assert.Null(Property(result,"SingletonClass"));
            Assert.Null(typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(result));
            Assert.Equal(identity,Property(source,"ComparesByIdentity"));Assert.Equal(retained || identity,Field(source,"hasStAssociationLookup"));
            Assert.Equal(0,Field(source,"checkedIterationDepth"));Assert.Equal(0,Field(source,"traversalDepth"));Assert.Null(Field(source,"checkedInsertionError"));
        }
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void MissingExceptionRetainsOriginalReferencesAndNoPartialResultEscapes(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        Run(runtime,"$h={a:[]};$q=[];$result=:unchanged;begin;$result=$h.fetch_values(:a,$q,:later);rescue KeyError=>e;$error=e;end",json);
        var globals=Globals(runtime);var error=(RubyException)Reference(globals["$error"]!);
        var read=typeof(RubyObject).GetMethod("ReadInstanceVariable",BindingFlags.Instance|BindingFlags.NonPublic)!;
        Assert.Same(Reference(globals["$q"]!),Reference(read.Invoke(error,["key"])!));
        Assert.Same(Reference(globals["$h"]!),Reference(read.Invoke(error,["receiver"])!));
        Assert.Equal("Symbol",((RubyClass)Property(Reference(globals["$result"]!),"Class")).Name);
        var source=Reference(globals["$h"]!);
        Assert.Equal(0,Field(source,"checkedIterationDepth"));Assert.Equal(0,Field(source,"traversalDepth"));
        Run(runtime,"$h[:after]=17;$h.rehash",json);
    }

    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedCallsObserveCurrentMethodAndVisibility(bool json,bool optimize)
    {
        using var output=new StringWriter { NewLine="\n" };
        var runtime=new RubyInterpreter(output,optimize ? new IdentityOptimizer() : null);
        Run(runtime,"$h={a:7}",json);
        using var prepared=runtime.PrepareBytecode("puts $h.fetch_values(:a)",useJson:json);
        prepared.Execute();Run(runtime,"class Hash;def fetch_values(*a);17;end;end",json);prepared.Execute();
        Run(runtime,"class Hash;private :fetch_values;end",json);Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Run(runtime,"class << $h;def fetch_values(*a);23;end;end",json);prepared.Execute();
        Assert.Equal("7\n17\n23\n",output.ToString());
    }
}
