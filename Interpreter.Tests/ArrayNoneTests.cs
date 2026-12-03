using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayNoneTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"e704c2755e9295457a0452076c3ac7c45a5d605d83872dd91bfddb4e3f823a87",json,optimize,exits];
   yield return ["pattern",pattern,"2bacc275c4d91e983b743101593a31b581f6c451afac88bedf4bbb8e10967e91",json,optimize,exits];
   yield return ["builtin_patterns",builtin_patterns,"550c89d8865af8fa350c37309c6cbe7fe2b8ab881eb252275789af71fdbde51e",json,optimize,exits];
   yield return ["block_mutation",block_mutation,"65e549de32c43a8ea97cac292fc3be2c5eef96cbc3c73a10437dac200538f2a8",json,optimize,exits];
   yield return ["pattern_mutation",pattern_mutation,"dd3d4cbab616ac05b613d077616f4eddba05f2c67cda54022f0b62b6a65ce909",json,optimize,exits];
   yield return ["warning",warning,"daecc9d3df0538270d33234f3771dffcdcc6b7533848d8f91b38fa5d69e7bded",json,optimize,exits];
   yield return ["warning_clear",warning_clear,"28ee6f6024ced599689139fbe2d31e3027820bad2e81c6098aeeea3560b2e57a",json,optimize,exits];
   yield return ["arguments",arguments,"8c84d7eca857f233c28f921ee6c0a3257b09c02e266c3caa88bcc3236fab6cf3",json,optimize,exits];
   yield return ["control",control,"de4da2ea8b323c5e3656b0c7f39578a2e70426e9464cb9a1513930476ca90429",json,optimize,exits];
   yield return ["pattern_errors",pattern_errors,"eea0294543ce7b46619359d26a542c47a43ceacc8493e0f3220de3688c0149af",json,optimize,exits];
   yield return ["current_private",current_private,"9ed1aa9ac7d5c806e464ca255eaa44b7da786b9903ef3a97c497b7823b9df35f",json,optimize,exits];
   yield return ["bypass",bypass,"7330e2de0f2a2f3b818a026b32d7b58a9aa78833f31eda1804e8a45b00464c2e",json,optimize,exits];
   yield return ["dispatch",dispatch,"2d6d4909a3c5ceb2df6174eb31789eb9fa438cab1b1708ccaf69ebe8d0463068",json,optimize,exits];
   yield return ["none_specific",none_specific,"ece0e1e95fc57055bbb9fa1f62caf9ef2816e00f6c92e35e6a9fe5db9e371d8d",json,optimize,exits];
   yield return ["proc_patterns",proc_patterns,"f3c30ab058877285656a0cf9f132418da60170568496764334992334ba348df4",json,optimize,exits];
   yield return ["warning_proc",warning_proc,"4bd7e34b41bc000232ca686d4c76ccb540c377068506dfcf42f57b65df715bd8",json,optimize,exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);
  Assert.Equal(expected,Hash(output.ToString()));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedNoneUsesCurrentMethod(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,stage0,json);using var call=runtime.PrepareBytecode(probe,useJson:json);call.Execute();
  Run(runtime,stage1,json);call.Execute();Run(runtime,stage2,json);call.Execute();
  Assert.Equal("c4696c387353c7505c781e8f65a5c31efd50dbb443535e4a006ccc1835d3c2c5",Hash(output.ToString()));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void NonePreservesOwnedBorrowedFrozenSubclassMetadataAndReferences(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  Run(runtime,"class NoneSource < Array;end;$sub=NoneSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]",json);
  var seed=Reference(globals["$seed"]!);var type=seed.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var buffer=type.GetField("buffer",flags)!;var owns=type.GetField("ownsBuffer",flags)!;
  foreach(var owned in new[]{false,true})
  foreach(var frozen in new[]{false,true})
  {
   object a;
   if(owned){Run(runtime,"$a=[];$a.push($key,nil,false,4,5,6,7,8);$a.pop(5)",json);a=Reference(globals["$a"]!);}
   else{
    var external=(Array)((Array)buffer.GetValue(seed)!).Clone();
    a=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),external]);
    globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[a]);
   }
   Run(runtime,"class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed",json);
   type.GetProperty("IsFrozen",flags)!.SetValue(a,frozen);
   var fields=type.GetFields(flags).Concat(typeof(RubyObject).GetFields(flags)).ToArray();var metadata=fields.Select(f=>f.GetValue(a)).ToArray();
   var backing=(Array)buffer.GetValue(a)!;var slots=backing.Cast<object>().ToArray();
   var key=Reference(globals["$key"]!);var cacheFields=key.GetType().GetFields(flags);var cache=cacheFields.Select(f=>f.GetValue(key)).ToArray();
   Run(runtime,"raise 'raw' unless $a.none?.equal?(false);raise 'block' unless $a.none?{|v|v.equal?($key)}.equal?(false);raise 'pattern' unless $a.none?($key).equal?(false);raise 'false' unless $a.none?(9).equal?(true);raise 'nil' unless $a.none?(nil).equal?(false);raise 'bool' unless $a.none?(false).equal?(false);raise 'all-false' unless $a.none?{false}.equal?(true);raise 'meta' unless $a.marker==17;raise 'sub' unless $a.class==NoneSource || $a.class==Array",json);
   Assert.Same(backing,buffer.GetValue(a));Assert.Equal(owned,(bool)owns.GetValue(a)!);Assert.Equal(slots,backing.Cast<object>().ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void LogicalEmptyAndFalseySlotsIgnoreCapacity(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$a=[];$a.push(1,2,3,4,5,6,7,8);$a.clear;raise 'empty' unless $a.none?.equal?(true);$a.push(nil,false);raise 'falsey' unless $a.none?.equal?(true)",json);
  var a=Reference(Globals(runtime)["$a"]!);var type=a.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var buffer=(Array)type.GetField("buffer",flags)!.GetValue(a)!;Assert.True(buffer.Length>2);
  type.GetProperty("IsFrozen",flags)!.SetValue(a,true);
  Run(runtime,"raise 'frozen' unless $a.none?{false}.equal?(true);raise 'no-enum' unless $a.none?.equal?(true)",json);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void WarningHookKeepsSourcePrefixAndEmptyPrecedence(bool json)
 {
  var directory=Path.Combine(Path.GetTempPath(),"dotruby-none-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
  try
  {
   var path=Path.Combine(directory,"predicate.rb");File.WriteAllText(path,"module Warning;class << self;def warn(m);$warning=m;end;end;end;[1].none?(1){raise 'ignored'}");
   var runtime=new RubyInterpreter(TextWriter.Null);using var script=json?runtime.PrepareFileJson(path):runtime.PrepareFile(path);script.Execute();
   using var output=new StringWriter{NewLine="\n"};
   var warning=Reference(Globals(runtime)["$warning"]!);
   Assert.Equal(path+": warning: given block not used\n",warning.GetType().GetProperty("Value")!.GetValue(warning));
   Run(runtime,"$warning=nil;[].none?(1){raise 'ignored'};raise 'empty-warning' unless $warning.nil?",json);
  }
  finally{Directory.Delete(directory,true);}
 }
 private static readonly BindingFlags Hidden=BindingFlags.NonPublic|BindingFlags.Instance;
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",Hidden)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private static void Run(RubyInterpreter runtime,string code,bool json){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
 private static string Hash(string text)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text))).ToLowerInvariant();
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string basic="""
puts [].none?,[nil,false].none?,[nil,false,0].none?,[false,[]].none?,[nil,''].none?
puts [].none?{raise 'empty'},[nil,false].none?{|v|v},[nil,false,0].none?{|v|v}
puts [1,2].none?(2),[1,2].none?(3),[nil,false].none?(nil),[nil,false].none?(false)
puts [1].none?(**{}),[[1,2],[3]].none?{|x,y|x==1 && y==2}
class NoneTruthy;def !;raise 'not';end;def nil?;raise 'nil';end;def ==(v);raise 'equal';end;end
puts [NoneTruthy.new].none?,[1].none?{NoneTruthy.new}
class FalseClass;def !;raise 'false-not';end;def nil?;raise 'false-nil';end;end
puts [false].none?,[1].none?{false}

""";
 private const string pattern="""
class NonePattern
def initialize(v);@v=v;end
def ===(x);puts 'pattern';@v;end
private :===
def ==(x);raise 'wrong-equal';end
def to_ary;raise 'coerce';end
end
class NoneElement;def ===(x);raise 'reversed';end;def ==(x);raise 'equal-element';end;end
[nil,false,true,0,[],Object.new].each{|v|puts [1,2].none?(NonePattern.new(v))}
puts [NoneElement.new].none?(NonePattern.new(true))
class Object;def ===(v);puts 'self-pattern';false;end;end
x=Object.new;puts [x].none?(x)

""";
 private const string builtin_patterns="""
module NoneMember;end
x=Object.new;class << x;include NoneMember;end
puts [x].none?(NoneMember),[Object.new].none?(NoneMember),[1].none?(Integer),[nil,1.0].none?(1)
puts [:a].none?(:a),['a'].none?('a'),[2].none?(1..3)
class NoneReverse;def ==(v);puts v;0;end;private :==;end
puts [NoneReverse.new].none?(1),[NoneReverse.new].none?(1.5)

""";
 private const string block_mutation="""
a=[1,2];puts a.none?{|v|puts v;a<<3 if v==1;v==3},a
a=[1,2,3];puts a.none?{|v|puts v;a.clear;false},a.length
a=[1,2,3];puts a.none?{|v|puts v;a.shift if v==1;v==3},a
a=[1,2];puts a.none?{|v|puts v;a.replace([7,8,9]) if v==1;v==9},a
a=[1,2];puts a.none?{|v|a[0]=9;puts v;v==1},a
a=[1,2];puts a.none?{|v|a.clear;true},a.length
a=[1];puts a.none?{|v|a[3]=9;false},a

""";
 private const string pattern_mutation="""
class NoneGrow;def ===(v);puts v;$a<<3 if v==1;v==3;end;private :===;end
$a=[1,2];puts $a.none?(NoneGrow.new),$a
class NoneShrink;def ===(v);puts v;$a.clear;true;end;end
$a=[1,2];puts $a.none?(NoneShrink.new),$a.length
class NoneReplace;def ===(v);puts v;$a.replace([7,8,9]) if v==1;v==9;end;end
$a=[1,2];puts $a.none?(NoneReplace.new),$a
class NoneReenter;def ===(v);return false if @entered;@entered=true;$a.none?(2);end;end
$a=[1,2];puts $a.none?(NoneReenter.new)

""";
 private const string warning="""
module Warning;class << self;def warn(message);puts 'warning',message.include?('warning: given block not used');$a<<9;raise 'warn-error' if $err;end;end;end
class NoneWarnPattern;def ===(v);puts v;v==9;end;end
$a=[];puts $a.none?(NoneWarnPattern.new){raise 'ignored'},$a.length
$a=[1];puts $a.none?(NoneWarnPattern.new){raise 'ignored'},$a.length
$err=true;$a=[1];begin;$a.none?(NoneWarnPattern.new){raise 'ignored'};rescue RuntimeError=>e;puts e.message;end;puts $a

""";
 private const string warning_clear="""
module Warning;class << self;def warn(message);puts 'warning';$a.clear;end;end;end
class NoneUnusedPattern;def ===(v);raise 'unused-pattern';end;end
$a=[1];puts $a.none?(NoneUnusedPattern.new){raise 'ignored'},$a.length

""";
 private const string arguments="""
module Warning;class << self;def warn(m);raise 'warning';end;end;end
def none_arg;puts 'arg';1;end
begin;[].none?(none_arg,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[1].none?(none_arg,2);rescue ArgumentError=>e;puts e.message;end
$a=[1];def none_clear;$a.clear;puts 'eval';1;end
puts $a.none?(none_clear){raise 'block'},$a.length

""";
 private const string control="""
a=[1,2,3];puts a.none?{|v|begin;break 37 if v==2;false;ensure;puts 'ensure';end}
puts a.none?{|v|next true if v==2;false}
i=0;puts a.none?{|v|i=i+1;redo if i==1;puts v;i>2},i
class NoneReturn;def run(a);a.none?{|v|return 43 if v==2;false};end;end
puts NoneReturn.new.run(a)
begin;a.none?{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a

""";
 private const string pattern_errors="""
class NoneRaise;def ===(v);$a<<9;raise 'pattern';end;end
$a=[1];begin;$a.none?(NoneRaise.new);rescue RuntimeError=>e;puts e.message;end;puts $a
class NoneNoArg;def ===;raise 'body';end;end
begin;[1].none?(NoneNoArg.new);rescue ArgumentError=>e;puts e.message;end
puts [].none?(NoneNoArg.new)

""";
 private const string current_private="""
class NoneChange
def ===(v);puts 'first';class << self;def ===(v);puts 'second';true;end;private :===;end;false;end
private :===
end
puts [1,2].none?(NoneChange.new)
class NoneShort;def ===(v);puts 'first';class << self;def ===(v);raise 'late';end;end;$a.clear;true;end;end
$a=[1,2];puts $a.none?(NoneShort.new),$a.length

""";
 private const string bypass="""
class Array
def each;raise 'each';end
def [];raise 'aref';end
def length;raise 'length';end
def size;raise 'size';end
def empty?;raise 'empty';end
end
puts [nil,false,0].none?,[1,2].none?(2),[1,2].none?{|v|v==2}

""";
 private const string dispatch="""
module NonePrefix;def none?;puts 'prefix';super;end;end
class Array;prepend NonePrefix;end
puts [1,2].none?{|v|v==2}
a=[1];class << a;def none?;puts 'singleton';yield 7;11;end;end
puts a.none?{|v|puts v}
class Array;private :none?;end
begin;[1].none?;rescue NoMethodError;puts 'private';end

""";
 private const string none_specific="""
puts [true,false].none?,[false,true].none?,[nil,false].none?,[0,'',[]].none?
a=[1,2];puts a.none?{|v|puts v;a.clear;true},a.length
a=[1,2];puts a.none?{|v|puts v;a.clear;false},a.length
class NoneLive;def ===(v);puts v;$a<<3 if v==1;v==3;end;private :===;end
$a=[1,2];puts $a.none?(NoneLive.new),$a
class NoneChange;def ===(v);puts 'first';class << self;def ===(v);puts 'second';true;end;private :===;end;false;end;private :===;end
puts [1,2].none?(NoneChange.new)
class NoneClearHit;def ===(v);$a.clear;true;end;end
$a=[1,2];puts $a.none?(NoneClearHit.new),$a.length
puts [1,2].none?{|v|break false},[1,2].none?{|v|break true},[1,2].none?{|v|break nil}
class NoneReturn;def run;[1,2].none?{|v|return false if v==2;false};end;end
puts NoneReturn.new.run

""";
 private const string proc_patterns="""
p=->(v){puts v;v>1};puts [1,2,3].none?(p),[].none?(p),[0,1].none?(p)
class Proc;def call(v);raise 'call-override';end;end
p=->(v){v>1};puts [1,2].none?(p),[0,1].none?(p)
p=->(v){puts 'private-proc';v==2};class << p;private :===;end
puts [1,2,3].none?(p)
p=->(v){$a.clear;true};$a=[1,2];puts $a.none?(p),$a.length
p=->(v){$a.clear;false};$a=[1,2];puts $a.none?(p),$a.length
p=->(v){raise 'proc-error'};begin;[1].none?(p);rescue RuntimeError=>e;puts e.message;end
p=->(){raise 'proc-body'};begin;[1].none?(p);rescue ArgumentError=>e;puts e.message;end

""";
 private const string warning_proc="""
module Warning;class << self;def warn(m);puts 'warning';$a<<2;end;end;end
p=->(v){puts v;v==2};$a=[];puts $a.none?(p){raise 'unused'},$a.length
$a=[1];puts $a.none?(p){raise 'unused'},$a.length

""";
 private const string stage0="""
$a=[1,2]
""";
 private const string stage1="""
class Array;def none?;puts "late";yield 7;11;end;end
""";
 private const string stage2="""
class Array;private :none?;end
""";
 private const string probe="""
begin;puts $a.none?{|v|v==2};rescue NoMethodError;puts "private";end
""";
}
