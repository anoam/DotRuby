using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class NumericEqualityTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["reverse",source0,"a9226348e225d0f7d2e0b198e58e12e5de136306f115a0bd7b4ae331bafb4f38",json,optimize,exits];
   yield return ["reverse_errors",source1,"28f09e1714c1ce269cffc098d169c7fb17a35461c6138ea442e26dd03d8d1267",json,optimize,exits];
   yield return ["numericbounds",source2,"278a982a057dc5432956164523c9caa75b7771ae3018d68ddea0b98f8596ef6c",json,optimize,exits];
   yield return ["cycles",source3,"26f3091a99582a913d1fe0eaf8dcd37bd04d060b73496ec325fa326bfd6357ad",json,optimize,exits];
   yield return ["cycle_diagnostic",source4,"7f0d930204ca9b94258b85d1f29c83d2b828fb249b104dd32544813d1b9d057d",json,optimize,exits];
   yield return ["bignum_cycle",source5,"fdbdb06b986940ba7dc258b5fea7e50bac86afc47a9ab674fdf4a7e8e691add7",json,optimize,exits];
   yield return ["arguments",source6,"b9b0c9a5a73abab1344e50b1f1934e8dedc54c5ee1f0b99f28499b8151ef8a57",json,optimize,exits];
   yield return ["mixed_cycles",source7,"f2d00e902d43817ae604099b26255c0d8c2d81fefb662d769244e3978e1e7e0c",json,optimize,exits];
   yield return ["basic_truth",source8,"d9524c94a39b6e0970afbaf3545b02bf20ea05f500c109be41cca72ed16962e9",json,optimize,exits];
   yield return ["r12_numeric-reverse-4611686018427387904-nil",source9,"2196a4de2ab4a0de376e7bef6c88f2e77b279a890095be40ab5d00f2e437a829",json,optimize,exits];
   yield return ["r12_numeric-reverse-1dot5-array",source10,"16eecd3f1685e27b567f0338bbbe428c46b719352c71dcb171dd94d063801b96",json,optimize,exits];
   yield return ["r12_numeric-reverse-4611686018427387904-array",source11,"2ae844e8817f282d85a60699edc2ec2bd35388ded508790a611b4717a9ea1d16",json,optimize,exits];
   yield return ["r12_numeric-reverse-1-true",source12,"16eecd3f1685e27b567f0338bbbe428c46b719352c71dcb171dd94d063801b96",json,optimize,exits];
   yield return ["r12_numeric-reverse-1dot5-false",source13,"95deebf5ed651c4d1b862c2f16b1a6e00ff5bc444199db51021f6c803a1575af",json,optimize,exits];
   yield return ["r12_numeric-reverse-4611686018427387904-0",source14,"2ae844e8817f282d85a60699edc2ec2bd35388ded508790a611b4717a9ea1d16",json,optimize,exits];
   yield return ["r12_numeric-reverse-1-nil",source15,"95deebf5ed651c4d1b862c2f16b1a6e00ff5bc444199db51021f6c803a1575af",json,optimize,exits];
   yield return ["r12_numeric-reverse-4611686018427387904-true",source16,"2ae844e8817f282d85a60699edc2ec2bd35388ded508790a611b4717a9ea1d16",json,optimize,exits];
   yield return ["r12_numeric-reverse-1-0",source17,"16eecd3f1685e27b567f0338bbbe428c46b719352c71dcb171dd94d063801b96",json,optimize,exits];
   yield return ["r12_numeric-reverse-1dot5-nil",source18,"95deebf5ed651c4d1b862c2f16b1a6e00ff5bc444199db51021f6c803a1575af",json,optimize,exits];
   yield return ["r12_numeric-reverse-1dot5-true",source19,"16eecd3f1685e27b567f0338bbbe428c46b719352c71dcb171dd94d063801b96",json,optimize,exits];
   yield return ["r12_numeric-reverse-1dot5-0",source20,"16eecd3f1685e27b567f0338bbbe428c46b719352c71dcb171dd94d063801b96",json,optimize,exits];
   yield return ["r12_numeric-reverse-1-false",source21,"95deebf5ed651c4d1b862c2f16b1a6e00ff5bc444199db51021f6c803a1575af",json,optimize,exits];
   yield return ["r12_numeric-reverse-4611686018427387904-false",source22,"2196a4de2ab4a0de376e7bef6c88f2e77b279a890095be40ab5d00f2e437a829",json,optimize,exits];
   yield return ["r12_numeric-reverse-1-array",source23,"16eecd3f1685e27b567f0338bbbe428c46b719352c71dcb171dd94d063801b96",json,optimize,exits];
   yield return ["r12_affected-array-hash-reverse",source24,"42529cd6bc9e7bf4f8b85a8d636df40f1a99426443677dafa907d42de3d46e5a",json,optimize,exits];
   yield return ["r12_affected-cleanup",source25,"ba7589c5ca16c3061df141514bcafd2a8b5c72b9b8463abada76473d1254fda1",json,optimize,exits];
   yield return ["counts_ee_ee",source26,"1b33089512d28f6c8896ced06bb69a023f160b9f2ead5c8f1d950f0c89f802b7",json,optimize,exits];
   yield return ["counts_eee_eee",source27,"1b33089512d28f6c8896ced06bb69a023f160b9f2ead5c8f1d950f0c89f802b7",json,optimize,exits];
   yield return ["counts_ee_eee",source28,"541271209210aa5b0260bbb89cc1a0524c785a8823e71087b3b6b34d2425d313",json,optimize,exits];
   yield return ["counts_eee_ee",source29,"541271209210aa5b0260bbb89cc1a0524c785a8823e71087b3b6b34d2425d313",json,optimize,exits];
   yield return ["prepend_super",source30,"5dcdfa07b8f542a688029ff4fff407b3790072d806f3003ec55c511af6ba5825",json,optimize,exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);Assert.Equal(expected,Hash(output.ToString()));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedCallsObserveCurrentEquality(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,stage0,json);using var script=runtime.PrepareBytecode(probe,useJson:json);
  script.Execute();Run(runtime,stage1,json);script.Execute();Run(runtime,stage2,json);script.Execute();
  Assert.Equal("b4094a34e7b58c9be0b4f6e3657770902bccb3afb6ec621d06655a6c7842bdd4",Hash(output.ToString()));
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void SavedEntriesKeepNativeBodyAfterReplacement(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  const BindingFlags hidden=BindingFlags.NonPublic|BindingFlags.Instance;
  foreach(var name in new[]{"integerClass","floatClass"})
  {
   var owner=(RubyModule)typeof(RubyInterpreter).GetField(name,hidden)!.GetValue(runtime)!;
   var resolved=typeof(RubyModule).GetMethod("FindMethod",hidden)!.Invoke(owner,["==",null])!;
   var method=resolved.GetType().GetProperty("Method")!.GetValue(resolved)!;
   typeof(RubyModule).GetMethod("DefineMethod",hidden)!.Invoke(owner,["saved_equality",method]);
  }
  Run(runtime,"class Integer;def ==(o);raise 'replacement';end;end;class Float;def ==(o);raise 'replacement';end;end;class R;def ==(o);0;end;private :==;end;puts 1.saved_equality(R.new),1.5.saved_equality(R.new),4611686018427387904.saved_equality(R.new),1===1,1.5===1.5",json);
  Assert.Equal("true\ntrue\ntrue\ntrue\ntrue\n",output.ToString());
 }
 private static void Run(RubyInterpreter runtime,string source,bool json)
 {using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string source0="""
class RHS;def ==(o);puts o;0;end;private :==;end
puts 1==RHS.new,1.5==RHS.new,999999999999999999999999==RHS.new
class RHS;def ==(o);nil;end;end;puts 1==RHS.new,1.5==RHS.new
class RHS;def ==(o);false;end;end;puts 1==RHS.new,1.5==RHS.new
class RHS;def to_int;raise 'int';end;def to_f;raise 'float';end;def coerce(o);raise 'coerce';end;def ==(o);true;end;end
puts 1==RHS.new,1.5==RHS.new
"""+"\n";
 private const string source1="""
class RHS;def ==(o);raise 'rhs';end;private :==;end
begin;1==RHS.new;rescue RuntimeError=>e;puts e.message;end
begin;1.5==RHS.new;rescue RuntimeError=>e;puts e.message;end
class RHS;def ==(a,b);true;end;end
begin;1==RHS.new;rescue ArgumentError;puts 'arity';end
begin;1.5==RHS.new;rescue ArgumentError;puts 'arity';end
class RHS;def ==(o);true;end;end;puts 1==RHS.new,1.5==RHS.new
"""+"\n";
 private const string source2="""
puts 4611686018427387903==4611686018427387903,4611686018427387904==4611686018427387904
puts 9007199254740993==9007199254740992.0,9007199254740992.0==9007199254740993
puts 9007199254740992==9007199254740992.0,9007199254740992.0==9007199254740992
puts 1==1.25,1.25==1,0==(-0.0),(-0.0)==0,0.0==(-0.0)
nan=0.0/0.0;inf=1.0/0.0;puts nan==nan,nan==0,0==nan,inf==inf,inf==9999999999999999999999999999999999999999999
"""+"\n";
 private const string source3="""
class Cycle;def ==(o);o==self;end;end
begin;1==Cycle.new;rescue NameError;puts 'integer cycle';end
begin;1.5==Cycle.new;rescue NameError;puts 'float cycle';end
class Cycle;def ==(o);true;end;end
puts 1==Cycle.new,1.5==Cycle.new
"""+"\n";
 private const string source4="""
class Cycle
 def to_s;'cycle';end
 def ==(o);o==self;end
end
c=Cycle.new
begin;1==c;rescue NameError=>e;puts e.class,e.message;end
begin;1.5==c;rescue NameError=>e;puts e.class,e.message;end
class Cycle;def to_s;raise 'format';end;end
begin;1==c;rescue RuntimeError=>e;puts e.message;end
begin;1.5==c;rescue RuntimeError=>e;puts e.message;end
class Cycle;def ==(o);true;end;end;puts 1==c,1.5==c
"""+"\n";
 private const string source5="""
class Cycle;def ==(o);o==self;end;end
c=Cycle.new
begin;4611686018427387904==c;rescue SystemStackError;puts 'positive bignum';end
begin;(-4611686018427387905)==c;rescue SystemStackError;puts 'negative bignum';end
class Cycle;def ==(o);true;end;end
puts 4611686018427387904==c,(-4611686018427387905)==c
"""+"\n";
 private const string source6="""
[1,1.5,4611686018427387904,-4611686018427387905].each do |v|
 begin;v.==;rescue ArgumentError=>e;puts e.class,e.message;end
 begin;v.==(1,2);rescue ArgumentError=>e;puts e.class,e.message;end
 puts v.==(v){raise 'block'}
 puts v.==(v,**{})
 begin;v.==(v,k:1);rescue ArgumentError=>e;puts e.class,e.message;end
end
"""+"\n";
 private const string source7="""
class Mixed
 def to_s;'mixed';end
 def ==(o);o===self;end
end
x=Mixed.new
begin;1==x;rescue NameError=>e;puts e.message;end
begin;1.5==x;rescue NameError=>e;puts e.message;end
class Mixed;def ==(o);o==self;end;end
begin;1===x;rescue NameError=>e;puts e.message;end
begin;1.5===x;rescue NameError=>e;puts e.message;end
class Mixed;def ==(o);true;end;end
puts 1==x,1.5==x,1===x,1.5===x
"""+"\n";
 private const string source8="""
class Truth;def !;raise 'bang';end;end
class Bare<BasicObject
 def ==(o);::Truth.new;end
 private :==
end
x=Bare.new;puts 1==x,1.5==x,4611686018427387904==x
class NumericChild<Numeric;def ==(o);puts o;0;end;private :==;end
x=NumericChild.new;puts 1==x,1.5==x,4611686018427387904==x
puts 1==nil,1.5==false,4611686018427387904==true
"""+"\n";
 private const string source9="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;nil;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 4611686018427387904===q;puts $n;puts $rhs.equal?(4611686018427387904);$n=0;puts 4611686018427387904==q;puts $n
"""+"\n";
 private const string source10="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;[];end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1.5===q;puts $n;puts $rhs.equal?(1.5);$n=0;puts 1.5==q;puts $n
"""+"\n";
 private const string source11="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;[];end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 4611686018427387904===q;puts $n;puts $rhs.equal?(4611686018427387904);$n=0;puts 4611686018427387904==q;puts $n
"""+"\n";
 private const string source12="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;true;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1===q;puts $n;puts $rhs.equal?(1);$n=0;puts 1==q;puts $n
"""+"\n";
 private const string source13="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;false;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1.5===q;puts $n;puts $rhs.equal?(1.5);$n=0;puts 1.5==q;puts $n
"""+"\n";
 private const string source14="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;0;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 4611686018427387904===q;puts $n;puts $rhs.equal?(4611686018427387904);$n=0;puts 4611686018427387904==q;puts $n
"""+"\n";
 private const string source15="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;nil;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1===q;puts $n;puts $rhs.equal?(1);$n=0;puts 1==q;puts $n
"""+"\n";
 private const string source16="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;true;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 4611686018427387904===q;puts $n;puts $rhs.equal?(4611686018427387904);$n=0;puts 4611686018427387904==q;puts $n
"""+"\n";
 private const string source17="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;0;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1===q;puts $n;puts $rhs.equal?(1);$n=0;puts 1==q;puts $n
"""+"\n";
 private const string source18="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;nil;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1.5===q;puts $n;puts $rhs.equal?(1.5);$n=0;puts 1.5==q;puts $n
"""+"\n";
 private const string source19="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;true;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1.5===q;puts $n;puts $rhs.equal?(1.5);$n=0;puts 1.5==q;puts $n
"""+"\n";
 private const string source20="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;0;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1.5===q;puts $n;puts $rhs.equal?(1.5);$n=0;puts 1.5==q;puts $n
"""+"\n";
 private const string source21="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;false;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1===q;puts $n;puts $rhs.equal?(1);$n=0;puts 1==q;puts $n
"""+"\n";
 private const string source22="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;false;end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 4611686018427387904===q;puts $n;puts $rhs.equal?(4611686018427387904);$n=0;puts 4611686018427387904==q;puts $n
"""+"\n";
 private const string source23="""
class T6Reverse;def ==(x);$n=$n+1;$rhs=x;[];end;private :==;end;$n=0;$rhs=nil;q=T6Reverse.new;puts 1===q;puts $n;puts $rhs.equal?(1);$n=0;puts 1==q;puts $n
"""+"\n";
 private const string source24="""
class T6Value;def ==(x);puts "reverse";true;end;end;x=T6Value.new;puts [1]==[x];puts [1.5]==[x];puts ({1=>1}=={1=>x});puts ({1=>1.5}=={1=>x});puts [1,2].include?(x);puts ({1=>1}.value?(x))
"""+"\n";
 private const string source25="""
class T6Once;def ==(x);$n=$n+1;raise "first" if $n==1;false;end;end;$n=0;x=T6Once.new;a=[1];b=[x];begin;a===b;rescue RuntimeError;puts "first";end;puts a===b;puts $n;$n=0;a={1=>1};b={1=>x};begin;a===b;rescue RuntimeError;puts "first";end;puts a===b;puts $n
"""+"\n";
 private const string source26="""
class Counter;def ==(x);$n=$n+1;x.==(self);end;def to_s;"counter";end;end;$n=0;x=Counter.new;begin;1.==(x);rescue NameError=>e;puts e.message;end;puts $n;class Counter;def ==(x);true;end;end;puts 1.==(x)
class Counter;def ==(x);$n=$n+1;x.==(self);end;def to_s;"counter";end;end;$n=0;x=Counter.new;begin;1.5.==(x);rescue NameError=>e;puts e.message;end;puts $n;class Counter;def ==(x);true;end;end;puts 1.5.==(x)
"""+"\n";
 private const string source27="""
class Counter;def ==(x);$n=$n+1;x.===(self);end;def to_s;"counter";end;end;$n=0;x=Counter.new;begin;1.===(x);rescue NameError=>e;puts e.message;end;puts $n;class Counter;def ==(x);true;end;end;puts 1.===(x)
class Counter;def ==(x);$n=$n+1;x.===(self);end;def to_s;"counter";end;end;$n=0;x=Counter.new;begin;1.5.===(x);rescue NameError=>e;puts e.message;end;puts $n;class Counter;def ==(x);true;end;end;puts 1.5.===(x)
"""+"\n";
 private const string source28="""
class Counter;def ==(x);$n=$n+1;x.===(self);end;def to_s;"counter";end;end;$n=0;x=Counter.new;begin;1.==(x);rescue NameError=>e;puts e.message;end;puts $n;class Counter;def ==(x);true;end;end;puts 1.==(x)
class Counter;def ==(x);$n=$n+1;x.===(self);end;def to_s;"counter";end;end;$n=0;x=Counter.new;begin;1.5.==(x);rescue NameError=>e;puts e.message;end;puts $n;class Counter;def ==(x);true;end;end;puts 1.5.==(x)
"""+"\n";
 private const string source29="""
class Counter;def ==(x);$n=$n+1;x.==(self);end;def to_s;"counter";end;end;$n=0;x=Counter.new;begin;1.===(x);rescue NameError=>e;puts e.message;end;puts $n;class Counter;def ==(x);true;end;end;puts 1.===(x)
class Counter;def ==(x);$n=$n+1;x.==(self);end;def to_s;"counter";end;end;$n=0;x=Counter.new;begin;1.5.===(x);rescue NameError=>e;puts e.message;end;puts $n;class Counter;def ==(x);true;end;end;puts 1.5.===(x)
"""+"\n";
 private const string source30="""
module IntLayer;def ==(o);puts 'integer wrapper';super;end;end
module FloatLayer;def ==(o);puts 'float wrapper';super;end;end
class Integer;prepend IntLayer;end
class Float;prepend FloatLayer;end
class R;def ==(o);puts o;0;end;private :==;end
puts 1==1,1.5==1.5,4611686018427387904==4611686018427387904
puts 1==R.new,1.5==R.new,4611686018427387904==R.new
puts 1===1,1.5===1.5
"""+"\n";
 private const string stage0="""
class R;def ==(o);false;end;end;$x=R.new
"""+"\n";
 private const string stage1="""
class R;def ==(o);puts o;0;end;private :==;end
"""+"\n";
 private const string stage2="""
class Integer;def ==(o);puts "replacement";false;end;end;class Float;def ==(o);puts "replacement";false;end;end
"""+"\n";
 private const string probe="""
puts 1==$x,1.5==$x,4611686018427387904==$x,1===1,1.5===1.5
"""+"\n";
}
