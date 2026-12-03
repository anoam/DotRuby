using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class DigTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"ecc062b5074316e227e575d0c2cdce6d8ee8029d3a1315a82ee447b6640ada04",json,optimize,exits];
   yield return ["indexes",indexes,"b2ce05b63ecd7d15f509d459a303eada9daa7440c528247371b368d129095084",json,optimize,exits];
   yield return ["defaults",defaults,"f9f0e064a4ccb5698defe30e030e1eb73cbeff3d9ec6b174b6815e2b1f626e59",json,optimize,exits];
   yield return ["bypass",bypass,"d0d729a093ba914dd4924b65f6012cbf992aaa930f3fbfc0e5b3b6981836bb8f",json,optimize,exits];
   yield return ["dispatch",dispatch,"93cfe2106a478900c728806069bf949a6c6e725639f12dd7d23f52efc83ddf1f",json,optimize,exits];
   yield return ["array_dispatch",array_dispatch,"9b0a449f49bb669a545667fe137111eed24a0334b7707e8387584b4c4fd7d0dc",json,optimize,exits];
   yield return ["callbacks",callbacks,"bd1e03a2a8fff0d19c7a645af297872802cf4671dc5f1a42c2064c74da7487dd",json,optimize,exits];
   yield return ["block",block,"86d230943f84ef20cab030632d927f5143ca02c4629450d9e9cfee092da3103b",json,optimize,exits];
   yield return ["cache",cache,"37301473ab71f6d2a6522182aa6920c9915e1ceec6efa7384b42a5b3d4bbee32",json,optimize,exits];
   yield return ["array_cache",array_cache,"58115ae3868fe0aef4ee069ddf4bde5366e87d5e560143566f0e60c0f94ad7b4",json,optimize,exits];
   yield return ["keys",keys,"aeb2934a344c962186f92592446bfc568b8bb85b5fc89057f64ce0924be49dbc",json,optimize,exits];
   yield return ["private_native",private_native,"07c7ba50b7d13a484e91ebde2d125994c5274d4ea4c0a983b607f46fa4391672",json,optimize,exits];
   yield return ["errors",errors,"1def3cac329d6f0a375fd225f374cbfe9a803eed8d773051e79f17270032b6b6",json,optimize,exits];
   yield return ["deep",deep,"4355a46b19d348dc2f57c046f8ef63d4538ebb936000f3c9ee954a27460dd865",json,optimize,exits];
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
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedEntryAndTailLookupObserveLateDefinitions(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,"$h={a:[{b:7}]}",json);
  using var prepared=runtime.PrepareBytecode("begin;puts $h.dig(:a,0,:b);rescue NoMethodError;puts 'private root';end",useJson:json);
  prepared.Execute();
  Run(runtime,"class Array;def dig(a,b);19;end;private :dig;end",json);prepared.Execute();
  Run(runtime,"class Hash;private :dig;end",json);prepared.Execute();
  Run(runtime,"class << $h;def dig(a,b,c);23;end;end",json);prepared.Execute();
  Assert.Equal("7\n19\nprivate root\n23\n",output.ToString());
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void ReadonlyBorrowedFrozenSubclassAndHashMetadataRetainExactReferences(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  Run(runtime,"class SubArray < Array;end;class SubHash < Hash;def mark;@mark=17;end;end;$seed=[[],nil,false];$h=SubHash.new(19);$h.mark",json);
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
  object? Field(object value,string name){for(var t=value.GetType();t is not null;t=t.BaseType){if(t.GetField(name,BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.DeclaredOnly) is {} f)return f.GetValue(value);}throw new InvalidOperationException(name);}
  var seed=Reference(globals["$seed"]!);var type=seed.GetType();var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var borrowed=(Array)buffer.GetValue(seed)!;var slots=borrowed.Cast<object>().ToArray();
  var subClass=runtime.PrepareBytecode("$sub=SubArray",useJson:json);using(subClass){subClass.Execute();}
  var array=(RubyObject)type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),borrowed]);
  globals["$a"]=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!.GetMethod("op_Implicit",BindingFlags.Public|BindingFlags.Static)!.Invoke(null,[array]);
  type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(array,true);
  Run(runtime,"$h[:a]=$a;class << $h;def singleton_marker;29;end;end;$v=$h.dig(:a,0);$miss=$h.dig(:missing);$nil=$h.dig(:a,1,:invalid);$false=$h.dig(:a,2)",json);
  var h=Reference(globals["$h"]!);var nominal=((RubyObject)h).Class;var singleton=Field(h,"singletonClass");var ivars=Field(h,"instanceVariables");
  Assert.Same(Reference(slots[0]),Reference(globals["$v"]!));
  Assert.Same(borrowed,buffer.GetValue(array));Assert.Equal(slots,borrowed.Cast<object>().ToArray());Assert.False((bool)type.GetField("ownsBuffer",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(array)!);
  Run(runtime,"puts $h.dig(:a,2),$h.default,$h.singleton_marker,$a.dig(-1),$a.dig(99,Object.new)",json);
  Assert.Equal("false\n19\n29\nfalse\n\n",output.ToString());
  Assert.Same(nominal,((RubyObject)h).Class);Assert.Same(singleton,Field(h,"singletonClass"));Assert.Same(ivars,Field(h,"instanceVariables"));
  Assert.Equal(0,Field(h,"traversalDepth"));Assert.Equal(0,Field(h,"checkedIterationDepth"));
  // Nil must be the canonical runtime object, never an unset RubyValue.
  Assert.Same(typeof(RubyInterpreter).GetField("nil",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime),Reference(globals["$nil"]!));
 }
 private const string basic="""
h={a:{b:[nil,false,{c:7}]} ,n:nil,f:false}
puts h.dig(:a,:b,0),h.dig(:a,:b,1),h.dig(:a,:b,2,:c),h.dig(:missing,:invalid),h.dig(:n,Object.new)
puts [1,[2,{x:3}]].dig(1,-1,:x),[].dig(0,Object.new),[nil].dig(0,Object.new)
puts h.dig(:a,:b,2,:missing,:ignored)
begin;h.dig;rescue ArgumentError=>e;puts e.message;end
begin;[].dig;rescue ArgumentError=>e;puts e.message;end
[false,1,'s',:symbol,1.5].each{|v|begin;puts({a:v}.dig(:a,:next));rescue TypeError=>e;puts e.message;end}
puts h.dig(:a,:b,2,:c){raise 'block'},[9].dig(0){break 99}
puts({}.dig(a:1));begin;puts([9].dig(**{i:1}));rescue TypeError;puts 'keyword type';end
"""+"\n";
 private const string indexes="""
a=[10,20,30]
[0,1,-1,-3,-4,3,9223372036854775807,-9223372036854775808,1.9,-1.9].each{|i|puts a.dig(i),{a:a}.dig(:a,i)}
[nil,false,true,'1',:x,1..2,9223372036854775808,-9223372036854775809].each{|i|begin;puts a.dig(i);rescue TypeError,RangeError=>e;puts e.class,e.message;end}
class Float;def to_int;raise 'float override';end;end
puts a.dig(1.9)
class Index
 def initialize(v);@v=v;end
 def to_int;puts 'to_int';@v;end
 private :to_int
end
[1,-1,nil,'1',1.2,9223372036854775808].each{|v|begin;puts a.dig(Index.new(v));rescue TypeError,RangeError=>e;puts e.class,e.message;end}
"""+"\n";
 private const string defaults="""
h=Hash.new({x:[17]});puts h.dig(:missing,:x,0)
h=Hash.new{|a,k|puts 'default',k;a[:new]={x:23};a[:new]};puts h.dig(:missing,:x),h.dig(:new,:x)
class Child < Hash
 def default(k);puts 'private default',k;{x:29};end
 private :default
 def [](k);raise 'index override';end
end
puts Child.new.dig(:missing,:x),{a:Child.new}.dig(:a,:missing,:x)
h={};class << h;def default(k);puts k;nil;end;end;puts h.dig(:absent,Object.new)
h=Hash.new{|a,k|a.default={x:31};{x:37}};puts h.dig(:a,:x),h.dig(:b,:x)
"""+"\n";
 private const string bypass="""
class Hash
 def [](k);raise 'hash []';end
 def values_at(k);raise 'values';end
 def fetch(k);raise 'fetch';end
 def key?(k);raise 'key';end
end
class Array
 def [](k);raise 'array []';end
 def at(k);raise 'array at';end
 def fetch(k);raise 'fetch';end
 def to_ary;raise 'to_ary';end
 def length;raise 'length';end
end
puts(({a:[{b:7}]}.dig(:a,0,:b)),[[9]].dig(0,0))
"""+"\n";
 private const string dispatch="""
class Item
 def dig(a,b);puts 'custom',a,b;17;end
 private :dig
end
puts(({a:Item.new}.dig(:a,:b,:c)),[Item.new].dig(0,:b,:c))
h={x:3};class << h;def dig(k);puts 'hash override',k;19;end;private :dig;end
puts({a:h}.dig(:a,:x))
a=[4];class << a;def dig(k);puts 'array override',k;23;end;private :dig;end
puts({a:a}.dig(:a,0))
class Hash;def dig(a);puts 'class hash',a;29;end;private :dig;end
puts([{x:1}].dig(0,:x))
"""+"\n";
 private const string array_dispatch="""
class Array;def dig(a,b);puts 'class array',a,b;31;end;private :dig;end
puts({x:[[1]]}.dig(:x,0,0))
module Wrap
 def dig(a,b);puts 'prepend';super;end
end
class Child < Hash;prepend Wrap;end
h=Child.new;h[:x]={y:37};puts h.dig(:x,:y)
"""+"\n";
 private const string callbacks="""
class Index
 def initialize(action);@action=action;end
 def to_int
  puts @action
  if @action==:grow;$a<<[41];-1
  elsif @action==:clear;$a.clear;0
  elsif @action==:replace;$a.replace([[43]]);0
  elsif @action==:reenter;puts $a.dig(0,0);0
  elsif @action==:error;$a.clear;raise 'index error'
  else;0;end
 end
 private :to_int
end
[:grow,:clear,:replace,:reenter,:error].each{|action|$a=[[17]];begin;puts({a:$a}.dig(:a,Index.new(action),0));rescue RuntimeError=>e;puts e.message;end;puts $a}
"""+"\n";
 private const string block="""
class Item
 def dig(k)
  begin;yield k;rescue LocalJumpError;puts 'no forwarded block';end
  47
 end
end
puts(({a:Item.new}.dig(:a,:x){raise 'forwarded'}),[Item.new].dig(0,:x){break 99})
class Missing
 def method_missing(name,a,b);puts name,a,b;53;end
 private :method_missing
end
puts(({a:Missing.new}.dig(:a,:b,:c)),[Missing.new].dig(0,:b,:c))
class Failure
 def method_missing(name,a);raise NoMethodError,'custom missing';end
 private :method_missing
end
begin;puts({a:Failure.new}.dig(:a,:b));rescue TypeError=>e;puts e.message;end
class Error
 def method_missing(name,a);raise 'custom failure';end
end
begin;puts({a:Error.new}.dig(:a,:b));rescue RuntimeError=>e;puts e.message;end
"""+"\n";
 private const string cache="""
h=Hash.new{|q,k|class Hash;def dig(k);puts 'changed hash';97;end;end;{x:61}}
puts(({a:h}.dig(:a,:missing,:x)),[h].dig(0,:missing))
"""+"\n";
 private const string array_cache="""
$change=->{class Array;def dig(k);puts 'changed array';101;end;end}
class Index
 def to_int;$change.call;0;end
end
a=[[[67]]];puts(({a:a}.dig(:a,Index.new,0,0)),{a:a}.dig(:a,0))
"""+"\n";
 private const string keys="""
s='abc';h={s=>{x:71}};s<<'!';puts h.dig('abc',:x),h.dig(s,:x)
h['abc']={x:73};puts h.dig('abc',:x)
s='a\xFFb';s.slice!(-2);h={s=>[79]};puts h.dig(s,0),h.dig('ab',Object.new)
"""+"\n";
 private const string private_native="""
class Hash;private :dig;end
class Array;private :dig;end
class Top < Hash;def expose(a,b,c);dig(a,b,c);end;end
h=Top.new;h[:x]=[{y:79}];puts h.expose(:x,0,:y)
begin;h.dig(:x);rescue NoMethodError;puts 'private root';end
"""+"\n";
 private const string errors="""
class ChildMissing < NoMethodError;end
class Missing;def method_missing(name,key);raise ChildMissing,'missing subclass';end;end
begin;puts({a:Missing.new}.dig(:a,:b));rescue TypeError=>e;puts e.message;end
class Present;def dig(key);raise ChildMissing,'present subclass';end;end
begin;puts({a:Present.new}.dig(:a,:b));rescue ChildMissing=>e;puts e.message;end
class FalseDig;def dig(key);false;end;end
class NilDig;def dig(key);nil;end;end
puts(({a:FalseDig.new}.dig(:a,:x)),{a:NilDig.new}.dig(:a,:x))
"""+"\n";
 private const string deep="""
h={};a=[];h[:x]=a;a<<h;keys=[];12000.times{keys<<:x;keys<<0};keys<<:x;puts h.dig(*keys).length
"""+"\n";
}
