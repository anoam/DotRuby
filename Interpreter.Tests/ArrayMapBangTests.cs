using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayMapBangTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "539f0e567c6420b4e3dffbdd91c437c81195b07bd3dbe8728636fc24c6e8ea75", json, optimize, exits];
   yield return ["mutations", mutations, "3ad0cba5f6d19b262ba45de591d65658ad732430e380ea2db231a30389c3aefe", json, optimize, exits];
   yield return ["control", control, "1708a2dc39da1eb368a0d2a266bc186ae77259139203555a026efa2bdf59c639", json, optimize, exits];
   yield return ["arguments", arguments, "d57dfe25f0572c48343bde6c7ccc34ca70f118315bfb590d27ddee406fe067e5", json, optimize, exits];
   yield return ["bypass", bypass, "2d8c70ddd32f7b248f7d9987d95538416bc949a031235e3c9122260b3f0a2da9", json, optimize, exits];
   yield return ["enumerator", enumerator, "0395c013387ccbb33334578528f71860245e574b88439245170ad4bb8140d111", json, optimize, exits];
   yield return ["dispatch", dispatch, "2d3032c2603e1baace3d36a5a226e9eec323adc6389b487be05fdbf7980b0c37", json, optimize, exits];
   yield return ["lifetime", lifetime, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["frozen", frozen, "6a71aad81b9c054f2e9051878a371ee9c8e50a74e006450dc88bae55250d38df", json, optimize, exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  if(name=="frozen")Install(runtime,"host_freeze_map_bang",()=>{
   var a=Reference(Globals(runtime)["$a"]!);a.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true);
  });
  using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string basic="""
a=[1,nil,false,[2,3]];r=a.map!{|x|x};puts r.class,r.equal?(a),r.length,r[0],r[1],r[2],r[3].equal?(a[3]);r<<9;puts a.length
puts [].collect!{raise 'empty'}.class
puts [1,2].map!{|v|v+3};puts [3,4].collect!{|v|v+1}
r=[[1,2],[3],[nil,false]].map!{|a,b,c|puts a,b,c;[a,b]};puts r
r=[1].map!{|v|nil};puts r[0].nil?;r=[1].collect!{|v|false};puts r[0]
a=[];a<<a;r=a.map!{|v|v};puts r.equal?(a),r[0].equal?(a)
""";
 private const string mutations="""
a=[1,2];r=a.map!{|v|a<<3 if v==1;puts v;v+10};puts r,a
a=[1,2,3,4];r=a.map!{|v|a.shift if v==1;v+10};puts r,a
a=[1,2,3];r=a.collect!{|v|a.clear;v};puts r.length,r[0],a.length
a=[1,2];r=a.map!{|v|a.replace([7,8,9]) if v==1;v+10};puts r,a
a=[1,2,3];r=a.map!{|v|a[1]=8 if v==1;a[0]=9 if v==1;v+10};puts r,a
x=[1];a=[x,x];r=a.map!{|v|v<<2;v};puts r[0].equal?(x),r[1].equal?(x),x
a=[1,2,3];i=0;r=a.map!{|v|i=i+1;a.clear if i==3;v+10};puts a,a.length,a[0].nil?,a[1].nil?,a[2]
a=[1,2,3];i=0;r=a.collect!{|v|i=i+1;a.replace([7]) if i==3;v+20};puts a,a.length,a[1].nil?
a=[1,2];r=a.map!{|v|a.collect!{|x|x+5} if v==1;v+10};puts r,a
""";
 private const string control="""
a=[1,2,3];r=a.map!{|v|next 19 if v==2;v};puts r
a=[1,2];i=0;r=a.collect!{|v|i=i+1;if i==1;a[0]=9;redo;end;puts v;v};puts r,i
a=[1,2,3];r=a.map!{|v|begin;break 23 if v==2;v+10;ensure;puts 'ensure-break';end};puts r,a
class ReturnMapBang;def run(a);a.collect!{|v|begin;return 29 if v==2;v+10;ensure;puts 'ensure-return';end};end;end;a=[1,2,3];puts ReturnMapBang.new.run(a);puts a
a=[1,2];begin;a.map!{|v|if v==2;a<<3;raise 'failure';end;v+10};rescue RuntimeError=>e;puts e.message;end;puts a
a=[1,2];r=a.map!{|v|begin;a.clear;break 31;ensure;puts 'empty-break';end};puts r,a.length
""";
 private const string arguments="""
def arg;puts 'arg';1;end
a=[1];begin;a.map!(arg){raise 'block'};rescue ArgumentError=>x;puts x.message;end
begin;a.collect!(1,2);rescue ArgumentError=>x;puts x.message;end
begin;a.map!(k:1);rescue ArgumentError=>x;puts x.message;end
puts a.map!(**{}){|v|v};puts a.collect!(**{}).size
""";
 private const string bypass="""
class Array
 def each;raise 'each';end
 def [];raise 'aref';end
 def []=(*args);raise 'aset';end
 def length;raise 'length';end
 def size;raise 'size';end
 def <<(v);raise 'push';end
 def replace(*args);raise 'replace';end
end
class << Array;def new;raise 'new';end;end
puts [1,2].map!{|v|v+2};puts [3].collect!{|v|v+1};puts [1,2].map!.size
""";
 private const string enumerator="""
a=[1,2];e=a.map!;f=a.collect!;puts e.class,f.class,e.size,f.size,e.each.equal?(e);a<<3;puts e.size,f.size
r=e.each{|v|v+2};puts r;g=e.each(9);k=g.each(10);puts g.class,g.size,k.size,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def map!(x=17,y=19);puts 'live-map!',x,y;yield [31,37];41;end
 def collect!;puts 'live-collect!';yield 43;47;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :map!
 private :collect!
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|v|puts v};puts g.each{|v|puts v};puts k.each{|v|puts v};puts g.size
""";
 private const string dispatch="""
module MapPrefix;def map!;puts 'prefix-map!';super;end;def collect!;puts 'prefix-collect!';super;end;end
class Array;prepend MapPrefix;end
puts [1].map!{|v|v+1};puts [2].collect!{|v|v+1}
a=[1];e=a.map!;f=a.collect!
class Array;def map!;puts 'override-map!';yield 7;11;end;private :map!;end
puts e.each{|v|puts v};puts f.each{|v|v};begin;a.map!{};rescue NoMethodError;puts 'private';end
class << a;def collect!;puts 'single-collect!';yield 17;19;end;end;puts f.each{|v|puts v}
""";
 private const string lifetime="""
a=[1];e=a.map!
class << a;def map!;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class ScopeMap;def self_run(e);e.each{|v|return v};end;end
class << a;def map!;yield 43;end;end;puts ScopeMap.new.self_run(e)
""";
 private const string frozen="""
[[],[1,2],[nil,false]].each do |seed|
 $a=[];seed.each{|v|$a<<v};host_freeze_map_bang
 puts $a.map!.size,$a.collect!.size
 begin;$a.map!(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
 begin;$a.map!{raise 'callback'};rescue FrozenError=>e;puts e.class,e.message;end
 begin;$a.collect!{raise 'callback'};rescue FrozenError=>e;puts e.class,e.message;end
 e=$a.collect!;begin;e.each{|v|raise 'callback'};rescue FrozenError=>e;puts e.class,e.message;end
end
$a=[1,2,3];begin;$a.map!{|v|puts v;host_freeze_map_bang if v==2;v+10};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];i=0;begin;$a.collect!{|v|i=i+1;$a.clear if i==3;host_freeze_map_bang if i==3;v+10};rescue FrozenError=>e;puts e.class,e.message;end;puts $a.length
$a=[1,2];r=$a.map!{|v|host_freeze_map_bang;break 37};puts r,$a
$a=[1,2];begin;$a.map!{|v|host_freeze_map_bang;raise 'callback-error'};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1];begin;$a.map!{|v|host_freeze_map_bang;next 7};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
""";
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedCallsRemainLive(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  void Run(string source){using var p=runtime.PrepareBytecode(source,useJson:json);p.Execute();}
  Run("$a=[1];$e=$a.map!;$f=$a.collect!");
  using var prepared=runtime.PrepareBytecode("puts $a.map!{|v|v+1};puts $f.each{|v|v+2};puts $e.size",useJson:json);
  prepared.Execute();Run("class Array;def map!;puts 'late';yield 7;11;end;end");prepared.Execute();
  Run("class Array;private :map!;end");Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
  Run("puts $e.each{|v|puts v}");
  Assert.Equal("2\n4\n1\nlate\n11\n6\n1\nlate\n7\n11\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void InitialDetachPreservesExternalStorageMetadataAndPayload(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);
  var globals=Globals(runtime);
  void Run(string source){using var p=runtime.PrepareBytecode(source,useJson:json);p.Execute();}
  Run("class MapBangSub < Array;end;$sub=MapBangSub;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false];$empty=[]");
  var type=Reference(globals["$seed"]!).GetType();
  var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var owns=type.GetField("ownsBuffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var ctor=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single();
  var value=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
  var key=Reference(globals["$key"]!);var keyFields=key.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var cache=keyFields.Select(f=>f.GetValue(key)).ToArray();
  foreach(var empty in new[]{false,true})
  foreach(var owned in new[]{false,true})
  foreach(var action in new[]{"identity","break","raise"})
  {
   var external=(Array)((Array)buffer.GetValue(Reference(globals[empty?"$empty":"$seed"]!))!).Clone();
   var before=external.Cast<object>().ToArray();var a=ctor.Invoke([Reference(globals["$sub"]!),external]);globals["$a"]=value.Invoke(null,[a]);
   if(owned)Run("$a.push(7,8,9,10,11,12,13,14);$a.pop(8)");
   Run("class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed");
   var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(a)).ToArray();
   var original=buffer.GetValue(a);
   Install(runtime,"host_map_bang_probe",()=>{
    Assert.True((bool)owns.GetValue(a)!);if(!owned)Assert.NotSame(original,buffer.GetValue(a));
    Assert.Equal(before,external.Cast<object>().ToArray());
   });
   if(action=="identity")Run("$r=$a.map!{|v|host_map_bang_probe;v};raise 'result' unless $r.equal?($a)");
   else if(action=="break")Run("$r=$a.collect!{|v|host_map_bang_probe;break 19}");
   else Run("begin;$a.map!{|v|host_map_bang_probe;raise 'stop'};rescue RuntimeError;end");
   Assert.True((bool)owns.GetValue(a)!);if(!owned)Assert.NotSame(original,buffer.GetValue(a));
   Assert.Equal(before,external.Cast<object>().ToArray());Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());
   Run("raise 'meta' unless $a.class==MapBangSub && $a.marker==17;raise 'contents' unless $a=="+(empty?"[]":"[$key,nil,false]"));
   Assert.Equal(cache,keyFields.Select(f=>f.GetValue(key)).ToArray());
   var storage=(Array)buffer.GetValue(a)!;var count=(int)type.GetProperty("Count")!.GetValue(a)!;
   for(var i=count;i<storage.Length;i++){var slot=storage.GetValue(i)!;Assert.True((bool)slot.GetType().GetProperty("IsUnset")!.GetValue(slot)!);}
  }
 }
 [ThreadStatic]private static Action? hostAction;
 private static T Callback<T>(T receiver,ReadOnlySpan<T> arguments){hostAction!();return receiver;}
 private static void Install(RubyInterpreter runtime,string name,Action action)
 {
  hostAction=action;var objectClass=typeof(RubyInterpreter).GetField("objectClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  var define=objectClass.GetType().GetMethod("DefineMethod",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var assembly=typeof(RubyInterpreter).Assembly;
  var callback=Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!,typeof(ArrayMapBangTests).GetMethod(nameof(Callback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
  define.Invoke(objectClass,[name,Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
