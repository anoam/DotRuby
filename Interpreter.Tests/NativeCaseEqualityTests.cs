using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class NativeCaseEqualityTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["identity",identity,"579a22a6e20d0e30d11b1d5a1a43620167fc497c2c12aa51b748364cb0b3faf2",json,optimize,exits];
   yield return ["bare",bare,"45d609ba3c197988d3d8953d56ebe71bf09c630e37d7edcca229ea023c685327",json,optimize,exits];
   yield return ["literals",literals,"0a736f19fc763de8cb22f7c45fb58a8b00b3fccce4781fd80a5b180b4945b031",json,optimize,exits];
   yield return ["super",super,"58b6091412342d5f13d4bb563bb1d2b0e87e8cde6f4fd163af93f3180f9d0e95",json,optimize,exits];
   yield return ["module",module,"94bf53b3d120c2a0fbf7763630302ece40cf2d35eee85137e7a4be9e08167421",json,optimize,exits];
   yield return ["module_super",module_super,"0e78f88951c23e11962ae137b147a6138cd0b6e754e79cd185b20e75d9f33c31",json,optimize,exits];
   yield return ["independent",independent,"2dcc756b002a6ae578fac5e8ce9940ebbaf344207135e501cbe2251e571a1dca",json,optimize,exits];
   yield return ["reverse",reverse,"a9226348e225d0f7d2e0b198e58e12e5de136306f115a0bd7b4ae331bafb4f38",json,optimize,exits];
   yield return ["reverse_errors",reverse_errors,"28f09e1714c1ce269cffc098d169c7fb17a35461c6138ea442e26dd03d8d1267",json,optimize,exits];
   yield return ["numericbounds",numericbounds,"278a982a057dc5432956164523c9caa75b7771ae3018d68ddea0b98f8596ef6c",json,optimize,exits];
   yield return ["arguments",arguments,"174dc91a38d06831d59fa57fb51cdfafb0d3e8570b8fd0bb8dccc2aa684824f0",json,optimize,exits];
   yield return ["branchcase",branchcase,"9d4d158afe98280a383e39336d8b68daec36c6790331f558eb97460c28df4e73",json,optimize,exits];
   yield return ["cycles",cycles,"26f3091a99582a913d1fe0eaf8dcd37bd04d060b73496ec325fa326bfd6357ad",json,optimize,exits];
   yield return ["cycle_diagnostic",cycle_diagnostic,"7f0d930204ca9b94258b85d1f29c83d2b828fb249b104dd32544813d1b9d057d",json,optimize,exits];
   yield return ["saved_entries",saved_entries,"60a76122d2635a45ebd100b020dfd0b656a64794ab89440b86f4370a5a8bcbeb",json,optimize,exits];
   yield return ["bignum_cycle",bignum_cycle,"fdbdb06b986940ba7dc258b5fea7e50bac86afc47a9ab674fdf4a7e8e691add7",json,optimize,exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  if(name=="saved_entries")
  {
   Run(runtime,"module Kernel;def host_save_cases;end;end",json);
   foreach(var module in BuiltinOwners(runtime))
   {
    var method=Find(module,"===")!;
    typeof(RubyModule).GetMethod("DefineMethod",Hidden)!.Invoke(module,["saved_case",Property(method,"Method")]);
   }
  }
  Run(runtime,source,json);
  Assert.Equal(expected,Hash(output.ToString()));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedCallsObserveCurrentEqualityAndAncestry(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,stage0,json);
  using var script=runtime.PrepareBytecode(probe,useJson:json);
  script.Execute();Run(runtime,stage1,json);script.Execute();Run(runtime,stage2,json);script.Execute();
  Assert.Equal("42910f2680167393c04811e12f136a6327a785623ff09bcd43d2690a43f432e8",Hash(output.ToString()));
 }
 [Fact]
 public void NativeOwnersArePublicIndependentEntries()
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  foreach(var module in BuiltinOwners(runtime))
  {
   var resolved=Find(module,"===")!;
   Assert.Same(module,Property(Property(resolved,"Entry"),"Module"));
   Assert.False((bool)Property(resolved,"IsPrivate"));
  }
  var objectClass=(RubyClass)Field(runtime,"objectClass");
  Assert.Null(Find(objectClass.Superclass!,"==="));
  Assert.Equal("Kernel",((RubyModule)Property(Property(Find(objectClass,"===")!,"Entry"),"Module")).Name);
  foreach(var name in new[]{"stringClass","rangeClass"})
  {
   var module=(RubyModule)Field(runtime,name);
   Assert.Same(module,Property(Property(Find(module,"===")!,"Entry"),"Module"));
  }
 }
 private static readonly BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
 private static object Field(object obj,string name)=>obj.GetType().GetField(name,Hidden)!.GetValue(obj)!;
 private static object Property(object obj,string name)=>obj.GetType().GetProperty(name)!.GetValue(obj)!;
 private static object? Find(RubyModule module,string name)=>typeof(RubyModule).GetMethod("FindMethod",Hidden)!.Invoke(module,[name,null]);
 private static IEnumerable<RubyModule> BuiltinOwners(RubyInterpreter runtime)
 {
  yield return (RubyModule)Field(runtime,"nativeComparisonKernel");
  foreach(var name in new[]{"nil","rubyTrue","rubyFalse"})yield return ((RubyObject)Field(runtime,name)).Class;
  foreach(var name in new[]{"moduleClass","integerClass","floatClass","symbolClass"})yield return (RubyModule)Field(runtime,name);
 }
 private static void Run(RubyInterpreter runtime,string source,bool json)
 {using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string identity="""
class Eq;def ==(o);puts 'eq';false;end;end
a=Eq.new;b=Eq.new;puts a===a,a===b
class Hidden;def ==(o);puts 'private';0;end;private :==;end
a=Hidden.new;puts a===a,a===Hidden.new
class Truth;def !;raise 'bang';end;end
class Eq;def ==(o);Truth.new;end;end
puts a===nil,Eq.new===nil
class Eq;def ==(o);nil;end;end;puts Eq.new===nil
class Eq;def ==(o);false;end;end;puts Eq.new===nil
"""+"\n";
 private const string bare="""
a=BasicObject.new
begin;a===a;rescue NoMethodError;puts 'missing';end
class Bare<BasicObject;def ===(o);super;end;end
a=Bare.new;begin;a===a;rescue NoMethodError;puts 'no super';end
"""+"\n";
 private const string literals="""
module Kernel;def ===(o);puts 'kernel';false;end;end
puts Object.new===nil,nil===nil,true===true,false===false,nil===false,true===false,false===true
class NilClass;def ==(o);puts 'nil eq';'yes';end;end
class TrueClass;def ==(o);puts 'true eq';0;end;end
class FalseClass;def ==(o);puts 'false eq';nil;end;end
puts nil===nil,nil===false,true===true,true===nil,false===false,false===nil
class NilClass;def ===(o);puts 'nil super';super;end;end
puts nil===nil,nil===false
"""+"\n";
 private const string super="""
class Eq;def ==(o);puts 'eq';true;end;def ===(o);puts 'super';super;end;end
a=Eq.new;puts a===a,a===nil
module Layer;def ===(o);puts 'layer';super;end;end
class Eq;prepend Layer;end;puts a===nil
class << a;def ===(o);puts 'singleton';super;end;end;puts a===a
class Eq;private :===;end
begin;Eq.new===nil;rescue NoMethodError;puts 'hidden';end
"""+"\n";
 private const string module="""
module Mark;end;module Nest;end
class Base;include Mark;end;class Child<Base;end
x=Child.new;y=Object.new;class << y;include Nest;end
s=class << y;self;end
puts Mark===x,Base===x,Child===x,Nest===y,s===y,s===x
module Late;end;module Nest;include Late;end;puts Late===y
module Prep;end;module Nest;prepend Prep;end;puts Prep===y
class << y;def class;raise 'class';end;def kind_of?(x);raise 'kind';end;def is_a?(x);raise 'isa';end;end
puts Nest===y,Object===y,Class===Object,Module===Mark
"""+"\n";
 private const string module_super="""
module Match;end
class X;include Match;end
class << Match;def ===(o);puts 'module super';super;end;end
puts Match===X.new,Match===Object.new
class << X;def ===(o);puts 'class super';super;end;end
puts X===X.new,X===nil
"""+"\n";
 private const string independent="""
class Integer;def ==(o);puts 'integer eq';false;end;end
class Float;def ==(o);puts 'float eq';false;end;end
class Symbol;def ==(o);puts 'symbol eq';false;end;end
puts 1===1,1===1.0,1.0===1,1.0===1.0,:x===:x,:x===:y
class String;def ==(o);puts 'string eq';false;end;end
puts 'x'==='x',(1..3)===2
"""+"\n";
 private const string reverse="""
class RHS;def ==(o);puts o;0;end;private :==;end
puts 1===RHS.new,1.5===RHS.new,999999999999999999999999===RHS.new
class RHS;def ==(o);nil;end;end;puts 1===RHS.new,1.5===RHS.new
class RHS;def ==(o);false;end;end;puts 1===RHS.new,1.5===RHS.new
class RHS;def to_int;raise 'int';end;def to_f;raise 'float';end;def coerce(o);raise 'coerce';end;def ==(o);true;end;end
puts 1===RHS.new,1.5===RHS.new
"""+"\n";
 private const string reverse_errors="""
class RHS;def ==(o);raise 'rhs';end;private :==;end
begin;1===RHS.new;rescue RuntimeError=>e;puts e.message;end
begin;1.5===RHS.new;rescue RuntimeError=>e;puts e.message;end
class RHS;def ==(a,b);true;end;end
begin;1===RHS.new;rescue ArgumentError;puts 'arity';end
begin;1.5===RHS.new;rescue ArgumentError;puts 'arity';end
class RHS;def ==(o);true;end;end;puts 1===RHS.new,1.5===RHS.new
"""+"\n";
 private const string numericbounds="""
puts 4611686018427387903===4611686018427387903,4611686018427387904===4611686018427387904
puts 9007199254740993===9007199254740992.0,9007199254740992.0===9007199254740993
puts 9007199254740992===9007199254740992.0,9007199254740992.0===9007199254740992
puts 1===1.25,1.25===1,0===(-0.0),(-0.0)===0,0.0===(-0.0)
nan=0.0/0.0;inf=1.0/0.0;puts nan===nan,nan===0,0===nan,inf===inf,inf===9999999999999999999999999999999999999999999
"""+"\n";
 private const string arguments="""
[Object.new,nil,true,false,1,1.5,:x,Object,Kernel,'x',(1..2)].each do |v|
 begin;v.===;rescue ArgumentError=>e;puts e.message;end
 begin;v.===(1,2);rescue ArgumentError=>e;puts e.message;end
 puts v.===(v){raise 'ignored'}
end
puts 1.===(1,**{}),1.5.===(1.5,**{})
"""+"\n";
 private const string branchcase="""
class Eq;def ==(o);false;end;end
x=Eq.new;case x;when x;puts 'identity';else;raise 'case';end
module M;end;y=Object.new;class << y;include M;end
case y;when M;puts 'module';else;raise 'module';end
class RHS;def ==(o);true;end;end
case RHS.new;when 1;puts 'integer';else;raise 'integer';end
case RHS.new;when 1.5;puts 'float';else;raise 'float';end
"""+"\n";
 private const string cycles="""
class Cycle;def ==(o);o===self;end;end
begin;1===Cycle.new;rescue NameError;puts 'integer cycle';end
begin;1.5===Cycle.new;rescue NameError;puts 'float cycle';end
class Cycle;def ==(o);true;end;end
puts 1===Cycle.new,1.5===Cycle.new
"""+"\n";
 private const string cycle_diagnostic="""
class Cycle
 def to_s;'cycle';end
 def ==(o);o===self;end
end
c=Cycle.new
begin;1===c;rescue NameError=>e;puts e.class,e.message;end
begin;1.5===c;rescue NameError=>e;puts e.class,e.message;end
class Cycle;def to_s;raise 'format';end;end
begin;1===c;rescue RuntimeError=>e;puts e.message;end
begin;1.5===c;rescue RuntimeError=>e;puts e.message;end
class Cycle;def ==(o);true;end;end;puts 1===c,1.5===c
"""+"\n";
 private const string saved_entries="""
host_save_cases
module Kernel;def ===(o);raise 'kernel';end;end
class Float;def ==(o);raise 'float eq';end;def ===(o);raise 'float case';end;end
class Integer;def ==(o);raise 'integer eq';end;def ===(o);raise 'integer case';end;end
class Symbol;def ==(o);raise 'symbol eq';end;def ===(o);raise 'symbol case';end;end
puts Object.new.saved_case(nil),nil.saved_case(nil),true.saved_case(true),false.saved_case(false)
puts 1.saved_case(1),1.5.saved_case(1.5),:x.saved_case(:x),:x.saved_case(:y)
"""+"\n";
 private const string bignum_cycle="""
class Cycle;def ==(o);o===self;end;end
c=Cycle.new
begin;4611686018427387904===c;rescue SystemStackError;puts 'positive bignum';end
begin;(-4611686018427387905)===c;rescue SystemStackError;puts 'negative bignum';end
class Cycle;def ==(o);true;end;end
puts 4611686018427387904===c,(-4611686018427387905)===c
"""+"\n";
 private const string stage0="""
module Later;end;module NewMark;end
class Value;def ==(o);puts 'eq1';false;end;end
$x=Value.new;$y=Object.new
"""+"\n";
 private const string stage1="""
class Value;def ==(o);puts 'eq2';true;end;end
class << $y;include Later;end
"""+"\n";
 private const string stage2="""
module Later;include NewMark;end
class Value;def ===(o);puts 'override';super;end;end
"""+"\n";
 private const string probe="""
puts $x===$x,$x===nil,Later===$y,NewMark===$y
"""+"\n";
}
