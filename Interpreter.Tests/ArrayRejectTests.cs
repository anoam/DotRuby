using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayRejectTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["nonbang", nonbang, "83b4f749578a34c42963c64f479370226c1aaf37b9c3c4d6365dd5172e5cfbca", json, optimize, exits];
   yield return ["bang", bang, "8f222d8daff7eea50a43c3bbc0626ff2b4481c2d4626b2ac95eda72976d89c40", json, optimize, exits];
   yield return ["control", control, "2826b85e6b33643ce3568dc967ced3cb61c2fe9bd97d0afe898f7b3715bde6c3", json, optimize, exits];
   yield return ["frozen", frozen, "5a8349d283032a11912590d870c4b448758e53b877bc241674320bc6fc809861", json, optimize, exits];
   yield return ["arguments", arguments, "97931bd9dd65f5da68bcb5b939a3a86e29adf20c0c01bf914049cde0ec8ac979", json, optimize, exits];
   yield return ["bypass", bypass, "751f43ef30ddf4d6c674a46de13ceb7c92008fe3a8b8f71cf49b291112dc120b", json, optimize, exits];
   yield return ["enumerator", enumerator, "ddc39ebd1b0e36950d47dff59bb40aaa20d0feff7955a02828ec7e505f7c37ed", json, optimize, exits];
   yield return ["dispatch", dispatch, "fa11448504d4efbacbf53d3c92913965667fa80337f2e840b66d7fcd7874faae", json, optimize, exits];
   yield return ["lifetime", lifetime, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["argumentsbang", argumentsbang, "942928d61ed44d84281c34aba198cc564dbb1d03312917c0a38a3522bfc6159c", json, optimize, exits];
   yield return ["bypassbang", bypassbang, "ac01d162df437d8a5943a8439e00c15b7294f28ac05e06421ee0bcd878f61079", json, optimize, exits];
   yield return ["enumeratorbang", enumeratorbang, "ef64a2fc216a8bfe6c455f0238f050656fb7c9b92b2f91753fdb52360f1503d6", json, optimize, exits];
   yield return ["dispatchbang", dispatchbang, "38dbfa95e7571727243f357c7adc5cdd535403625446444472573acad6b5b515", json, optimize, exits];
   yield return ["lifetimebang", lifetimebang, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["basic", basic, "83b4dd99ea57518de0b2bc280603e57471433984924c62a1a8e4ac476876b1e6", json, optimize, exits];
   yield return ["captured", captured, "bfd1ad2fa7423ae86a3fae532aa16af74c38c7858599b8026afc7404eee9a76c", json, optimize, exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  if(name=="frozen")Install(runtime,"host_freeze_reject",()=>{
   var a=Reference(Globals(runtime)["$a"]!);a.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true);
  });
  using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string nonbang="""
a=[1,2];r=a.reject{|v|a[0]=9 if v==1;true};puts r,a
a=[1,2,3];r=a.select{|v|a.clear;true};puts r.length,r[0].nil?,a.length
a=[1,2,3];r=a.reject{|v|a.shift if v==1;true};puts r,a
a=[1,2];r=a.select{|v|a<<3 if v==1;v>1};puts r,a
a=[1,2];r=a.reject{|v|a.replace([7,8,9]) if v==1;true};puts r,a
a=[1,2];r=a.reject{|v|a.reject!{|x|x>1} if v==1;true};puts r,a
""";
 private const string bang="""
a=[1,2,3,4];r=a.reject!{|v|v<3};puts r.equal?(a),a
a=[1,2,3];r=a.reject!{|v|a[0]=9 if v==1;a[1]=8 if v==2;v<2};puts r.equal?(a),a
a=[1,2,3,4];r=a.select!{|v|a.shift if v==2;v<2};puts r.class,a
a=[1,2,3];r=a.reject!{|v|a.clear if v==2;v<2};puts r.equal?(a),a
a=[1,2,3,4];i=0;r=a.select!{|v|i=i+1;a.clear if i==4;i<2};puts r.equal?(a),a,a[0].nil?,a[1].nil?
a=[1,2];r=a.reject!{|v|a<<3 if v==1;v<2};puts r.equal?(a),a
a=[1,2];r=a.select!{|v|a.replace([7,8,9]) if v==1;v<2};puts r.equal?(a),a
a=[1,2,3];r=a.reject!{|v|a.clear;false};puts r.nil?,a.length
a=[1,2];r=a.reject!{|v|a[0]=9 if v==1;false};puts r.nil?,a
a=[1,2,3];r=a.reject!{|v|a.reject!{|x|true} if v==2;v<2};puts r.equal?(a),a
""";
 private const string control="""
a=[1,2,3,4];r=a.reject!{|v|begin;break 23 if v==3;v<2;ensure;puts 'ensure-break';end};puts r,a
a=[1,2,3,4];begin;a.select!{|v|a<<9 if v==3;raise 'stop' if v==3;v<2};rescue RuntimeError=>e;puts e.message;end;puts a
class ReturnSelect;def run(a);a.reject!{|v|begin;return 29 if v==3;v<2;ensure;puts 'ensure-return';end};end;end;a=[1,2,3,4];puts ReturnSelect.new.run(a);puts a
a=[1,2,3];r=a.select!{|v|next false if v==1;true};puts r.equal?(a),a
a=[1,2,3];i=0;r=a.reject!{|v|i=i+1;if i==2;a[1]=9;redo;end;puts v;v<2};puts r.equal?(a),a,i
a=[1,2,3];begin;a.reject!{|v|a.clear if v==2;raise 'clear' if v==2;false};rescue RuntimeError=>e;puts e.message;end;puts a.length
a=[1,2];r=a.reject{|v|a.clear;break 37};puts r,a.length
""";
 private const string frozen="""
[[],[1,2]].each do |seed|
 $a=seed;host_freeze_reject;puts $a.reject.size,$a.select.size,$a.reject!.size,$a.select!.size
 puts $a.reject{|v|true},$a.select{|v|false}
 begin;$a.reject!(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
 begin;$a.reject!{raise 'block'};rescue FrozenError=>e;puts e.class,e.message;end
 begin;$a.select!.each{raise 'block'};rescue FrozenError=>e;puts e.class,e.message;end
end
$a=[1,2];r=$a.reject!{|v|host_freeze_reject;false};puts r.nil?,$a
$a=[1,2];begin;$a.reject!{|v|host_freeze_reject;true};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;$a.select!{|v|host_freeze_reject if v==2;v<2};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;$a.reject!{|v|if v==3;host_freeze_reject;raise 'callback';end;v<2};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;r=$a.reject!{|v|if v==3;host_freeze_reject;break 41;end;v<2};puts r;rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2];r=$a.reject!{|v|host_freeze_reject;break 43};puts r,$a
$a=[1,2];begin;$a.reject!{|v|host_freeze_reject;raise 'first';};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1,2];r=$a.select!{|v|$a.clear;host_freeze_reject;false};puts r.equal?($a),$a.length
""";
 private const string arguments="""
def arg;puts 'arg';1;end
a=[1];begin;a.reject(arg){raise 'block'};rescue ArgumentError=>x;puts x.message;end
begin;a.select(1,2);rescue ArgumentError=>x;puts x.message;end
begin;a.reject(k:1);rescue ArgumentError=>x;puts x.message;end
puts a.reject(**{}){|v|v};puts a.select(**{}).size
""";
 private const string bypass="""
class Array
 def each;raise 'each';end
 def [];raise 'aref';end
 def length;raise 'length';end
 def size;raise 'size';end
 def <<(v);raise 'push';end
end
class << Array;def new;raise 'new';end;end
puts [1,2].reject{|v|v+2};puts [3].select{|v|v+1};puts [1,2].reject.size
""";
 private const string enumerator="""
a=[1,2];e=a.reject;f=a.select;puts e.class,f.class,e.size,f.size,e.each.equal?(e);a<<3;puts e.size,f.size
r=e.each{|v|v+2};puts r;g=e.each(9);k=g.each(10);puts g.class,g.size,k.size,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def reject(x=17,y=19);puts 'live-reject',x,y;yield [31,37];41;end
 def select;puts 'live-select';yield 43;47;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :reject
 private :select
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|v|puts v};puts g.each{|v|puts v};puts k.each{|v|puts v};puts g.size
""";
 private const string dispatch="""
module MapPrefix;def reject;puts 'prefix-reject';super;end;def select;puts 'prefix-select';super;end;end
class Array;prepend MapPrefix;end
puts [1].reject{|v|v+1};puts [2].select{|v|v+1}
a=[1];e=a.reject;f=a.select
class Array;def reject;puts 'override-reject';yield 7;11;end;private :reject;end
puts e.each{|v|puts v};puts f.each{|v|v};begin;a.reject{};rescue NoMethodError;puts 'private';end
class << a;def select;puts 'single-select';yield 17;19;end;end;puts f.each{|v|puts v}
""";
 private const string lifetime="""
a=[1];e=a.reject
class << a;def reject;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class ScopeMap;def self_run(e);e.each{|v|return v};end;end
class << a;def reject;yield 43;end;end;puts ScopeMap.new.self_run(e)
""";
 private const string argumentsbang="""
def arg;puts 'arg';1;end
a=[1];begin;a.reject!(arg){raise 'block'};rescue ArgumentError=>x;puts x.message;end
begin;a.select!(1,2);rescue ArgumentError=>x;puts x.message;end
begin;a.reject!(k:1);rescue ArgumentError=>x;puts x.message;end
puts a.reject!(**{}){|v|v};puts a.select!(**{}).size
""";
 private const string bypassbang="""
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
puts [1,2].reject!{|v|v+2};puts [3].select!{|v|v+1};puts [1,2].reject!.size
""";
 private const string enumeratorbang="""
a=[1,2];e=a.reject!;f=a.select!;puts e.class,f.class,e.size,f.size,e.each.equal?(e);a<<3;puts e.size,f.size
r=e.each{|v|v+2};puts r;g=e.each(9);k=g.each(10);puts g.class,g.size,k.size,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def reject!(x=17,y=19);puts 'live-reject!',x,y;yield [31,37];41;end
 def select!;puts 'live-select!';yield 43;47;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :reject!
 private :select!
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|v|puts v};puts g.each{|v|puts v};puts k.each{|v|puts v};puts g.size
""";
 private const string dispatchbang="""
module MapPrefix;def reject!;puts 'prefix-reject!';super;end;def select!;puts 'prefix-select!';super;end;end
class Array;prepend MapPrefix;end
puts [1].reject!{|v|v+1};puts [2].select!{|v|v+1}
a=[1];e=a.reject!;f=a.select!
class Array;def reject!;puts 'override-reject!';yield 7;11;end;private :reject!;end
puts e.each{|v|puts v};puts f.each{|v|v};begin;a.reject!{};rescue NoMethodError;puts 'private';end
class << a;def select!;puts 'single-select!';yield 17;19;end;end;puts f.each{|v|puts v}
""";
 private const string lifetimebang="""
a=[1];e=a.reject!
class << a;def reject!;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class ScopeMap;def self_run(e);e.each{|v|return v};end;end
class << a;def reject!;yield 43;end;end;puts ScopeMap.new.self_run(e)
""";
 private const string basic="""
a=[1,nil,false,0,[],[2,3]];r=a.reject{|x|x};puts r.class,r.equal?(a),r.length,r[0].nil?,r[1]==false,a.length
puts [].reject{raise 'empty'}.class
puts [1,2,3].reject{|v|v>1};puts [1,2,3].reject!{|v|v>1};puts [1].reject!{|v|false}.nil?;puts [].reject!{}.nil?
r=[[1,2],[3],[nil,false]].reject{|a,b,c|puts a,b,c;a};puts r.length
a=[];a<<a;r=a.reject{|v|false};puts r[0].equal?(a)
a=[nil,false,0];r=a.reject!{|v|v};puts r.equal?(a),a
class FalseHook;def !;raise 'bang hook';end;end
x=FalseHook.new;puts [1].reject{|v|x}.length;puts [1].reject!{|v|x}.length
""";
 private const string captured="""
a=[1,2];r=a.reject{|v|a[0]=9 if v==1;false};puts r,a
a=[1,2,3];r=a.reject{|v|a.clear;false};puts r,a
a=[1,2,3];r=a.reject{|v|a.shift if v==1;false};puts r,a
a=[1,2];r=a.reject{|v|a<<3 if v==1;v<2};puts r,a
a=[1,2];r=a.reject{|v|a.replace([7,8,9]) if v==1;false};puts r,a
a=[1,2,3];r=a.reject{|v|a.reject!{|x|x<2} if v==1;false};puts r,a
""";
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedRejectNamesRemainIndependent(bool json)
 {
  foreach(var name in new[]{"reject","reject!"})
  {
   using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
   void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
   Run("$a=[1,2];$e=$a."+name);
   using var call=runtime.PrepareBytecode("$a."+name+"{|v|v>1}",useJson:json);
   call.Execute();
   Run("class Array;def "+name+";puts 'late';yield 7;11;end;end");call.Execute();
   Run("class Array;private :"+name+";end");Assert.Throws<RubyRaisedException>(()=>call.Execute());
   Run("puts $e.each{|v|puts v}");Assert.Equal("late\nlate\n7\n11\n",output.ToString());
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void NonbangPreservesBorrowedFrozenSubclassAndFreshResult(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class RejectSource < Array;end;$sub=RejectSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
  var seed=Reference(globals["$seed"]!);var type=seed.GetType();
  var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var external=(Array)((Array)buffer.GetValue(seed)!).Clone();var slots=external.Cast<object>().ToArray();
  var a=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),external]);
  globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[a]);
  Run("class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed");
  type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true);
  var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(a)).ToArray();
  var key=Reference(globals["$key"]!);var cacheFields=key.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var cache=cacheFields.Select(f=>f.GetValue(key)).ToArray();
  Run("$r=$a.reject{|v|false};raise 'base' unless $r.class==Array;raise 'identity' unless $r[0].equal?($key);raise 'fresh' if $r.equal?($a);$r<<7;raise 'source' unless $a.length==3 && $a.marker==17");
  Assert.Same(external,buffer.GetValue(a));Assert.Equal(slots,external.Cast<object>().ToArray());Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  var result=Reference(globals["$r"]!);Assert.False((bool)type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(result)!);
  var ivars=fields.Single(f=>f.Name=="instanceVariables");Assert.Null(ivars.GetValue(result));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void InitialDetachPreservesExternalStorageMetadataAndPayload(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);
  var globals=Globals(runtime);
  void Run(string source){using var p=runtime.PrepareBytecode(source,useJson:json);p.Execute();}
  Run("class RejectSub < Array;end;$sub=RejectSub;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false];$empty=[]");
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
   Install(runtime,"host_reject_probe",()=>{
    Assert.True((bool)owns.GetValue(a)!);if(!owned)Assert.NotSame(original,buffer.GetValue(a));
    Assert.Equal(before,external.Cast<object>().ToArray());
   });
   if(action=="identity")Run("$r=$a.reject!{|v|host_reject_probe;false};raise 'result' unless $r.nil?");
   else if(action=="break")Run("$r=$a.reject!{|v|host_reject_probe;break 19}");
   else Run("begin;$a.reject!{|v|host_reject_probe;raise 'stop'};rescue RuntimeError;end");
   Assert.True((bool)owns.GetValue(a)!);if(!owned)Assert.NotSame(original,buffer.GetValue(a));
   Assert.Equal(before,external.Cast<object>().ToArray());Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());
   Run("raise 'meta' unless $a.class==RejectSub && $a.marker==17;raise 'contents' unless $a=="+(empty?"[]":"[$key,nil,false]"));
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
  var callback=Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!,typeof(ArrayRejectTests).GetMethod(nameof(Callback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
  define.Invoke(objectClass,[name,Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
