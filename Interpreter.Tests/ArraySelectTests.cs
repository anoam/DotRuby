using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArraySelectTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "94f15d0e37311c7cf761f2a3f8bf86819de215764dc839f8a318096b1867cdd7", json, optimize, exits];
   yield return ["nonbang", nonbang, "6855a4643fd7c992efdeb7a4de68d8b757c33fbae5b6882bb0f3b78fd4112dcd", json, optimize, exits];
   yield return ["bang", bang, "2674ee5c7bbddec87e37509a8b3bad9488af4232b0de51a3ab6793591cee8411", json, optimize, exits];
   yield return ["control", control, "8a97a8a2d8df8ec0b227dfa31024332f4e807702d244ed54059ea67ff6ff6c27", json, optimize, exits];
   yield return ["frozen", frozen, "9603423a7071b71523d2ede54c969e4ae996d940c614797791eb02d7a46fc057", json, optimize, exits];
   yield return ["arguments", arguments, "d57dfe25f0572c48343bde6c7ccc34ca70f118315bfb590d27ddee406fe067e5", json, optimize, exits];
   yield return ["bypass", bypass, "764ff5fbd23bd18c56c0a1057cb5e2db886df1ac09107387c382e8b2965d508c", json, optimize, exits];
   yield return ["enumerator", enumerator, "9d5ea0940255ff859fe31922e4367e72311f843e89d0e2ce3784552396a6cd7f", json, optimize, exits];
   yield return ["dispatch", dispatch, "c57588ecde26762c7f81171224fed40cace7991119a34438a6ef983ff122c932", json, optimize, exits];
   yield return ["lifetime", lifetime, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["argumentsbang", argumentsbang, "e4832ae3b63c4068f7ffd9098548a1947c42f034c4de06650708cbc13de80356", json, optimize, exits];
   yield return ["bypassbang", bypassbang, "e90a6258ec32d3b22a38bdf26c0c7ce28756e8e04152a324e474c4a9b1fcc102", json, optimize, exits];
   yield return ["enumeratorbang", enumeratorbang, "cdf9bb4f21959d4516c07dc8fa3e15bb53257b8aef743534b6eb36c21da918d4", json, optimize, exits];
   yield return ["dispatchbang", dispatchbang, "b617750ce651f5161320adbe282b440e41e1e1156009f85233bb5fd3c5c920cc", json, optimize, exits];
   yield return ["lifetimebang", lifetimebang, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  if(name=="frozen")Install(runtime,"host_freeze_select",()=>{
   var a=Reference(Globals(runtime)["$a"]!);a.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true);
  });
  using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string basic="""
a=[1,nil,false,0,[],[2,3]];r=a.select{|x|x};puts r.class,r.equal?(a),r.length,r[0],r[1],r[2].equal?(a[4]),r[3].equal?(a[5]);puts a.length
puts [].filter{raise 'empty'}.class
puts [1,2,3].filter{|v|v>1};puts [1,2,3].select!{|v|v>1};puts [1].filter!{|v|true}.nil?;puts [].select!{}.nil?
r=[[1,2],[3],[nil,false]].select{|a,b,c|puts a,b,c;a};puts r.length
a=[];a<<a;r=a.select{|v|true};puts r[0].equal?(a)
a=[nil,false,0];r=a.select!{|v|v};puts r.equal?(a),a
""";
 private const string nonbang="""
a=[1,2];r=a.select{|v|a[0]=9 if v==1;true};puts r,a
a=[1,2,3];r=a.filter{|v|a.clear;true};puts r.length,r[0].nil?,a.length
a=[1,2,3];r=a.select{|v|a.shift if v==1;true};puts r,a
a=[1,2];r=a.filter{|v|a<<3 if v==1;v>1};puts r,a
a=[1,2];r=a.select{|v|a.replace([7,8,9]) if v==1;true};puts r,a
a=[1,2];r=a.select{|v|a.select!{|x|x>1} if v==1;true};puts r,a
""";
 private const string bang="""
a=[1,2,3,4];r=a.select!{|v|v>2};puts r.equal?(a),a
a=[1,2,3];r=a.select!{|v|a[0]=9 if v==1;a[1]=8 if v==2;v>1};puts r.equal?(a),a
a=[1,2,3,4];r=a.filter!{|v|a.shift if v==2;v>1};puts r.class,a
a=[1,2,3];r=a.select!{|v|a.clear if v==2;v>1};puts r.equal?(a),a
a=[1,2,3,4];i=0;r=a.filter!{|v|i=i+1;a.clear if i==4;i>1};puts r.equal?(a),a,a[0].nil?,a[1].nil?
a=[1,2];r=a.select!{|v|a<<3 if v==1;v>1};puts r.equal?(a),a
a=[1,2];r=a.filter!{|v|a.replace([7,8,9]) if v==1;v>1};puts r.equal?(a),a
a=[1,2,3];r=a.select!{|v|a.clear;true};puts r.nil?,a.length
a=[1,2];r=a.select!{|v|a[0]=9 if v==1;true};puts r.nil?,a
a=[1,2,3];r=a.select!{|v|a.select!{|x|true} if v==2;v>1};puts r.equal?(a),a
""";
 private const string control="""
a=[1,2,3,4];r=a.select!{|v|begin;break 23 if v==3;v>1;ensure;puts 'ensure-break';end};puts r,a
a=[1,2,3,4];begin;a.filter!{|v|a<<9 if v==3;raise 'stop' if v==3;v>1};rescue RuntimeError=>e;puts e.message;end;puts a
class ReturnSelect;def run(a);a.select!{|v|begin;return 29 if v==3;v>1;ensure;puts 'ensure-return';end};end;end;a=[1,2,3,4];puts ReturnSelect.new.run(a);puts a
a=[1,2,3];r=a.filter!{|v|next false if v==1;true};puts r.equal?(a),a
a=[1,2,3];i=0;r=a.select!{|v|i=i+1;if i==2;a[1]=9;redo;end;puts v;v>1};puts r.equal?(a),a,i
a=[1,2,3];begin;a.select!{|v|a.clear if v==2;raise 'clear' if v==2;false};rescue RuntimeError=>e;puts e.message;end;puts a.length
a=[1,2];r=a.select{|v|a.clear;break 37};puts r,a.length
""";
 private const string frozen="""
[[],[1,2]].each do |seed|
 $a=seed;host_freeze_select;puts $a.select.size,$a.filter.size,$a.select!.size,$a.filter!.size
 puts $a.select{|v|true},$a.filter{|v|false}
 begin;$a.select!(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
 begin;$a.select!{raise 'block'};rescue FrozenError=>e;puts e.class,e.message;end
 begin;$a.filter!.each{raise 'block'};rescue FrozenError=>e;puts e.class,e.message;end
end
$a=[1,2];r=$a.select!{|v|host_freeze_select;true};puts r.nil?,$a
$a=[1,2];begin;$a.select!{|v|host_freeze_select;false};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;$a.filter!{|v|host_freeze_select if v==2;v>1};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;$a.select!{|v|if v==3;host_freeze_select;raise 'callback';end;v>1};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;r=$a.select!{|v|if v==3;host_freeze_select;break 41;end;v>1};puts r;rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2];r=$a.select!{|v|host_freeze_select;break 43};puts r,$a
$a=[1,2];begin;$a.select!{|v|host_freeze_select;raise 'first';};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1,2];r=$a.filter!{|v|$a.clear;host_freeze_select;false};puts r.equal?($a),$a.length
""";
 private const string arguments="""
def arg;puts 'arg';1;end
a=[1];begin;a.select(arg){raise 'block'};rescue ArgumentError=>x;puts x.message;end
begin;a.filter(1,2);rescue ArgumentError=>x;puts x.message;end
begin;a.select(k:1);rescue ArgumentError=>x;puts x.message;end
puts a.select(**{}){|v|v};puts a.filter(**{}).size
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
puts [1,2].select{|v|v+2};puts [3].filter{|v|v+1};puts [1,2].select.size
""";
 private const string enumerator="""
a=[1,2];e=a.select;f=a.filter;puts e.class,f.class,e.size,f.size,e.each.equal?(e);a<<3;puts e.size,f.size
r=e.each{|v|v+2};puts r;g=e.each(9);k=g.each(10);puts g.class,g.size,k.size,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def select(x=17,y=19);puts 'live-select',x,y;yield [31,37];41;end
 def filter;puts 'live-filter';yield 43;47;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :select
 private :filter
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|v|puts v};puts g.each{|v|puts v};puts k.each{|v|puts v};puts g.size
""";
 private const string dispatch="""
module MapPrefix;def select;puts 'prefix-select';super;end;def filter;puts 'prefix-filter';super;end;end
class Array;prepend MapPrefix;end
puts [1].select{|v|v+1};puts [2].filter{|v|v+1}
a=[1];e=a.select;f=a.filter
class Array;def select;puts 'override-select';yield 7;11;end;private :select;end
puts e.each{|v|puts v};puts f.each{|v|v};begin;a.select{};rescue NoMethodError;puts 'private';end
class << a;def filter;puts 'single-filter';yield 17;19;end;end;puts f.each{|v|puts v}
""";
 private const string lifetime="""
a=[1];e=a.select
class << a;def select;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class ScopeMap;def self_run(e);e.each{|v|return v};end;end
class << a;def select;yield 43;end;end;puts ScopeMap.new.self_run(e)
""";
 private const string argumentsbang="""
def arg;puts 'arg';1;end
a=[1];begin;a.select!(arg){raise 'block'};rescue ArgumentError=>x;puts x.message;end
begin;a.filter!(1,2);rescue ArgumentError=>x;puts x.message;end
begin;a.select!(k:1);rescue ArgumentError=>x;puts x.message;end
puts a.select!(**{}){|v|v};puts a.filter!(**{}).size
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
puts [1,2].select!{|v|v+2};puts [3].filter!{|v|v+1};puts [1,2].select!.size
""";
 private const string enumeratorbang="""
a=[1,2];e=a.select!;f=a.filter!;puts e.class,f.class,e.size,f.size,e.each.equal?(e);a<<3;puts e.size,f.size
r=e.each{|v|v+2};puts r;g=e.each(9);k=g.each(10);puts g.class,g.size,k.size,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def select!(x=17,y=19);puts 'live-select!',x,y;yield [31,37];41;end
 def filter!;puts 'live-filter!';yield 43;47;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :select!
 private :filter!
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|v|puts v};puts g.each{|v|puts v};puts k.each{|v|puts v};puts g.size
""";
 private const string dispatchbang="""
module MapPrefix;def select!;puts 'prefix-select!';super;end;def filter!;puts 'prefix-filter!';super;end;end
class Array;prepend MapPrefix;end
puts [1].select!{|v|v+1};puts [2].filter!{|v|v+1}
a=[1];e=a.select!;f=a.filter!
class Array;def select!;puts 'override-select!';yield 7;11;end;private :select!;end
puts e.each{|v|puts v};puts f.each{|v|v};begin;a.select!{};rescue NoMethodError;puts 'private';end
class << a;def filter!;puts 'single-filter!';yield 17;19;end;end;puts f.each{|v|puts v}
""";
 private const string lifetimebang="""
a=[1];e=a.select!
class << a;def select!;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class ScopeMap;def self_run(e);e.each{|v|return v};end;end
class << a;def select!;yield 43;end;end;puts ScopeMap.new.self_run(e)
""";
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedAllFourNamesRemainIndependent(bool json)
 {
  foreach(var name in new[]{"select","filter","select!","filter!"})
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
  Run("class SelectSource < Array;end;$sub=SelectSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
  var seed=Reference(globals["$seed"]!);var type=seed.GetType();
  var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var external=(Array)((Array)buffer.GetValue(seed)!).Clone();var slots=external.Cast<object>().ToArray();
  var a=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),external]);
  globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[a]);
  Run("class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed");
  type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true);
  var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(a)).ToArray();
  var key=Reference(globals["$key"]!);var cacheFields=key.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var cache=cacheFields.Select(f=>f.GetValue(key)).ToArray();
  Run("$r=$a.filter{|v|true};raise 'base' unless $r.class==Array;raise 'identity' unless $r[0].equal?($key);raise 'fresh' if $r.equal?($a);$r<<7;raise 'source' unless $a.length==3 && $a.marker==17");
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
  Run("class SelectSub < Array;end;$sub=SelectSub;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false];$empty=[]");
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
   Install(runtime,"host_select_probe",()=>{
    Assert.True((bool)owns.GetValue(a)!);if(!owned)Assert.NotSame(original,buffer.GetValue(a));
    Assert.Equal(before,external.Cast<object>().ToArray());
   });
   if(action=="identity")Run("$r=$a.select!{|v|host_select_probe;true};raise 'result' unless $r.nil?");
   else if(action=="break")Run("$r=$a.filter!{|v|host_select_probe;break 19}");
   else Run("begin;$a.select!{|v|host_select_probe;raise 'stop'};rescue RuntimeError;end");
   Assert.True((bool)owns.GetValue(a)!);if(!owned)Assert.NotSame(original,buffer.GetValue(a));
   Assert.Equal(before,external.Cast<object>().ToArray());Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());
   Run("raise 'meta' unless $a.class==SelectSub && $a.marker==17;raise 'contents' unless $a=="+(empty?"[]":"[$key,nil,false]"));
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
  var callback=Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!,typeof(ArraySelectTests).GetMethod(nameof(Callback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
  define.Invoke(objectClass,[name,Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
