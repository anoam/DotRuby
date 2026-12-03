using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayDropWhileTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "466e8f1bbda240894b804c42bfae4956ad5054a453b2d6dedc935a66b91e3fe5", json, optimize, exits];
   yield return ["mutation", mutation, "f3727b8a689f7b3bb18276e9835666a0fd5ecda5a8bc78b8b063ad7df3398e20", json, optimize, exits];
   yield return ["control", control, "b707d8dca900b251068fb0278a535ba063868a8f93943e9cc5d1033b15878cc5", json, optimize, exits];
   yield return ["arguments", arguments, "1a2119043cea68a95339cb6cbebbb6367baa81daf419c824e2484c16984a75fe", json, optimize, exits];
   yield return ["enumerator", enumerator, "beaa402bd46abad7130af583bbd45c02b2340f440876bf9d3c9cce9693ec374f", json, optimize, exits];
   yield return ["dispatch", dispatch, "1318b77b3ed8d9ec632bb90e380c34198fa961d4d0db95da15498d8b9777f7f6", json, optimize, exits];
   yield return ["bypass", bypass, "788892449173e77c17ee071a34f742997f4cf5593f3f72ad5d5d3df917c45c18", json, optimize, exits];
   yield return ["lifetime", lifetime, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["independent", independent, "af81d74969fd09db2271c11adc138ff454288b319e5cd6b63cb6ab664c6931a6", json, optimize, exits];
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
def report(a);puts 'array',a.class,a.length;a.each{|v|puts v.class,v};end
report([].drop_while{raise 'empty'})
report([1,2,3].drop_while{|v|v<3});report([1,2,3].drop_while{true});report([1,2].drop_while{false});report([1,2].drop_while{nil})
report([nil,false,0,[]].drop_while{true});report([[1,2],[3]].drop_while{|x,y|x==1 && y==2})
class DropTruth;def !;raise 'negation';end;end;report([1,2].drop_while{DropTruth.new})
s='x';a=[s];r=a.drop_while{false};puts r.equal?(a),r[0].equal?(s);r<<9;s<<'!';puts a.length,r.length,r[0]
""";
 private const string mutation="""
a=[1,2];puts a.drop_while{|v|puts 'visit',v;a<<3 if v==1;true},a
 a=[1,2,3];puts a.drop_while{|v|puts 'visit',v;a[0]=9 if v==2;v<3},a
 a=[1,2,3];puts a.drop_while{|v|a[0]=7 if v==2;v<2},a
 a=[1,2,3];puts a.drop_while{|v|a.clear;true}.length,a.length
 a=[1,2,3];puts a.drop_while{|v|a.clear;false}.length,a.length
 a=[1,2,3,4];puts a.drop_while{|v|a.replace([8]) if v==3;v<3},a
 a=[1,2,3];puts a.drop_while{|v|puts 'shift',v;a.shift if v==1;true},a
 a=[1,2];puts a.drop_while{|v|puts 'replace',v;a.replace([7,8,9]) if v==1;true},a
 a=[1,2];puts a.drop_while{|v|a.drop_while{|x|x<2}.length==1 && v<2}
a=[1,2,3,4];puts 'stopping-write',a.drop_while{|v|a[1]=99 if v==2;v<2},a
 a=[1,2,3,4];puts 'past-new-end',a.drop_while{|v|a.replace([8]) if v==3;v<3},a
 a=[1,2];puts 'stopping-append',a.drop_while{|v|a<<9 if v==2;v<2},a
 a=[1,2,3];puts 'stopping-clear',a.drop_while{|v|a.clear if v==2;v<2},a
 a=[1,2,3];puts 'stopping-replace',a.drop_while{|v|a.replace([8,9,10,11]) if v==2;v<2},a
""";
 private const string control="""
a=[1,2,3];puts a.drop_while{|v|begin;break 37 if v==2;true;ensure;puts 'ensure';end}
puts a.drop_while{|v|next false if v==2;true}
i=0;puts a.drop_while{|v|i=i+1;redo if i==1;puts 'redo',v;i<4},i
class ReturnDropWhile;def run(a);a.drop_while{|v|return 43 if v==2;true};end;end;puts ReturnDropWhile.new.run(a)
begin;a.drop_while{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a
""";
 private const string arguments="""
def drop_arg;puts 'arg';1;end
begin;[1].drop_while(drop_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[].drop_while(1,2);rescue ArgumentError=>e;puts e.message;end
begin;[1].drop_while(k:1);rescue ArgumentError=>e;puts e.message;end
puts [1].drop_while(**{}).size.nil?,[1].drop_while(**{}){|v|true}
""";
 private const string enumerator="""
a=[1,2];e=a.drop_while;puts e.class,e.size.nil?,e.each.equal?(e);a<<3;puts e.size.nil?,e.each{|v|v<3}
g=e.each(9);k=g.each(10);puts g.class,g.size.nil?,k.size.nil?,e.size.nil?,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def drop_while(x=17,y=19);puts 'live',x,y;yield [31,37];41;end
 private :drop_while
 def size;raise 'size';end
 def length;raise 'length';end
end
puts e.size.nil?,e.each{|x,y|puts x,y},g.each{|v|puts v},k.each{|v|puts v}
""";
 private const string dispatch="""
module DropPrefix;def drop_while;puts 'prefix';super;end;end
class Array;prepend DropPrefix;end
puts [1,2].drop_while{|v|v<2}
a=[1];e=a.drop_while
class Array;def drop_while;puts 'override';yield 7;11;end;private :drop_while;end
puts e.each{|v|puts v}
class << a;def drop_while;puts 'singleton';yield 17;19;end;private :drop_while;end
puts e.each{|v|puts v};begin;a.drop_while{};rescue NoMethodError;puts 'private';end
""";
 private const string bypass="""
class Array;def each;raise 'each';end;def [];raise 'aref';end;def length;raise 'length';end;def size;raise 'size';end;def drop(n);raise 'drop';end;def take(n);raise 'take';end;def first(n=1);raise 'first';end;end
puts [1,2,3].drop_while{|v|v<3};puts [1].drop_while.size.nil?
""";
 private const string lifetime="""
a=[1];e=a.drop_while
class << a;def drop_while;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class DropScope;def run(e);e.each{|v|return v};end;end
class << a;def drop_while;yield 43;end;end;puts DropScope.new.run(e)
""";
 private const string independent="""
a=[1,2];e=a.drop_while
class << a;def take_while;raise 'wrong name';end;def drop_while;yield 29;31;end;end
puts e.each{|v|puts v},e.size.nil?
""";
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedDispatchUsesCurrentMethod(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("$a=[1,2];$e=$a.drop_while");
  using var call=runtime.PrepareBytecode("$a.drop_while{|v|v<2}",useJson:json);call.Execute();
  Run("class Array;def drop_while;puts 'late';yield 7;11;end;end");call.Execute();
  Run("class Array;private :drop_while;end");Assert.Throws<RubyRaisedException>(()=>call.Execute());
  Run("puts $e.each{|v|puts v}");Assert.Equal("late\nlate\n7\n11\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void FrozenBorrowedOwnedSourceAndFreshBaseResults(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class DropWhileSource < Array;end;$sub=DropWhileSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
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
   Run("$r=$a.drop_while{false};$empty=$a.drop_while{true};raise 'enum' unless $a.drop_while.size.nil?;raise 'count' unless $r.length==3 && $empty.length==0;raise 'class' unless $r.instance_of?(Array) && $empty.instance_of?(Array);raise 'payload' unless $r[0].equal?($key) && $r[1].nil? && $r[2].equal?(false);raise 'self' if $r.equal?($a);begin;$r.marker;raise 'metadata';rescue NoMethodError;end;$r<<9;$empty<<8;raise 'source' unless $a.length==3 && $a.marker==17");
   Assert.Same(backing,buffer.GetValue(a));Assert.Equal(owned,(bool)owns.GetValue(a)!);Assert.Equal(slots,backing.Cast<object>().ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  }
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
