using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayEachTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "1a089c1b803216049423a624c515ea818c51ed26e3b7d7a6ab4057cd02185fe7", json, optimize, exits];
   yield return ["mutation", mutation, "a38398a47296e7f4bf0e6332ad543ac0779b4817518cec1c77e94bdf1a45c30c", json, optimize, exits];
   yield return ["arguments", arguments, "a718f0206274b627d3dc20b06a9e7db21330a531ed07a49f6d93bd3cbf4ffd17", json, optimize, exits];
   yield return ["control", control, "0af38f6ef68e73cf063970f97a68e4a6531be3197f84bf1e79eae90cb5d6889e", json, optimize, exits];
   yield return ["enumerator", enumerator, "b8c2676b5729effe0462596c1d63b8fae2a4bf13895755a2d517fdcd4090f060", json, optimize, exits];
   yield return ["dispatch", dispatch, "a2bf8c65a845e7b14f3cb63fd43020c7df30c2d58b4e39028929e94a8d90d4aa", json, optimize, exits];
   yield return ["for_loop", for_loop, "ae3eab2015429197d430224505bf4b4acc0b3025c7879e587cf3e0651cdeca4b", json, optimize, exits];
   yield return ["bypass", bypass, "c98a139135711a5d514bdb1fa4cb19f26c89f12e4e50d303c69bd6092def4193", json, optimize, exits];
   yield return ["lifetime", lifetime, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string basic="""
a=[nil,false,0,'x',[7,8]];puts a.each{|v|puts v.class,v}.equal?(a)
puts [].each{raise 'empty'}.length
[[1,2],[3]].each{|x,y|puts x,y.nil?}
s='x';[s].each{|v|puts v.equal?(s);v<<'!'};puts s
""";
 private const string mutation="""
a=[1,2];puts a.each{|v|puts v;a<<3 if v==1}.equal?(a)
a=[1,2,3];a.each{|v|puts v;a[1]=9 if v==1}
a=[1,2,3];a.each{|v|puts v;a.shift if v==1};puts a
a=[1,2,3];a.each{|v|puts v;a.clear};puts a.length
a=[1,2];a.each{|v|puts v;a.replace([7,8,9]) if v==1};puts a
""";
 private const string arguments="""
def each_arg;puts 'arg';1;end
begin;[1].each(each_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[].each(1,2);rescue ArgumentError=>e;puts e.message;end
begin;[1].each(k:1);rescue ArgumentError=>e;puts e.message;end
puts [1].each(**{}).size,[1].each(**{}){|v|puts v}.length
""";
 private const string control="""
a=[1,2,3];puts a.each{|v|begin;break 37 if v==2;ensure;puts 'ensure';end}
a.each{|v|next if v==2;puts v}
i=0;a.each{|v|i=i+1;redo if i==1;puts 'redo',v};puts i
class EachReturn;def run(a);a.each{|v|return 43 if v==2};end;end;puts EachReturn.new.run(a)
begin;a.each{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a
""";
 private const string enumerator="""
a=[1,2];e=a.each;puts e.class,e.size,e.each.equal?(e);a<<3;puts e.size,e.each{|v|puts v}.equal?(a)
g=e.each(9);k=g.each(10);puts g.class,g.size.nil?,k.size.nil?,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def each(x=17,y=19);puts 'live',x,y;yield [31,37];41;end
 private :each
 def size;raise 'size';end
 def length;raise 'length';end
end
puts e.size,e.each{|x,y|puts x,y},g.each{|v|puts v},k.each{|v|puts v}
a.clear;puts e.size
""";
 private const string dispatch="""
module EachPrefix;def each;puts 'prefix';super;end;end
class Array;prepend EachPrefix;end
a=[1];e=a.each;puts e.each{|v|puts v}.equal?(a)
class Array;def each;puts 'override';yield 7;11;end;private :each;end
puts e.each{|v|puts v}
begin;for v in a;puts v;end;rescue NoMethodError;puts 'private for';end
class << a;def each;puts 'singleton';yield 17;19;end;end
for v in a;puts v;end;puts v
class << a;private :each;end
puts e.each{|v|puts v};begin;a.each{};rescue NoMethodError;puts 'private';end
""";
 private const string for_loop="""
a=[[1,2],[3,4]];x=0;for x in a;puts x;end;puts x
for v in [1,2,3];begin;break if v==2;puts v;ensure;puts 'ensure';end;end;puts v
a=[1];for v in a;puts v;a<<2 if v==1;end
class EachFor;def run;for v in [1,2];return 61 if v==2;end;end;end;puts EachFor.new.run
""";
 private const string bypass="""
class Array;def [];raise 'aref';end;def length;raise 'length';end;def size;raise 'size';end;end
a=[1,2];e=a.each;puts e.size,a.each{|v|puts v}.equal?(a)
""";
 private const string lifetime="""
a=[1];e=a.each
class << a;def each;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class EachScope;def run(e);e.each{|v|return v};end;end
class << a;def each;yield 43;end;end;puts EachScope.new.run(e)
""";
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedEachAndForUseCurrentVisibility(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("$a=[1,2];$e=$a.each");
  using var call=runtime.PrepareBytecode("$a.each{|v|puts v}",useJson:json);
  using var loop=runtime.PrepareBytecode("for v in $a;puts v;end",useJson:json);
  call.Execute();loop.Execute();
  Run("class Array;def each;puts 'late';yield 7;11;end;end");call.Execute();loop.Execute();
  Run("class Array;private :each;end");Assert.Throws<RubyRaisedException>(()=>call.Execute());Assert.Throws<RubyRaisedException>(()=>loop.Execute());
  Run("puts $e.each{|v|puts v}");Assert.Equal("1\n2\n1\n2\nlate\n7\nlate\n7\nlate\n7\n11\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void ReadOnlyEachPreservesFrozenBorrowedOwnedSource(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class EachSource < Array;end;$sub=EachSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
  var seed=Reference(globals["$seed"]!);var type=seed.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var buffer=type.GetField("buffer",flags)!;var owns=type.GetField("ownsBuffer",flags)!;
  foreach(var owned in new[]{false,true})
  foreach(var frozen in new[]{false,true})
  {
   object a;
   if(owned){Run("$a=[];$a.push($key,nil,false,4,5,6,7,8);$a.pop(5)");a=Reference(globals["$a"]!);}
   else{
    var external=(Array)((Array)buffer.GetValue(seed)!).Clone();
    a=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),external]);
    globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[a]);
   }
   Run("class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed");
   type.GetProperty("IsFrozen",flags)!.SetValue(a,frozen);
   var fields=type.GetFields(flags).Concat(typeof(RubyObject).GetFields(flags)).ToArray();var metadata=fields.Select(f=>f.GetValue(a)).ToArray();
   var backing=(Array)buffer.GetValue(a)!;var slots=backing.Cast<object>().ToArray();
   var key=Reference(globals["$key"]!);var cacheFields=key.GetType().GetFields(flags);var cache=cacheFields.Select(f=>f.GetValue(key)).ToArray();
   Run("$e=$a.each;$r=$a.each{|v|};$seen=[];$e.each{|v|$seen<<v};raise 'self' unless $r.equal?($a);raise 'size' unless $e.size==3;raise 'values' unless $seen[0].equal?($key) && $seen[1].nil? && $seen[2].equal?(false);raise 'count' unless $seen.length==3;raise 'metadata' unless $a.marker==17");
   Assert.Same(backing,buffer.GetValue(a));Assert.Equal(owned,(bool)owns.GetValue(a)!);Assert.Equal(slots,backing.Cast<object>().ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  }
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
