using System.Security.Cryptography;
using System.Text;
using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashIdentityTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["assoc",assoc,"bd3cf8c6078ca0cef72642f36defa114b96b046c4287b82133f6da362cfb831e",json,optimize,exits];
   yield return ["basic",basic,"62d9f4fefef996a613e8921dd7761fc2dbed84e1642c6c42a0275f73bc85725f",json,optimize,exits];
   yield return ["conversion",conversion,"bfc3fa71344c0cabfae14114fdd248d5b2bf75cc62524dd8a783c3d612ea7a0a",json,optimize,exits];
   yield return ["copy_replace",copy_replace,"684f5fb5771e56556d24b72982645c3d9aa699d2a53243a76857de8af5bd2ea9",json,optimize,exits];
   yield return ["dispatch_arity",dispatch_arity,"52083daa5a3c9861a50fbde31b46b458f30f16e15e709244ad4bce20b246b381",json,optimize,exits];
   yield return ["guards",guards,"88fbda846cb26cd6669f7dbdfbc2df1532198664ac7fc2b35de92c0010001251",json,optimize,exits];
   yield return ["keywords",keywords,"6ad5f5aa91a09d3371c232a6b7f79fcd32eec16ba0075cfff72ee519a99b2e85",json,optimize,exits];
   yield return ["merge",merge,"5a588e60a5332e5c006f36c03304bc14f59306a46aeb6615cd3399e2c41042b3",json,optimize,exits];
   yield return ["numeric",numeric,"c5c73ba3d628d96200a898fe238e826ea617dbacefb08f1604e39c931d9df4cc",json,optimize,exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  Assert.False(string.IsNullOrEmpty(name));using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static void Run(RubyInterpreter runtime,string source,bool json){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string assoc="""
a='abc';b='abc';h={}.compare_by_identity;h[a]=17;h[b]=19;q='abc';pair=h.assoc(q);pair[0]<<'x';puts a,b,q,h[a],h[b],h[q];puts h.assoc('abc')[1],h.rassoc(19)[1]
class Query;def ==(v);puts 'query';$h.clear;0;end;private :==;end;$h={}.compare_by_identity;$h[:key]=23;p=$h.assoc(Query.new);puts p,$h.empty?
"""+"\n";
 private const string basic="""
h=Hash.new(17);puts h.compare_by_identity?,h.compare_by_identity{raise 'block'}.class,h.compare_by_identity?;a='abc';b='abc';h[a]=nil;h[b]=false;puts h.length,h[a],h[b],h['abc'],h.key?(a),h.key?('abc'),h.fetch(b),h.fetch('abc',23);a<<'x';puts h[a],h.key?(a),h.key?('abcx'),h.delete(a),h.length,h.values_at(b,a);puts h.shift,h.empty?,h.compare_by_identity?;h.clear;puts h.compare_by_identity?;h[a]=31;puts h.dig(a),h.dig('abcx')
"""+"\n";
 private const string conversion="""
a='abc';h={};h[a]=17;stored=h.keys[0];h.compare_by_identity;puts h.length,h[a],h[stored],h['abc'];stored2=h.keys[0];h[stored2]=19;puts h.length,h[stored];h[a]=23;puts h.length,h[a],h[stored];puts h.compare_by_identity.class,h.compare_by_identity?
h={};9.times{|i|h[i]=i};h.clear;h['abc']=29;s=h.keys[0];h.compare_by_identity;puts h[s],h['abc'],h.length;h.clear;puts h.compare_by_identity?
class Key;def hash;1;end;end;k=Key.new;h={};h[k]=31;class Key;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end;h.compare_by_identity;puts h[k],h[Key.new]
"""+"\n";
 private const string copy_replace="""
class Child<Hash;def initialize;@v=[];super(17);end;def v;@v;end;def initialize_copy(v);raise 'copy';end;end
h=Child.new.compare_by_identity;a='abc';h[a]=[];h[:dead]=nil;class<<h;def marker;19;end;end
c=h.compact;puts c.class,c.compare_by_identity?,c.default,c[a].class,c['abc'];c.v<<23;puts h.v;begin;c.marker;rescue NoMethodError;puts 'no singleton';end
r=Hash.new(29);r.replace(h);puts r.class,r.compare_by_identity?,r.default,r[a].class;r.clear;puts r.compare_by_identity?
r.replace({x:31});puts r.compare_by_identity?,r.default,r[:x];r.replace(h);puts r.compare_by_identity?,r[a].class;h.clear;c=h.compact;puts c.class,c.compare_by_identity?,c.default
h=Hash.new{|a,b|b}.compare_by_identity;c=h.compact;puts c.compare_by_identity?,c.default_proc.class,c[:missing]
"""+"\n";
 private const string dispatch_arity="""
module Wrap;def compare_by_identity;puts 'wrap';super;end;def compare_by_identity?;puts 'predicate';super;end;end
class Child<Hash;prepend Wrap;end;h=Child.new;puts h.compare_by_identity?,h.compare_by_identity.class,h.compare_by_identity?
class Child;private :compare_by_identity;private :compare_by_identity?;def hidden;puts compare_by_identity.class,compare_by_identity?;end;end;h.hidden;begin;h.compare_by_identity;rescue NoMethodError;puts 'private';end
h={};begin;h.compare_by_identity(1);rescue ArgumentError=>e;puts e.message;end;begin;h.compare_by_identity?(1,2);rescue ArgumentError=>e;puts e.message;end;puts h.compare_by_identity?;puts h.compare_by_identity{break 99}.class,h.compare_by_identity?{raise 'block'}
"""+"\n";
 private const string guards="""
[:each,:each_key,:each_value].each do |m|;h={a:1};begin;if m==:each;h.each{|pair|h.compare_by_identity};elsif m==:each_key;h.each_key{|key|h.compare_by_identity};else;h.each_value{|value|h.compare_by_identity};end;rescue RuntimeError=>e;puts e.message;end;puts h.compare_by_identity?;h.compare_by_identity;h.each{|pair|puts h.compare_by_identity.class;begin;h[:new]=7;rescue RuntimeError=>e;puts e.message;end};h[:after]=9;puts h.keys;end
h={a:1};begin;h.each{|v|h.clear;h.compare_by_identity};rescue RuntimeError=>e;puts e.message;end;puts h.compare_by_identity?,h.empty?;h.compare_by_identity;puts h.compare_by_identity?
"""+"\n";
 private const string keywords="""
def sole(**rest);puts 'sole',rest.compare_by_identity?,rest.default;rest;end
def named(x:0,**rest);puts 'named',x,rest.compare_by_identity?,rest.default;rest;end
def onward(**rest);sole(**rest);end
def mixed(x:0,**rest);sole(x:x,**rest);end
h=Hash.new(17).compare_by_identity;h[:x]=19;h[:y]=23;puts sole(**h).compare_by_identity?,onward(**h).compare_by_identity?,named(**h).compare_by_identity?,mixed(**h).compare_by_identity?;puts ({**h}).compare_by_identity?;h=>{x:,**rest};puts x,rest.compare_by_identity?,rest.default,rest[:y];h.clear;puts sole(**h).compare_by_identity?,sole(**h).default
"""+"\n";
 private const string merge="""
a='abc';b='abc';identity={}.compare_by_identity;identity[a]=17;identity[b]=19;normal={'abc'=>23};[identity,normal].each do |dest|;[identity,normal].each do |src|;r=dest.merge(src){|key,old,v|puts 'conflict',old,v;v};puts dest.compare_by_identity?,src.compare_by_identity?,r.compare_by_identity?,r.length,r[a],r[b],r['abc'];end;end
r={}.compare_by_identity;r.merge!(identity){raise 'unexpected'};puts r.length,r[a],r[b];r.merge!(identity){|key,old,v|old+v};puts r[a],r[b];r.clear;puts r.merge.compare_by_identity?
"""+"\n";
 private const string numeric="""
h={}.compare_by_identity;a=1.25;b=1.25;c=-0.0;d=-0.0;e=1.0e300;f=1.0e300;g=9223372036854775808;k=9223372036854775808;h[a]=1;h[b]=2;h[c]=3;h[d]=4;h[e]=5;h[f]=6;h[g]=7;h[k]=8;puts h.length,h[a],h[b],h[c],h[d],h[e],h[f],h[g],h[k];h[17]=9;h[17]=10;puts h[17],h.length;h[g]=11;puts h[g],h[k];h[nil]=12;h[false]=13;h[true]=14;puts h[nil],h[false],h[true]
"""+"\n";
 [Theory][InlineData(false)][InlineData(true)]
 public void IdentityStringOperationsSkipCacheSnapshotAndPreserveBorrowedKeys(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);Run(runtime,"$seed='abc';$h=Hash.new(17).compare_by_identity",json);
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  var seed=Reference(globals["$seed"]!);var type=seed.GetType();var encoding=Property(seed,"Encoding");
  var ctor=type.GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(RubyClass),encoding.GetType(),typeof(byte[])],null)!;
  byte[] external=[97,98,99];var key=ctor.Invoke([((RubyObject)seed).Class,encoding,external]);
  var wrap=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public,null,[typeof(RubyObject)],null)!;
  globals["$key"]=wrap.Invoke(null,[key]);
  var codeRange=type.GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
  foreach(var saved in new[]{"Unknown","SevenBit","Valid","Broken"})
  {
   codeRange.SetValue(key,Enum.Parse(codeRange.FieldType,saved));
   Run(runtime,"$h[$key]=23;raise 'lookup' if $h[$key]!=23;raise 'membership' if !$h.key?($key);raise 'fetch' if $h.fetch($key)!=23;$c=$h.compact;$m=$h.merge;$r={};$r.replace($h);raise 'delete' if $h.delete($key)!=23",json);
   Assert.Equal(saved,codeRange.GetValue(key)!.ToString());
   foreach(var name in new[]{"$c","$m","$r"})
   {
    var h=Reference(globals[name]!);Assert.True((bool)Property(h,"ComparesByIdentity"));Assert.True((bool)Field(h,"hasStAssociationLookup")!);
    var entry=((IEnumerable)Field(h,"entries")!).Cast<object>().Single();Assert.Same(key,Reference(Property(entry,"Key")));Assert.Null(Property(entry,"StringHash"));
   }
   Assert.False((bool)Property(key,"IsFrozen"));
  }
  external[0]=88;Run(runtime,"raise 'borrowed identity' if $c[$key]!=23 || $c['Xbc']!=17;$h[$key]=29;$h.clear;raise 'clear mode' if !$h.compare_by_identity?",json);
  Run(runtime,"$normal={'abc'=>31};$stored=$normal.keys[0]",json);
  var normal=Reference(globals["$normal"]!);var entryBefore=((IEnumerable)Field(normal,"entries")!).Cast<object>().Single();var stored=Reference(globals["$stored"]!);
  codeRange.SetValue(stored,Enum.Parse(codeRange.FieldType,"Unknown"));Run(runtime,"$normal.compare_by_identity;raise 'existing key' if $normal[$stored]!=31",json);
  Assert.Same(entryBefore,((IEnumerable)Field(normal,"entries")!).Cast<object>().Single());Assert.Null(Property(entryBefore,"StringHash"));Assert.Equal("Unknown",codeRange.GetValue(stored)!.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedCallsObserveCurrentDefinitionsAndVisibility(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,"$h={}",json);using var prepared=runtime.PrepareBytecode("puts $h.compare_by_identity?,$h.compare_by_identity.class",useJson:json);prepared.Execute();
  Run(runtime,"class Hash;def compare_by_identity?;17;end;def compare_by_identity;23;end;end",json);prepared.Execute();
  Run(runtime,"class Hash;private :compare_by_identity?;end",json);Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
  Assert.Equal("false\nHash\n17\nInteger\n",output.ToString());
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void ConversionDuringOrdinaryFindRetainsSafeLiveEntryAndRecovers(bool json)
 {
  // CRuby 3.3.14 exposes a stale physical return in this scenario. This is
  // managed logical safety coverage, not an exact native-output comparison.
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$h={'abc'=>7};$q='abc';class << $q;def eql?(v);$h.compare_by_identity;true;end;private :eql?;end;$first=$h[$q];raise 'captured' if $first!=7;raise 'later identity' if $h[$q]!=nil;$h[$q]=11;raise 'recovery' if $h[$q]!=11 || $h.length!=2",json);
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  var h=Reference(globals["$h"]!);Assert.True((bool)Property(h,"ComparesByIdentity"));Assert.Equal(0,Field(h,"traversalDepth"));Assert.Equal(0,Field(h,"checkedIterationDepth"));
 }
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private static object Property(object value,string name)=>value.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(value)!;
 private static object? Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(value);
}
