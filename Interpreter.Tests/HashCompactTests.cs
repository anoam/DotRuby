using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashCompactTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"025197b7d5352c5149d22f7574433744ffce57b35f455344b2214cec1f665d25",json,optimize,exits];
   yield return ["defaults",defaults,"30204568da29aba36b0f669178394852e04c79c99d70fdfb7d4810f73d929876",json,optimize,exits];
   yield return ["metadata",metadata,"470cd159e05a4f6ffd4e0376689f62b55661c81e0fb665400132997ff03e9548",json,optimize,exits];
   yield return ["bypass",bypass,"adbd938b55aa889fa09b07009ab5386017cda12923708850f45eb22b9f2f13b5",json,optimize,exits];
   yield return ["guards",guards,"bbf9750705a9f644223a2cb23b215a0af4b0dbabf84bacc525f910457d83e812",json,optimize,exits];
   yield return ["dispatch",dispatch,"2cd3c29d4822296def0a75d1ff16130b5f0d9df09c5156e153b95aaa3f046b41",json,optimize,exits];
   yield return ["phases",phases,"8d0881a847fda37b2cded58b880e1b1a27715486a2b04d87e5677167398f5fd2",json,optimize,exits];
   yield return ["arity",arity,"5def0c9f2e123cc98d83809d7c1ae683afc29ba15666496b0e2076eae888bf82",json,optimize,exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  Assert.False(string.IsNullOrEmpty(name));
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static void Run(RubyInterpreter runtime,string source,bool json){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string basic="""
[{}, {a:nil}, {a:false}, {nil=>7,false=>nil,a:nil,b:0,c:false,d:'',e:[],f:{}}].each do |h|
 c=h.compact{raise 'block'};puts h.length,c.length,c.keys,c[:a],c[:b],c[:c],c[:d],c[:missing]
 c[:proof]=17;puts h.key?(:proof),c.delete(:proof)
 r=h.compact!{break 99};puts r.class,h.length,h.keys
 if r;r[:proof]=19;puts h.delete(:proof);end
 puts h.compact!.class
end
h={a:nil,b:false,c:7,d:nil};c=h.compact;puts c.keys,h.keys;c[:e]=9;puts h.key?(:e);h[:b]=11;puts c[:b]
h={};h[:self]=h;h[:dead]=nil;c=h.compact;c[:self][:proof]=23;puts h[:proof],c.key?(:proof),c.length,h.length
"""+"\n";
 private const string defaults="""
d=[];h=Hash.new(d);h[:a]=nil;h[:b]=false;c=h.compact;puts c.default.class,c[:missing].class,c.default_proc;c.default<<17;puts d,h.default;puts h.compact!.class,h.default
h=Hash.new{|owner,key|puts 'proc',key;owner[key]=[key]};h[:dead]=nil;c=h.compact;puts c.default,c.default_proc.class,c[:x],h.key?(:x),c.keys,h.keys;puts c.compact!.class
c.default_proc.call(h,:y);puts h.keys,c.keys
h=Hash.new(false);h[:dead]=nil;c=h.compact;puts c.default,c[:x],h.compact!.class,h.default
h=Hash.new(nil);c=h.compact;puts c.default,c.default_proc,c.compact!.class
h=Hash.new;h.default=h;c=h.compact;c.default[:proof]=29;puts h[:proof],c.key?(:proof)
"""+"\n";
 private const string metadata="""
class Child < Hash
 def initialize(value);@value=value;super(31);end
 def value;@value;end
 def initialize_copy(other);raise 'copy callback';end
 def initialize_dup(other);raise 'dup callback';end
end
h=Child.new([]);h[:dead]=nil;h[:live]=[];class << h;def marker;37;end;end
c=h.compact;puts h.class,c.class,c.default,c.value.class,h.marker
begin;c.marker;rescue NoMethodError;puts 'singleton dropped';end
c.value<<41;c[:live]<<43;puts h.value,h[:live];c[:proof]=47;puts h.key?(:proof)
r=h.compact!;puts r.class,r.marker,r.default,r.value
h=Child.new([]);c=h.compact;puts c.class,c.default,c.value.class,c.compact!.class
"""+"\n";
 private const string bypass="""
h=Hash.new{|a,b|raise 'proc'};h[:dead]=nil;h[:live]=false
class << h
 def each;raise 'each';end
 def each_pair;raise 'each_pair';end
 def each_key;raise 'each_key';end
 def each_value;raise 'each_value';end
 def keys;raise 'keys';end
 def values;raise 'values';end
 def to_a;raise 'array';end
 def [](k);raise 'get';end
 def default(k=nil);raise 'default';end
 def default_proc;raise 'proc getter';end
 def size;raise 'size';end
 def length;raise 'length';end
 def empty?;raise 'empty';end
 def delete(k);raise 'delete';end
 def clear;raise 'clear';end
 def reject;raise 'reject';end
 def dup;raise 'dup';end
 def compact!;raise 'bang helper';end
end
c=h.compact;puts c.keys,c.default_proc.class,c[:live]
class Hash
 def compact;raise 'copy helper';end
end
q={a:nil,b:7};puts q.compact!.class,q.keys
class NilClass;def nil?;raise 'nil?';end;def ==(v);raise '==';end;end
class FalseClass;def nil?;raise 'nil?';end;def ==(v);raise '==';end;end
q={a:nil,b:false};puts q.compact!.class,q.keys,q[:b]
"""+"\n";
 private const string guards="""
[:each,:each_key,:each_value].each do |method|
 h={a:nil,b:7,c:nil,d:false}
 if method==:each
  h.each{|pair|puts 'pair',pair[0];puts h.compact!.class;begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end}
 elsif method==:each_key
  h.each_key{|key|puts 'key',key;puts h.compact!.class;begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end}
 else
  h.each_value{|value|puts 'value',value;puts h.compact!.class;begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end}
 end
 h[:after]=17;puts h.keys,h.delete(:after)
end
h={a:nil};h.each{|pair|puts h.compact!.class;begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end};h[:after]=19;puts h.keys
h={a:nil,b:7};h.each{|pair|c=h.compact;c[:own]=23;puts c.keys,h.keys;break};h[:after]=29;puts h.keys
h={a:nil,b:7};begin;h.each{|pair|h.compact!;raise 'after compact'};rescue RuntimeError=>e;puts e.message;end;h[:after]=31;puts h.keys
"""+"\n";
 private const string dispatch="""
module Wrap
 def compact;puts 'prefix compact';super;end
 def compact!;puts 'prefix bang';super;end
end
class Child < Hash;prepend Wrap;end
h=Child.new(17);h[:dead]=nil;h[:live]=7;puts h.compact.keys,h.compact!.class
class Child;private :compact;private :compact!;def hidden;puts compact.keys,compact!.class;end;end
h.hidden
begin;h.compact;rescue NoMethodError;puts 'private compact';end
begin;h.compact!;rescue NoMethodError;puts 'private bang';end
class << h;def compact;19;end;def compact!;23;end;end
puts h.compact,h.compact!
"""+"\n";
 private const string phases="""
[false,true].each do |large|
 h={};if large;9.times{|i|h[i]=i};h.clear;end
 h['abc']=17;h[:dead]=nil;c=h.compact;h.compact!
 [h,c].each{|v|q='abc';pair=v.assoc(q);q<<'x';puts large,pair[0].length,v.length,v['abc']}
 h.clear;c=h.compact;[h,c].each{|v|v['abc']=19;q='abc';pair=v.assoc(q);q<<'x';puts large,pair[0].length}
end
h={};40.times{|i|h[i]=nil};h[:live]=false;c=h.compact;puts h.length,c.length,c.keys,h.compact!.class,h.length,h.keys
h={};40.times{|i|h[i]=nil};c=h.compact;puts c.empty?,h.compact!.class,h.empty?,h.compact!.class
"""+"\n";
 private const string arity="""
h={a:nil,b:false}
begin;h.compact(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.compact!(1,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.compact(a:1);rescue ArgumentError=>e;puts e.message;end
begin;h.compact!(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.keys,h.compact(**{}).keys,h.compact!(**{}).class,h.keys
a={}.compact{break 7};b={}.compact!{break 9};puts a.class,b.class
"""+"\n";
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedCallsUseCurrentDefinitionsAndVisibility(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,"$h={a:nil,b:7}",json);
  using var prepared=runtime.PrepareBytecode("puts $h.compact.length,$h.compact!.class",useJson:json);
  prepared.Execute();
  Run(runtime,"class Hash;def compact;{x:1,y:2};end;def compact!;23;end;end",json);prepared.Execute();
  Run(runtime,"class Hash;private :compact;private :compact!;end",json);
  Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
  Run(runtime,"class << $h;def compact;[];end;def compact!;nil;end;end",json);prepared.Execute();
  Assert.Equal("1\nHash\n2\nInteger\n0\nNilClass\n",output.ToString());
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void CopyRetainsNominalMetadataDefaultsAndExactReferences(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"class Child < Hash;def initialize(d);@payload=[];super(d);end;end;$d=[];$v=[];$h=Child.new($d);$h['abc']=$v;$h[:dead]=nil;$h[nil]=false;class << $h;def marker;17;end;end",json);
  var g=Globals(runtime);var h=Reference(g["$h"]!);var entries=(IList)Field(h,"entries")!;var live=entries[0]!;var dead=entries[1]!;
  var key=Reference(Property(live,"Key"));var value=Reference(Property(live,"Value"));var capturedHash=Property(live,"StringHash");
  var range=key.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
  range.SetValue(key,Enum.Parse(range.FieldType,"Broken"));
  h.GetType().GetProperty("IsKeywordArguments")!.SetValue(h,true);
  var klass=((RubyObject)h).Class;var singleton=Field(h,"singletonClass");var ivars=(IDictionary)Field(h,"instanceVariables")!;
  Run(runtime,"$c=$h.compact",json);var c=Reference(g["$c"]!);var copied=(IList)Field(c,"entries")!;
  Assert.NotSame(h,c);Assert.Same(klass,((RubyObject)c).Class);Assert.Null(Field(c,"singletonClass"));Assert.Same(singleton,Field(h,"singletonClass"));
  var copiedIvars=(IDictionary)Field(c,"instanceVariables")!;Assert.NotSame(ivars,copiedIvars);
  foreach(DictionaryEntry pair in ivars)Assert.Same(Reference(pair.Value!),Reference(copiedIvars[pair.Key]!));
  Assert.Same(Reference(g["$d"]!),Reference(Property(c,"DefaultValue")));Assert.False((bool)Property(c,"IsKeywordArguments"));Assert.True((bool)Property(h,"IsKeywordArguments"));
  var copiedLive=copied.Cast<object>().Single(e=>(bool)Property(e,"IsLive")&&ReferenceOrNull(Property(e,"Key"))==key);
  Assert.NotSame(live,copiedLive);Assert.Same(key,Reference(Property(copiedLive,"Key")));Assert.Same(value,Reference(Property(copiedLive,"Value")));
  Assert.Equal(capturedHash,Property(copiedLive,"StringHash"));Assert.Equal("Broken",range.GetValue(key)!.ToString());Assert.True((bool)Property(dead,"IsLive"));
  Run(runtime,"$r=$h.compact!",json);Assert.Same(h,Reference(g["$r"]!));Assert.False((bool)Property(dead,"IsLive"));
  Assert.True((bool)Property(Property(dead,"Key"),"IsUnset"));Assert.True((bool)Property(Property(dead,"Value"),"IsUnset"));
  Assert.Same(ivars,Field(h,"instanceVariables"));Assert.Same(singleton,Field(h,"singletonClass"));Assert.Equal(2,Property(h,"Count"));
  Run(runtime,"$h.default_proc=->(a,b){raise 'proc called'};$p=$h.default_proc;$c=$h.compact;$r=$h.compact!",json);
  Assert.Same(Reference(g["$p"]!),Reference(Property(Reference(g["$c"]!),"DefaultProc")));Assert.Same(Reference(g["$p"]!),Reference(Property(h,"DefaultProc")));
  Assert.NotSame(h,Reference(g["$c"]!));
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void RemovalsReleasePayloadsAndDeferStorageCompactionUntilTraversalEnds(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$h=Hash.new(17);40.times{|i|$h[i]=nil};$v=[];$h[:live]=$v",json);
  var h=Reference(Globals(runtime)["$h"]!);var entries=(IList)Field(h,"entries")!;var old=entries.Cast<object>().ToArray();
  var iterator=((IEnumerable)Property(h,"Entries")).GetEnumerator();Assert.True(iterator.MoveNext());var captured=iterator.Current;
  Run(runtime,"$r=$h.compact!",json);Assert.Same(h,Reference(Globals(runtime)["$r"]!));Assert.Equal(1,Property(h,"Count"));Assert.Equal(41,entries.Count);
  foreach(var entry in old.Take(40))
  {
   Assert.False((bool)Property(entry,"IsLive"));Assert.True((bool)Property(Property(entry,"Key"),"IsUnset"));Assert.True((bool)Property(Property(entry,"Value"),"IsUnset"));
  }
  Assert.NotNull(ReferenceOrNull(captured.GetType().GetField("Item2")!.GetValue(captured)!));
  Assert.True(iterator.MoveNext());Assert.Same(Reference(Globals(runtime)["$v"]!),Reference(iterator.Current.GetType().GetField("Item2")!.GetValue(iterator.Current)!));
  Assert.False(iterator.MoveNext());((IDisposable)iterator).Dispose();Assert.Single(entries.Cast<object>());Assert.Same(old[40],entries[0]);
  Assert.Equal(0,Field(h,"traversalDepth"));Assert.Equal(0,Field(h,"checkedIterationDepth"));Assert.Null(Field(h,"checkedInsertionError"));Assert.True((bool)Field(h,"hasStAssociationLookup")!);
  Run(runtime,"$h[:live]=nil;$h.compact!;$c=$h.compact;$h[:after]=19",json);
  Assert.True((bool)Field(Reference(Globals(runtime)["$c"]!),"hasStAssociationLookup")!);Assert.Empty((IEnumerable)Field(Reference(Globals(runtime)["$c"]!),"entries")!);
  Assert.Equal(1,Property(h,"Count"));
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void NilRemovalInsideOrdinaryFindCannotResurrectRemovedEntries(bool json)
 {
  // Native physical stale-slot callback traces are outside the retained logical
  // safety contract. This tests stable Find entries, not exact native stdout.
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$h={'abc'=>nil};$q='abc';class << $q;def eql?(v);$h.compact!;true;end;private :eql?;end;$found=$h[$q];raise 'resurrection' if $found!=nil || $h.length!=0",json);
  var h=Reference(Globals(runtime)["$h"]!);Assert.Empty((IEnumerable)Field(h,"entries")!);Assert.Equal(0,Field(h,"traversalDepth"));
  Run(runtime,"$h={'abc'=>nil};$h[$q]=23;raise 'lost write' if $h.length!=1 || $h['abc']!=23",json);
  h=Reference(Globals(runtime)["$h"]!);Assert.Equal(0,Field(h,"traversalDepth"));
  Run(runtime,"$h={'abc'=>nil};class << $q;def eql?(v);$h.compact!;raise 'after removal';end;private :eql?;end;begin;$h[$q];rescue RuntimeError;end;raise 'partial' if $h.length!=0;$h[:after]=29",json);
  h=Reference(Globals(runtime)["$h"]!);Assert.Equal(0,Field(h,"traversalDepth"));Assert.Equal(1,Property(h,"Count"));
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object? ReferenceOrNull(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value);
 private static object Reference(object value)=>ReferenceOrNull(value)!;
 private static object Property(object value,string name)=>value.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(value)!;
 private static object? Field(object value,string name)
 {
  for(var type=value.GetType();type is not null;type=type.BaseType)
  {var field=type.GetField(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic|BindingFlags.DeclaredOnly);if(field is not null)return field.GetValue(value);}
  throw new InvalidOperationException(name);
 }
}
