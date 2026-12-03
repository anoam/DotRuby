using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashEqualityTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        foreach (var item in cases)
            yield return [item.Name,item.Source,item.Expected,json,optimize,exits];
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
    {
        Assert.NotEmpty(name);
        using var output=new StringWriter { NewLine="\n" };
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits=exits });
        Run(runtime,source,json);
        Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer:IPlanOptimizer
    {
        public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;
    }
    private static void Run(RubyInterpreter runtime,string source,bool json)
    {using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
    private static readonly (string Name,string Source,string Expected)[] cases=
    [
        ("basic", """
puts({}=={});puts({a:1,b:nil,c:false}=={c:false,b:nil,a:1});puts({a:1}=={a:2});puts({a:1}=={b:1});puts({a:nil}=={b:nil});puts({a:1}=={})
a=Hash.new(7);b=Hash.new{|h,k|raise 'default'};puts a==b;a[:x]=1;b[:x]=1;puts a==b
class Child<Hash;end;c=Child.new;c[:x]=1;puts c==a,a==c
puts({a:[1,{b:[2]}]}=={a:[1,{b:[2]}]});puts({a:[1,2]}=={a:[1,3]})
h={};12.times{|i|h[i]=i};q={};12.times{|i|q[11-i]=11-i};puts h==q;h.clear;puts h=={}
""", "ddcb2cacf28c2e020bd2fe802e322e5fda8181c55bdfa7604365fa01486c634d"),
        ("capability", """
class Cap
 def to_hash;raise 'conversion';end
 def ==(other);puts other.class;0;end
 private :==
end
puts({a:1}==Cap.new)
class Hidden<Cap;private :to_hash;end;puts({}==Hidden.new)
class Missing;def ==(other);raise 'must not call';end;end;puts({}==Missing.new)
class FalseCap<Cap;def ==(other);nil;end;end;puts({}==FalseCap.new)
class BadCap<Cap;def ==(other);raise 'reverse failure';end;end
begin;puts({}==BadCap.new);rescue RuntimeError=>e;puts e.message;end
""", "84402d4287772bb0fafba9ca95c9b7fb726b06ddf9de8c8231e11c436af91b39"),
        ("identity", """
a={}.compare_by_identity;b={};puts a==b,b==a
a[:x]=1;b[:x]=1;puts a==b,b==a
b.compare_by_identity;puts a==b
s='same';t='same';a={}.compare_by_identity;b={}.compare_by_identity;a[s]=1;b[t]=1;puts a==b;b.clear;b[s]=1;puts a==b
class << s;def eql?(x);raise 'eql';end;def hash;raise 'hash';end;end;puts a==b,a==a
x=Object.new;a={x=>false};b={x=>false};puts a==b
""", "bc5e4db9c04a0b255a202f6062040e0312f05cad90a65de4d0ee2f23adb34abb"),
        ("values", """
class Value
 def initialize(result);@result=result;end
 def ==(other);puts 'left',other;@result;end
 private :==
end
puts({a:Value.new(0)}=={a:17});puts({a:Value.new(nil)}=={a:19});puts({a:Value.new(false)}=={a:23})
v=Value.new(true);class << v;def ==(o);raise 'identity';end;end;puts({a:v}=={a:v})
class Late;def ==(other);raise 'old';end;end
class First;def ==(other);class << $late;def ==(other);puts 'late';true;end;end;true;end;end
$late=Late.new;puts({a:First.new,b:$late}=={a:0,b:0})
""", "cbf61aff7d8c633757eda9cbc6d4baf879e37e0f9ca2bc82ac74821d924cf322"),
        ("mutation", """
class Mutate
 def initialize(action,result);@action=action;@result=result;end
 def ==(other)
  puts @action
  if @action=='leftclear';$l.clear
  elsif @action=='rightclear';$r.clear
  elsif @action=='deletefuture';$l.delete(:b)
  elsif @action=='update';$l[:b]=29;$r[:b]=29
  elsif @action=='rightinsert';$r[:new]=31
  elsif @action=='leftinsert';$l[:new]=31
  elsif @action=='rehash';$l.rehash
  elsif @action=='replace';$l.replace({})
  elsif @action=='error';$l.clear;raise 'value failure'
  end
  @result
 end
end
['leftclear','rightclear','deletefuture','update','rightinsert','leftinsert','rehash','replace','error'].each do |action|
 [true,false].each do |result|
  $l={a:Mutate.new(action,result),b:2};$r={a:0,b:2}
  begin;puts $l==$r;rescue RuntimeError=>e;puts e.message;end
  puts $l.length,$r.length;$l[:after]=37
 end
end
""", "f91af0110222a4b7669a01f9547995c66d002d0f9f07dde1d56b4f50f2e99dca"),
        ("recursion", """
a={};b={};a[:self]=a;b[:self]=b;puts a==b
a[:other]=1;b[:other]=2;puts a==b;a.delete(:other);b.delete(:other);puts a==b
x=[];y=[];a={x:x};b={x:y};x<<a;y<<b;puts a==b,x==y
x<<1;y<<2;puts a==b,x==y
class Reenter;def ==(other);puts 'reenter';puts $l==$r;true;end;end
$l={a:Reenter.new};$r={a:0};puts $l==$r
class Boom;def ==(other);raise 'boom';end;end
$l={a:Boom.new};$r={a:0};begin;puts $l==$r;rescue RuntimeError=>e;puts e.message;end
$l[:a]=1;$r[:a]=2;puts $l==$r;$r[:a]=1;puts $l==$r
""", "8fdcb37e80e8a71c1c80a72a3c944d69e38f47e669134d2eff2337b713a86b69"),
        ("bypass", """
a=Hash.new{|h,k|raise 'default'};b=Hash.new{|h,k|raise 'default'};a[:x]=1;b[:x]=1
[a,b].each do |h|
 class << h
  def each;raise 'each';end
  def each_pair;raise 'pair';end
  def [](key);raise 'get';end
  def default(*a);raise 'default';end
  def size;raise 'size';end
  def length;raise 'length';end
  def empty?;raise 'empty';end
  def keys;raise 'keys';end
  def to_hash;raise 'to_hash';end
  def compare_by_identity?;raise 'mode';end
 end
end
puts a==b;puts(a.==(b){raise 'block'});puts(a.==(a){raise 'block'})
begin;a.==;rescue ArgumentError=>e;puts e.message;end
begin;a.==(b,a);rescue ArgumentError=>e;puts e.message;end
""", "40d31ed35437419d8c1f5d4a3e65b241725ea41ddbad1ba2ed3e4c712f94f98f"),
        ("keylookup", """
$q='abc';class << $q;def eql?(stored);puts 'key eql';super;end;private :eql?;end
a={$q=>1};b={'abc'=>1};puts a==b
class << $q;def eql?(stored);puts 'key error';raise 'eql failure';end;end
begin;puts a==b;rescue RuntimeError=>e;puts e.message;end
a={a:1};b=Hash.new(1);b[:b]=1;puts a==b
class String;def hash;raise 'hash';end;def eql?(q);raise 'base eql';end;end
puts({'abc'=>1}=={'abc'=>1})
""", "8be9593d32b78e148b59a1654f5d83c805626056d27f836530ff687762925af0"),
        ("dispatch", """
module Wrap;def ==(other);puts 'wrap';super;end;end
class Child<Hash;prepend Wrap;end
h=Child.new;h[:a]=1;puts h=={a:1}
class Child;private :==;def compare(other);self==other;end;end
puts h.compare({a:1})
begin;h.==({a:1});rescue NoMethodError;puts 'private';end
class << h;def ==(other);puts 'singleton';0;end;end;puts h=={}
""", "c5af6fae9331950eb15d9e5248a737b5811aaba07e4303c111fb35878f2fca30"),
        ("inversecycle", """
h={};a=[];class << h;def to_ary;raise 'convert';end;end;class << a;def to_hash;raise 'convert';end;end
begin;puts h==a;rescue SystemStackError;puts 'stack';end
begin;puts a==h;rescue SystemStackError;puts 'stack';end
puts h==h,a==a,{}=={}
""", "3dc146ebe39f39186520544e277dedc20820dbc0c6dee43015485e112f420dec")
    ];

    [Theory][InlineData(false)][InlineData(true)]
    public void DeepDistinctNativePayloadsRaiseAndRecover(bool json)
    {
        using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
        Run(runtime,"""
l={};r={};10000.times{l={x:l};r={x:r}}
begin;puts l==r;rescue SystemStackError;puts 'stack';end
puts({a:1}=={a:1})
x=[];y=[];10000.times{x=[{a:x}];y=[{a:y}]}
begin;puts x==y;rescue SystemStackError;puts 'mixed stack';end
puts({a:2}=={a:2})
""",json);
        Assert.Equal("stack\ntrue\nmixed stack\ntrue\n",output.ToString());
        Assert.Empty((IEnumerable)Field(runtime,"comparingHashes")!);Assert.Empty((IEnumerable)Field(runtime,"comparingArrays")!);
    }
    private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static object Property(object value,string name)=>value.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(value)!;
    private static object? Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(value);

    [Theory][InlineData(false)][InlineData(true)]
    public void IdentityAndEmptyPathsLeaveLazyKeysAndMetadataUntouched(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        Run(runtime,"class Child<Hash;def mark;@mark=[];end;end;$h=Child.new(17);$h.mark;$k='abc';$h[$k]=[];$key=$h.keys[0];$copy=$h.compact;class << $h;def to_hash;raise 'convert';end;end",json);
        var globals=Globals(runtime);var hash=Reference(globals["$h"]!);var key=Reference(globals["$key"]!);
        var cache=key.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
        cache.SetValue(key,Enum.Parse(cache.FieldType,"Unknown"));
        var entry=((IEnumerable)Field(hash,"entries")!).Cast<object>().Single();var savedHash=Property(entry,"StringHash");
        var singleton=Property(hash,"SingletonClass");var ivars=typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(hash);
        Run(runtime,"raise 'self' if !($h==$h)",json);
        Assert.Equal("Unknown",cache.GetValue(key)!.ToString());Assert.Same(entry,((IEnumerable)Field(hash,"entries")!).Cast<object>().Single());Assert.Equal(savedHash,Property(entry,"StringHash"));
        Assert.Same(singleton,Property(hash,"SingletonClass"));Assert.Same(ivars,typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(hash));
        Run(runtime,"raise 'copy' if !($h==$copy);$h.compare_by_identity;$copy.compare_by_identity",json);
        cache.SetValue(key,Enum.Parse(cache.FieldType,"Unknown"));Run(runtime,"raise 'identity' if !($h==$copy)",json);Assert.Equal("Unknown",cache.GetValue(key)!.ToString());
        Assert.Equal(0,Field(hash,"checkedIterationDepth"));Assert.Equal(0,Field(hash,"traversalDepth"));Assert.Null(Field(hash,"checkedInsertionError"));
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void ThrowRestoresPairIterationAndInverseGuards(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        Run(runtime,"class V;def ==(o);raise 'boom';end;end;$l={a:V.new};$r={a:0};begin;$l==$r;rescue RuntimeError;end",json);
        foreach(var name in new[]{"$l","$r"})
        {var h=Reference(Globals(runtime)[name]!);Assert.Equal(0,Field(h,"checkedIterationDepth"));Assert.Equal(0,Field(h,"traversalDepth"));Assert.Null(Field(h,"checkedInsertionError"));}
        Assert.Empty((IEnumerable)Field(runtime,"comparingHashes")!);
        Run(runtime,"$l[:a]=1;$r[:a]=2;raise 'stale pair' if $l==$r;$r[:a]=1;raise 'equal' if !($l==$r);$l[:after]=17;$l.rehash",json);
        Run(runtime,"$h={};$a=[];class << $h;def to_ary;nil;end;end;class << $a;def to_hash;nil;end;end;begin;$h==$a;rescue SystemStackError;end",json);
        Assert.Equal(0,Field(runtime,"coercionDepth"));Assert.Empty((IEnumerable)Field(runtime,"comparingHashes")!);Assert.Empty((IEnumerable)Field(runtime,"comparingArrays")!);
        Run(runtime,"raise 'recover' if !({a:1}=={a:1})",json);
    }

    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedEqualityObservesLateLookupAndVisibility(bool json,bool optimize)
    {
        using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        Run(runtime,"$h={a:1}",json);using var prepared=runtime.PrepareBytecode("puts $h.==({a:1})",useJson:json);
        prepared.Execute();Run(runtime,"class Hash;def ==(o);17;end;end",json);prepared.Execute();
        Run(runtime,"class Hash;private :==;end",json);Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Run(runtime,"class << $h;def ==(o);23;end;end",json);prepared.Execute();Assert.Equal("true\n17\n23\n",output.ToString());
    }
}
