using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayKeepDeleteIfTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["keep_if_bang", keep_if_bang, "e279d9f7d74cbc73a8ed773d1a1cfdccec14a1e5a68de7c720426fa2cd3137b5", json, optimize, exits];
   yield return ["keep_if_control", keep_if_control, "606d632226fac37ba95f78f910246ff0d17d1a9b9c16190e85a11a389cb85320", json, optimize, exits];
   yield return ["keep_if_frozen", keep_if_frozen, "6ee7ab610006b376d03bb3f32a428156723d8a9f0650a591e7965cd0546443dc", json, optimize, exits];
   yield return ["keep_if_argumentsbang", keep_if_argumentsbang, "d57dfe25f0572c48343bde6c7ccc34ca70f118315bfb590d27ddee406fe067e5", json, optimize, exits];
   yield return ["keep_if_bypassbang", keep_if_bypassbang, "4a1ad737f99cef0b2fd9575aa63bc4c4664152f4c3ff5c1e2a4807cf6db61108", json, optimize, exits];
   yield return ["keep_if_enumeratorbang", keep_if_enumeratorbang, "1344b1d3ba668cdc028257e1d96632ff973b851f80abe54c7fa52b2bd8eec639", json, optimize, exits];
   yield return ["keep_if_dispatchbang", keep_if_dispatchbang, "2be6a483a5fc6460a55ea7871271bd6e5a414897e78b0da0b9db2b772d60e277", json, optimize, exits];
   yield return ["keep_if_lifetimebang", keep_if_lifetimebang, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["keep_if_basic", keep_if_basic, "9db56b56bbea858947f15fd5d52ec506bf86bbf875b47ee0961d898971d1622b", json, optimize, exits];
   yield return ["keep_if_captured", keep_if_captured, "01f9b4cdbfeaf7b4dd6bb45d6ada3bb874d2f907493fc82dc635c9652ade748e", json, optimize, exits];
   yield return ["delete_if_bang", delete_if_bang, "8813f8358bc09b4d7924db9a9ebcd01a6be3fea5c29add1ecaf758eca6c71857", json, optimize, exits];
   yield return ["delete_if_control", delete_if_control, "2826b85e6b33643ce3568dc967ced3cb61c2fe9bd97d0afe898f7b3715bde6c3", json, optimize, exits];
   yield return ["delete_if_frozen", delete_if_frozen, "90efab5c1f3e098caa96f5da40783b1ebb455054020c37fb4d70cf3473e05522", json, optimize, exits];
   yield return ["delete_if_argumentsbang", delete_if_argumentsbang, "942928d61ed44d84281c34aba198cc564dbb1d03312917c0a38a3522bfc6159c", json, optimize, exits];
   yield return ["delete_if_bypassbang", delete_if_bypassbang, "751f43ef30ddf4d6c674a46de13ceb7c92008fe3a8b8f71cf49b291112dc120b", json, optimize, exits];
   yield return ["delete_if_enumeratorbang", delete_if_enumeratorbang, "8fc0c88d4deada16e745e8a27c452709fd600128e5b4f3bfce0f80ed335615a7", json, optimize, exits];
   yield return ["delete_if_dispatchbang", delete_if_dispatchbang, "792f515055aac4d2f9ba269c9b4d7f773b849d8ec395f23be9784ca3833082d4", json, optimize, exits];
   yield return ["delete_if_lifetimebang", delete_if_lifetimebang, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["delete_if_basic", delete_if_basic, "afcf74caac25b4fdaa7e6c67af2194d9aa9f147851e9fad94d0a01c5dca69d42", json, optimize, exits];
   yield return ["delete_if_captured", delete_if_captured, "01f9b4cdbfeaf7b4dd6bb45d6ada3bb874d2f907493fc82dc635c9652ade748e", json, optimize, exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  if(name.EndsWith("_frozen"))Install(runtime,"host_freeze_filter",()=>{var a=Reference(Globals(runtime)["$a"]!);a.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true);});
  using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string keep_if_bang="""
a=[1,2,3,4];r=a.keep_if{|v|v>2};puts r.equal?(a),a
a=[1,2,3];r=a.keep_if{|v|a[0]=9 if v==1;a[1]=8 if v==2;v>1};puts r.equal?(a),a
a=[1,2,3,4];r=a.delete_if{|v|a.shift if v==2;v>1};puts r.class,a
a=[1,2,3];r=a.keep_if{|v|a.clear if v==2;v>1};puts r.equal?(a),a
a=[1,2,3,4];i=0;r=a.delete_if{|v|i=i+1;a.clear if i==4;i>1};puts r.equal?(a),a,a[0].nil?,a[1].nil?
a=[1,2];r=a.keep_if{|v|a<<3 if v==1;v>1};puts r.equal?(a),a
a=[1,2];r=a.delete_if{|v|a.replace([7,8,9]) if v==1;v>1};puts r.equal?(a),a
a=[1,2,3];r=a.keep_if{|v|a.clear;true};puts r.nil?,a.length
a=[1,2];r=a.keep_if{|v|a[0]=9 if v==1;true};puts r.nil?,a
a=[1,2,3];r=a.keep_if{|v|a.keep_if{|x|true} if v==2;v>1};puts r.equal?(a),a
""";
 private const string keep_if_control="""
a=[1,2,3,4];r=a.keep_if{|v|begin;break 23 if v==3;v>1;ensure;puts 'ensure-break';end};puts r,a
a=[1,2,3,4];begin;a.delete_if{|v|a<<9 if v==3;raise 'stop' if v==3;v>1};rescue RuntimeError=>e;puts e.message;end;puts a
class ReturnSelect;def run(a);a.keep_if{|v|begin;return 29 if v==3;v>1;ensure;puts 'ensure-return';end};end;end;a=[1,2,3,4];puts ReturnSelect.new.run(a);puts a
a=[1,2,3];r=a.delete_if{|v|next false if v==1;true};puts r.equal?(a),a
a=[1,2,3];i=0;r=a.keep_if{|v|i=i+1;if i==2;a[1]=9;redo;end;puts v;v>1};puts r.equal?(a),a,i
a=[1,2,3];begin;a.keep_if{|v|a.clear if v==2;raise 'clear' if v==2;false};rescue RuntimeError=>e;puts e.message;end;puts a.length
a=[1,2];r=a.select{|v|a.clear;break 37};puts r,a.length
""";
 private const string keep_if_frozen="""
[[],[1,2]].each do |seed|
 $a=seed;host_freeze_filter;puts $a.select.size,$a.filter.size,$a.keep_if.size,$a.delete_if.size
 puts $a.select{|v|true},$a.filter{|v|false}
 begin;$a.keep_if(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
 begin;$a.keep_if{raise 'block'};rescue FrozenError=>e;puts e.class,e.message;end
 begin;$a.delete_if.each{raise 'block'};rescue FrozenError=>e;puts e.class,e.message;end
end
$a=[1,2];r=$a.keep_if{|v|host_freeze_filter;true};puts r.nil?,$a
$a=[1,2];begin;$a.keep_if{|v|host_freeze_filter;false};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;$a.delete_if{|v|host_freeze_filter if v==2;v>1};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;$a.keep_if{|v|if v==3;host_freeze_filter;raise 'callback';end;v>1};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;r=$a.keep_if{|v|if v==3;host_freeze_filter;break 41;end;v>1};puts r;rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2];r=$a.keep_if{|v|host_freeze_filter;break 43};puts r,$a
$a=[1,2];begin;$a.keep_if{|v|host_freeze_filter;raise 'first';};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1,2];r=$a.delete_if{|v|$a.clear;host_freeze_filter;false};puts r.equal?($a),$a.length
""";
 private const string keep_if_argumentsbang="""
def arg;puts 'arg';1;end
a=[1];begin;a.keep_if(arg){raise 'block'};rescue ArgumentError=>x;puts x.message;end
begin;a.delete_if(1,2);rescue ArgumentError=>x;puts x.message;end
begin;a.keep_if(k:1);rescue ArgumentError=>x;puts x.message;end
puts a.keep_if(**{}){|v|v};puts a.delete_if(**{}).size
""";
 private const string keep_if_bypassbang="""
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
puts [1,2].keep_if{|v|v+2};puts [3].delete_if{|v|v+1};puts [1,2].keep_if.size
""";
 private const string keep_if_enumeratorbang="""
a=[1,2];e=a.keep_if;f=a.delete_if;puts e.class,f.class,e.size,f.size,e.each.equal?(e);a<<3;puts e.size,f.size
r=e.each{|v|v+2};puts r;g=e.each(9);k=g.each(10);puts g.class,g.size,k.size,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def keep_if(x=17,y=19);puts 'live-keep_if',x,y;yield [31,37];41;end
 def delete_if;puts 'live-delete_if';yield 43;47;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :keep_if
 private :delete_if
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|v|puts v};puts g.each{|v|puts v};puts k.each{|v|puts v};puts g.size
""";
 private const string keep_if_dispatchbang="""
module MapPrefix;def keep_if;puts 'prefix-keep_if';super;end;def delete_if;puts 'prefix-delete_if';super;end;end
class Array;prepend MapPrefix;end
puts [1].keep_if{|v|v+1};puts [2].delete_if{|v|v+1}
a=[1];e=a.keep_if;f=a.delete_if
class Array;def keep_if;puts 'override-keep_if';yield 7;11;end;private :keep_if;end
puts e.each{|v|puts v};puts f.each{|v|v};begin;a.keep_if{};rescue NoMethodError;puts 'private';end
class << a;def delete_if;puts 'single-delete_if';yield 17;19;end;end;puts f.each{|v|puts v}
""";
 private const string keep_if_lifetimebang="""
a=[1];e=a.keep_if
class << a;def keep_if;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class ScopeMap;def self_run(e);e.each{|v|return v};end;end
class << a;def keep_if;yield 43;end;end;puts ScopeMap.new.self_run(e)
""";
 private const string keep_if_basic="""
a=[1,nil,false,0,[],[2,3]];r=a.keep_if{|v|v};puts r.equal?(a),a.length,a
puts [].keep_if{raise 'empty'}.length
r=[[1,2],[3]].keep_if{|x,y,z|puts x,y,z;x};puts r
class TruthHook;def !;raise 'bang';end;end;puts [1].keep_if{TruthHook.new}.length
a=[1,2];r=a.keep_if{|v|true};puts r.equal?(a),a
a=[];puts a.keep_if{}.equal?(a)
""";
 private const string keep_if_captured="""
a=[1,2,3];puts a.keep_if{|v|a[1]=9 if v==2;v>1}.equal?(a);puts a
a=[1,2];puts a.keep_if{|v|a[0]=9 if v==1;v>1}.equal?(a);puts a
a=[1,2,3];puts a.keep_if{|v|a.keep_if{|x|true} if v==2;v>1}.equal?(a);puts a
""";
 private const string delete_if_bang="""
a=[1,2,3,4];r=a.delete_if{|v|v<3};puts r.equal?(a),a
a=[1,2,3];r=a.delete_if{|v|a[0]=9 if v==1;a[1]=8 if v==2;v<2};puts r.equal?(a),a
a=[1,2,3,4];r=a.keep_if{|v|a.shift if v==2;v<2};puts r.class,a
a=[1,2,3];r=a.delete_if{|v|a.clear if v==2;v<2};puts r.equal?(a),a
a=[1,2,3,4];i=0;r=a.keep_if{|v|i=i+1;a.clear if i==4;i<2};puts r.equal?(a),a,a[0].nil?,a[1].nil?
a=[1,2];r=a.delete_if{|v|a<<3 if v==1;v<2};puts r.equal?(a),a
a=[1,2];r=a.keep_if{|v|a.replace([7,8,9]) if v==1;v<2};puts r.equal?(a),a
a=[1,2,3];r=a.delete_if{|v|a.clear;false};puts r.nil?,a.length
a=[1,2];r=a.delete_if{|v|a[0]=9 if v==1;false};puts r.nil?,a
a=[1,2,3];r=a.delete_if{|v|a.delete_if{|x|true} if v==2;v<2};puts r.equal?(a),a
""";
 private const string delete_if_control="""
a=[1,2,3,4];r=a.delete_if{|v|begin;break 23 if v==3;v<2;ensure;puts 'ensure-break';end};puts r,a
a=[1,2,3,4];begin;a.keep_if{|v|a<<9 if v==3;raise 'stop' if v==3;v<2};rescue RuntimeError=>e;puts e.message;end;puts a
class ReturnSelect;def run(a);a.delete_if{|v|begin;return 29 if v==3;v<2;ensure;puts 'ensure-return';end};end;end;a=[1,2,3,4];puts ReturnSelect.new.run(a);puts a
a=[1,2,3];r=a.keep_if{|v|next false if v==1;true};puts r.equal?(a),a
a=[1,2,3];i=0;r=a.delete_if{|v|i=i+1;if i==2;a[1]=9;redo;end;puts v;v<2};puts r.equal?(a),a,i
a=[1,2,3];begin;a.delete_if{|v|a.clear if v==2;raise 'clear' if v==2;false};rescue RuntimeError=>e;puts e.message;end;puts a.length
a=[1,2];r=a.reject{|v|a.clear;break 37};puts r,a.length
""";
 private const string delete_if_frozen="""
[[],[1,2]].each do |seed|
 $a=seed;host_freeze_filter;puts $a.reject.size,$a.select.size,$a.delete_if.size,$a.keep_if.size
 puts $a.reject{|v|true},$a.select{|v|false}
 begin;$a.delete_if(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
 begin;$a.delete_if{raise 'block'};rescue FrozenError=>e;puts e.class,e.message;end
 begin;$a.keep_if.each{raise 'block'};rescue FrozenError=>e;puts e.class,e.message;end
end
$a=[1,2];r=$a.delete_if{|v|host_freeze_filter;false};puts r.nil?,$a
$a=[1,2];begin;$a.delete_if{|v|host_freeze_filter;true};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;$a.keep_if{|v|host_freeze_filter if v==2;v<2};rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;$a.delete_if{|v|if v==3;host_freeze_filter;raise 'callback';end;v<2};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1,2,3];begin;r=$a.delete_if{|v|if v==3;host_freeze_filter;break 41;end;v<2};puts r;rescue FrozenError=>e;puts e.class,e.message;end;puts $a
$a=[1,2];r=$a.delete_if{|v|host_freeze_filter;break 43};puts r,$a
$a=[1,2];begin;$a.delete_if{|v|host_freeze_filter;raise 'first';};rescue RuntimeError=>e;puts e.class,e.message;end;puts $a
$a=[1,2];r=$a.keep_if{|v|$a.clear;host_freeze_filter;false};puts r.equal?($a),$a.length
""";
 private const string delete_if_argumentsbang="""
def arg;puts 'arg';1;end
a=[1];begin;a.delete_if(arg){raise 'block'};rescue ArgumentError=>x;puts x.message;end
begin;a.keep_if(1,2);rescue ArgumentError=>x;puts x.message;end
begin;a.delete_if(k:1);rescue ArgumentError=>x;puts x.message;end
puts a.delete_if(**{}){|v|v};puts a.keep_if(**{}).size
""";
 private const string delete_if_bypassbang="""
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
puts [1,2].delete_if{|v|v+2};puts [3].keep_if{|v|v+1};puts [1,2].delete_if.size
""";
 private const string delete_if_enumeratorbang="""
a=[1,2];e=a.delete_if;f=a.keep_if;puts e.class,f.class,e.size,f.size,e.each.equal?(e);a<<3;puts e.size,f.size
r=e.each{|v|v+2};puts r;g=e.each(9);k=g.each(10);puts g.class,g.size,k.size,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def delete_if(x=17,y=19);puts 'live-delete_if',x,y;yield [31,37];41;end
 def keep_if;puts 'live-keep_if';yield 43;47;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :delete_if
 private :keep_if
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|v|puts v};puts g.each{|v|puts v};puts k.each{|v|puts v};puts g.size
""";
 private const string delete_if_dispatchbang="""
module MapPrefix;def delete_if;puts 'prefix-delete_if';super;end;def keep_if;puts 'prefix-keep_if';super;end;end
class Array;prepend MapPrefix;end
puts [1].delete_if{|v|v+1};puts [2].keep_if{|v|v+1}
a=[1];e=a.delete_if;f=a.keep_if
class Array;def delete_if;puts 'override-delete_if';yield 7;11;end;private :delete_if;end
puts e.each{|v|puts v};puts f.each{|v|v};begin;a.delete_if{};rescue NoMethodError;puts 'private';end
class << a;def keep_if;puts 'single-keep_if';yield 17;19;end;end;puts f.each{|v|puts v}
""";
 private const string delete_if_lifetimebang="""
a=[1];e=a.delete_if
class << a;def delete_if;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class ScopeMap;def self_run(e);e.each{|v|return v};end;end
class << a;def delete_if;yield 43;end;end;puts ScopeMap.new.self_run(e)
""";
 private const string delete_if_basic="""
a=[1,nil,false,0,[],[2,3]];r=a.delete_if{|v|v};puts r.equal?(a),a.length,a
puts [].delete_if{raise 'empty'}.length
r=[[1,2],[3]].delete_if{|x,y,z|puts x,y,z;x};puts r
class TruthHook;def !;raise 'bang';end;end;puts [1].delete_if{TruthHook.new}.length
a=[1,2];r=a.delete_if{|v|false};puts r.equal?(a),a
a=[];puts a.delete_if{}.equal?(a)
""";
 private const string delete_if_captured="""
a=[1,2,3];puts a.delete_if{|v|a[1]=9 if v==2;v<2}.equal?(a);puts a
a=[1,2];puts a.delete_if{|v|a[0]=9 if v==1;v<2}.equal?(a);puts a
a=[1,2,3];puts a.delete_if{|v|a.delete_if{|x|false} if v==2;v<2}.equal?(a);puts a
""";
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void NativeDetachPhasesPreserveBorrowedSlotsAndMetadata(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class KeepDeleteSub < Array;end;$sub=KeepDeleteSub;$key='é';$key.valid_encoding?;$key.ascii_only?;$key.bytes;$seed=[$key,nil,false];$empty=[]");
  var type=Reference(globals["$seed"]!).GetType();var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var owns=type.GetField("ownsBuffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var ctor=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single();var value=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
  var key=Reference(globals["$key"]!);var keyFields=key.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var cache=keyFields.Select(f=>f.GetValue(key)).ToArray();
  foreach(var method in new[]{"keep_if","delete_if"})
  foreach(var empty in new[]{false,true})
  foreach(var owned in new[]{false,true})
  foreach(var action in new[]{"identity","break","raise","gap","tail","frozen"})
  {
   var external=(Array)((Array)buffer.GetValue(Reference(globals[empty?"$empty":"$seed"]!))!).Clone();var before=external.Cast<object>().ToArray();
   var a=ctor.Invoke([Reference(globals["$sub"]!),external]);globals["$a"]=value.Invoke(null,[a]);
   if(owned)Run("$a.push(7,8,9,10,11,12,13,14);$a.pop(8)");
   Run("class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed");
   var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(a)).ToArray();var original=buffer.GetValue(a);
   var keep=method=="keep_if";var unchanged=keep?"true":"false";
   Install(runtime,"host_phase_probe",()=>{Assert.Equal(owned||keep,(bool)owns.GetValue(a)!);Assert.Equal(owned||!keep,ReferenceEquals(original,buffer.GetValue(a)));Assert.Equal(before,external.Cast<object>().ToArray());});
   if(action=="frozen"){
    type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true);
    Run("$e=$a."+method+";raise 'size' unless $e.size==$a.length;begin;$a."+method+"{raise 'block'};rescue FrozenError;end");
    Assert.Same(original,buffer.GetValue(a));
   }else if(action=="identity")Run("$r=$a."+method+"{|v|host_phase_probe;"+unchanged+"};raise 'self' unless $r.equal?($a)");
   else if(action=="break")Run("$r=$a."+method+"{|v|host_phase_probe;break 19}");
   else if(action=="raise")Run("begin;$a."+method+"{|v|host_phase_probe;raise 'stop'};rescue RuntimeError;end");
   else if(action=="gap")Run("i=0;$a."+method+"{|v|i=i+1;"+(keep?"i>1":"i==1")+"}");
   else Run("$a."+method+"{|v|"+(keep?"false":"true")+"}");
   if(action!="frozen"){
    var changed=keep||(!empty&&(action=="gap"||action=="tail"));
    Assert.Equal(owned||changed,(bool)owns.GetValue(a)!);Assert.Equal(owned||!changed,ReferenceEquals(original,buffer.GetValue(a)));
   }
   Assert.Equal(before,external.Cast<object>().ToArray());Assert.Equal(cache,keyFields.Select(f=>f.GetValue(key)).ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Run("raise 'metadata' unless $a.class==KeepDeleteSub && $a.marker==17");
   if(action is "identity" or "break" or "raise" or "frozen")Run("raise 'contents' unless $a=="+(empty?"[]":"[$key,nil,false]"));
   if((bool)owns.GetValue(a)!){var storage=(Array)buffer.GetValue(a)!;var count=(int)type.GetProperty("Count")!.GetValue(a)!;for(var i=count;i<storage.Length;i++){var slot=storage.GetValue(i)!;Assert.True((bool)slot.GetType().GetProperty("IsUnset")!.GetValue(slot)!);}}
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedNamesRemainIndependent(bool json)
 {
  foreach(var name in new[]{"keep_if","delete_if"}){
   using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
   void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
   Run("$a=[1,2];$e=$a."+name);using var call=runtime.PrepareBytecode("$a."+name+"{|v|v>1}",useJson:json);call.Execute();
   Run("class Array;def "+name+";puts 'late';yield 7;11;end;end");call.Execute();Run("class Array;private :"+name+";end");Assert.Throws<RubyRaisedException>(()=>call.Execute());Run("puts $e.each{|v|puts v}");Assert.Equal("late\nlate\n7\n11\n",output.ToString());
  }
 }
 [ThreadStatic]private static Action? hostAction;
 private static T Callback<T>(T receiver,ReadOnlySpan<T> arguments){hostAction!();return receiver;}
 private static void Install(RubyInterpreter runtime,string name,Action action)
 {
  hostAction=action;var objectClass=typeof(RubyInterpreter).GetField("objectClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  var define=objectClass.GetType().GetMethod("DefineMethod",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var assembly=typeof(RubyInterpreter).Assembly;
  var callback=Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!,typeof(ArrayKeepDeleteIfTests).GetMethod(nameof(Callback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
  define.Invoke(objectClass,[name,Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
