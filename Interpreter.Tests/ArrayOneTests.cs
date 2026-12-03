using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayOneTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"962fc96f4c5ac75abdfaa5136706588c65dce5c7d0fb78b971fb38089d649355",json,optimize,exits];
   yield return ["pattern",pattern,"d2507284e292f9e0e2cea50258a8bb72128652e8c1df05ce4c04371a23c93f7a",json,optimize,exits];
   yield return ["builtin_patterns",builtin_patterns,"9bd6286c32c5819e8b053ac58f4e21af5843c117fffaf5de4a0cc70cf5fcb589",json,optimize,exits];
   yield return ["block_mutation",block_mutation,"6074528ad870b6409bcd8e6391a4efec249126a2b3b55adb1b4349f21f6b4bf5",json,optimize,exits];
   yield return ["pattern_mutation",pattern_mutation,"77b4b30300c40e42bf4ee2a5f087b23e2a7927a1147d857a7a5557b637c7bcaf",json,optimize,exits];
   yield return ["warning",warning,"db636b27158072ff40ded2f4b3e55c0e3e7400b57fc04a1847aa769ba4740647",json,optimize,exits];
   yield return ["warning_clear",warning_clear,"5e67a427f6539fe731330bd6e3ca1a0e398348cc4e1c0775fd97a3afe4540d30",json,optimize,exits];
   yield return ["arguments",arguments,"01b6e9631fa12e998a7b0655ea6595eb587816239632e612977b4a70f2c7a441",json,optimize,exits];
   yield return ["control",control,"242cc679c3ffa00738255f79b853afd7af56e1bd46acf61d40b81c652a65ba90",json,optimize,exits];
   yield return ["pattern_errors",pattern_errors,"0f425e98550c64f907fbcac878dceba9d5842c06eb62ab5309d7e37efd074d2c",json,optimize,exits];
   yield return ["current_private",current_private,"3b5a90088482596a265bfab4d0d7a0784acaafb623d4fcca926ac2db06b2d98d",json,optimize,exits];
   yield return ["bypass",bypass,"36768a89e8faf166700f48bc8df99361609e43956dd7d2bffebde9439ea5033c",json,optimize,exits];
   yield return ["dispatch",dispatch,"d0158a1b253eca1a5df42938250c4b108de6076a87a6133f975a8fa88e240617",json,optimize,exits];
   yield return ["one_specific",one_specific,"31640712986e20e261bfb8bc71b4cac8135a418c7d56ad9599622f02b3d4e0b0",json,optimize,exits];
   yield return ["proc_patterns",proc_patterns,"a4c40b73f11321f93a249c17f3ea88ddfa5312f81765fda9024c930c64f626eb",json,optimize,exits];
   yield return ["warning_proc",warning_proc,"0337190ed168636cf7c632b4d1bc6da44d5fe868ecfd24e929f68d083f07f6c2",json,optimize,exits];
   yield return ["late_proc",late_proc,"53be58b9db604fb08b936d41409faf70901dae7670412631ec577106080c1398",json,optimize,exits];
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
 public void PreparedOneUsesCurrentMethod(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,stage0,json);using var call=runtime.PrepareBytecode(probe,useJson:json);call.Execute();
  Run(runtime,stage1,json);call.Execute();Run(runtime,stage2,json);call.Execute();
  Assert.Equal("1aae0f7d5724b2131ceb84f135a7538c8611bfa28f06f6994002f0bf44cd1ecf",Hash(output.ToString()));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void OnePreservesOwnedBorrowedFrozenSubclassMetadataAndReferences(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  Run(runtime,"class OneSource < Array;end;$sub=OneSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]",json);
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
   Run(runtime,"raise 'raw' unless $a.one?.equal?(true);raise 'block' unless $a.one?{|v|v.equal?($key)}.equal?(true);raise 'pattern' unless $a.one?($key).equal?(true);raise 'false' unless $a.one?(9).equal?(false);raise 'nil' unless $a.one?(nil).equal?(true);raise 'bool' unless $a.one?(false).equal?(true);raise 'all-false' unless $a.one?{false}.equal?(false);raise 'meta' unless $a.marker==17;raise 'sub' unless $a.class==OneSource || $a.class==Array",json);
   Assert.Same(backing,buffer.GetValue(a));Assert.Equal(owned,(bool)owns.GetValue(a)!);Assert.Equal(slots,backing.Cast<object>().ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void LogicalEmptyAndFalseySlotsIgnoreCapacity(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$a=[];$a.push(1,2,3,4,5,6,7,8);$a.clear;raise 'empty' unless $a.one?.equal?(false);$a.push(nil,false);raise 'falsey' unless $a.one?.equal?(false)",json);
  var a=Reference(Globals(runtime)["$a"]!);var type=a.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var buffer=(Array)type.GetField("buffer",flags)!.GetValue(a)!;Assert.True(buffer.Length>2);
  type.GetProperty("IsFrozen",flags)!.SetValue(a,true);
  Run(runtime,"raise 'frozen' unless $a.one?{false}.equal?(false);raise 'no-enum' unless $a.one?.equal?(false)",json);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void WarningHookKeepsSourcePrefixAndEmptyPrecedence(bool json)
 {
  var directory=Path.Combine(Path.GetTempPath(),"dotruby-one-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
  try
  {
   var path=Path.Combine(directory,"predicate.rb");File.WriteAllText(path,"module Warning;class << self;def warn(m);$warning=m;end;end;end;[1].one?(1){raise 'ignored'}");
   var runtime=new RubyInterpreter(TextWriter.Null);using var script=json?runtime.PrepareFileJson(path):runtime.PrepareFile(path);script.Execute();
   using var output=new StringWriter{NewLine="\n"};
   var warning=Reference(Globals(runtime)["$warning"]!);
   Assert.Equal(path+": warning: given block not used\n",warning.GetType().GetProperty("Value")!.GetValue(warning));
   Run(runtime,"$warning=nil;[].one?(1){raise 'ignored'};raise 'empty-warning' unless $warning.nil?",json);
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
puts [].one?,[nil,false].one?,[nil,false,0].one?,[false,[]].one?,[nil,''].one?
puts [].one?{raise 'empty'},[nil,false].one?{|v|v},[nil,false,0].one?{|v|v}
puts [1,2].one?(2),[1,2].one?(3),[nil,false].one?(nil),[nil,false].one?(false)
puts [1].one?(**{}),[[1,2],[3]].one?{|x,y|x==1 && y==2}
class OneTruthy;def !;raise 'not';end;def nil?;raise 'nil';end;def ==(v);raise 'equal';end;end
puts [OneTruthy.new].one?,[1].one?{OneTruthy.new}
class FalseClass;def !;raise 'false-not';end;def nil?;raise 'false-nil';end;end
puts [false].one?,[1].one?{false}

""";
 private const string pattern="""
class OnePattern
def initialize(v);@v=v;end
def ===(x);puts 'pattern';@v;end
private :===
def ==(x);raise 'wrong-equal';end
def to_ary;raise 'coerce';end
end
class OneElement;def ===(x);raise 'reversed';end;def ==(x);raise 'equal-element';end;end
[nil,false,true,0,[],Object.new].each{|v|puts [1,2].one?(OnePattern.new(v))}
puts [OneElement.new].one?(OnePattern.new(true))
class Object;def ===(v);puts 'self-pattern';false;end;end
x=Object.new;puts [x].one?(x)

""";
 private const string builtin_patterns="""
module OneMember;end
x=Object.new;class << x;include OneMember;end
puts [x].one?(OneMember),[Object.new].one?(OneMember),[1].one?(Integer),[nil,1.0].one?(1)
puts [:a].one?(:a),['a'].one?('a'),[2].one?(1..3)
class OneReverse;def ==(v);puts v;0;end;private :==;end
puts [OneReverse.new].one?(1),[OneReverse.new].one?(1.5)

""";
 private const string block_mutation="""
a=[1,2];puts a.one?{|v|puts v;a<<3 if v==1;v==3},a
a=[1,2,3];puts a.one?{|v|puts v;a.clear;false},a.length
a=[1,2,3];puts a.one?{|v|puts v;a.shift if v==1;v==3},a
a=[1,2];puts a.one?{|v|puts v;a.replace([7,8,9]) if v==1;v==9},a
a=[1,2];puts a.one?{|v|a[0]=9;puts v;v==1},a
a=[1,2];puts a.one?{|v|a.clear;true},a.length
a=[1];puts a.one?{|v|a[3]=9;false},a

""";
 private const string pattern_mutation="""
class OneGrow;def ===(v);puts v;$a<<3 if v==1;v==3;end;private :===;end
$a=[1,2];puts $a.one?(OneGrow.new),$a
class OneShrink;def ===(v);puts v;$a.clear;true;end;end
$a=[1,2];puts $a.one?(OneShrink.new),$a.length
class OneReplace;def ===(v);puts v;$a.replace([7,8,9]) if v==1;v==9;end;end
$a=[1,2];puts $a.one?(OneReplace.new),$a
class OneReenter;def ===(v);return false if @entered;@entered=true;$a.one?(2);end;end
$a=[1,2];puts $a.one?(OneReenter.new)

""";
 private const string warning="""
module Warning;class << self;def warn(message);puts 'warning',message.include?('warning: given block not used');$a<<9;raise 'warn-error' if $err;end;end;end
class OneWarnPattern;def ===(v);puts v;v==9;end;end
$a=[];puts $a.one?(OneWarnPattern.new){raise 'ignored'},$a.length
$a=[1];puts $a.one?(OneWarnPattern.new){raise 'ignored'},$a.length
$err=true;$a=[1];begin;$a.one?(OneWarnPattern.new){raise 'ignored'};rescue RuntimeError=>e;puts e.message;end;puts $a

""";
 private const string warning_clear="""
module Warning;class << self;def warn(message);puts 'warning';$a.clear;end;end;end
class OneUnusedPattern;def ===(v);raise 'unused-pattern';end;end
$a=[1];puts $a.one?(OneUnusedPattern.new){raise 'ignored'},$a.length

""";
 private const string arguments="""
module Warning;class << self;def warn(m);raise 'warning';end;end;end
def one_arg;puts 'arg';1;end
begin;[].one?(one_arg,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[1].one?(one_arg,2);rescue ArgumentError=>e;puts e.message;end
$a=[1];def one_clear;$a.clear;puts 'eval';1;end
puts $a.one?(one_clear){raise 'block'},$a.length

""";
 private const string control="""
a=[1,2,3];puts a.one?{|v|begin;break 37 if v==2;false;ensure;puts 'ensure';end}
puts a.one?{|v|next true if v==2;false}
i=0;puts a.one?{|v|i=i+1;redo if i==1;puts v;i>2},i
class OneReturn;def run(a);a.one?{|v|return 43 if v==2;false};end;end
puts OneReturn.new.run(a)
begin;a.one?{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a

""";
 private const string pattern_errors="""
class OneRaise;def ===(v);$a<<9;raise 'pattern';end;end
$a=[1];begin;$a.one?(OneRaise.new);rescue RuntimeError=>e;puts e.message;end;puts $a
class OneNoArg;def ===;raise 'body';end;end
begin;[1].one?(OneNoArg.new);rescue ArgumentError=>e;puts e.message;end
puts [].one?(OneNoArg.new)

""";
 private const string current_private="""
class OneChange
def ===(v);puts 'first';class << self;def ===(v);puts 'second';true;end;private :===;end;false;end
private :===
end
puts [1,2].one?(OneChange.new)
class OneShort;def ===(v);puts 'first';class << self;def ===(v);raise 'late';end;end;$a.clear;true;end;end
$a=[1,2];puts $a.one?(OneShort.new),$a.length

""";
 private const string bypass="""
class Array
def each;raise 'each';end
def [];raise 'aref';end
def length;raise 'length';end
def size;raise 'size';end
def empty?;raise 'empty';end
end
puts [nil,false,0].one?,[1,2].one?(2),[1,2].one?{|v|v==2}

""";
 private const string dispatch="""
module OnePrefix;def one?;puts 'prefix';super;end;end
class Array;prepend OnePrefix;end
puts [1,2].one?{|v|v==2}
a=[1];class << a;def one?;puts 'singleton';yield 7;11;end;end
puts a.one?{|v|puts v}
class Array;private :one?;end
begin;[1].one?;rescue NoMethodError;puts 'private';end

""";
 private const string one_specific="""
puts [].one?,[nil,false].one?,[true,false].one?,[true,true].one?,[0,'',[]].one?
x=Object.new;puts [x,x].one?,[x,x].one?{|v|v},[x,x].one?(Object)
a=[1,2,3];puts a.one?{|v|puts v;true}
a=[1,2];puts a.one?{|v|puts v;a<<3 if v==1;v==1 || v==3},a
class OneGrow;def ===(v);puts v;$a<<3 if v==1;v==1 || v==3;end;private :===;end
$a=[1,2];puts $a.one?(OneGrow.new),$a
[true,false].each{|result|a=[1,2];puts a.one?{|v|a.clear;result},a.length}
a=[1,2];puts a.one?{|v|puts v;a.replace([9]) if v==1;true},a
class OneLate;def ===(v);puts v;raise 'late-pattern' if v==2;true;end;private :===;end
begin;[1,2].one?(OneLate.new);rescue RuntimeError=>e;puts e.message;end
begin;[1,2].one?{|v|puts v;raise 'late-block' if v==2;true};rescue RuntimeError=>e;puts e.message;end
class OneLateChange;def ===(v);puts 'first';class << self;def ===(v);puts 'second';true;end;private :===;end;true;end;private :===;end
puts [1,2,3].one?(OneLateChange.new)
class OneReentry;def ===(v);puts v;return false if @entered;@entered=true;puts $a.one?{|x|x==2};true;end;end
$a=[1,2];puts $a.one?(OneReentry.new)
puts [1,2].one?{|v|break false},[1,2].one?{|v|break true},[1,2].one?{|v|break nil}
class OneReturn;def run;[1,2].one?{|v|return false if v==2;true};end;end
puts OneReturn.new.run

""";
 private const string proc_patterns="""
p=->(v){puts v;v>1};puts [1,2,3].one?(p),[].one?(p),[0,1].one?(p)
class Proc;def call(v);raise 'call-override';end;end
p=->(v){v>1};puts [1,2].one?(p),[0,1].one?(p)
p=->(v){puts 'private-proc';v==2};class << p;private :===;end
puts [1,2,3].one?(p)
p=->(v){$a.clear;true};$a=[1,2];puts $a.one?(p),$a.length
p=->(v){$a.clear;false};$a=[1,2];puts $a.one?(p),$a.length
p=->(v){raise 'proc-error'};begin;[1].one?(p);rescue RuntimeError=>e;puts e.message;end
p=->(){raise 'proc-body'};begin;[1].one?(p);rescue ArgumentError=>e;puts e.message;end

""";
 private const string warning_proc="""
module Warning;class << self;def warn(m);puts 'warning';$a<<2;end;end;end
p=->(v){puts v;v==2};$a=[];puts $a.one?(p){raise 'unused'},$a.length
$a=[1];puts $a.one?(p){raise 'unused'},$a.length

""";
 private const string late_proc="""
p=->(v){puts v;raise 'late-proc' if v==2;true};begin;[1,2].one?(p);rescue RuntimeError=>e;puts e.message;end
p=->(v){puts v;true};puts [1,2,3].one?(p)
p=->(v){puts v;$a<<2 if v==1;true};class << p;private :===;end
$a=[1];puts $a.one?(p),$a
class Proc;def call(v);raise 'public-call';end;end
p=->(v){puts v;v==2};puts [1,2,3].one?(p)

""";
 private const string stage0="""
$a=[1,2]
""";
 private const string stage1="""
class Array;def one?;puts "late";yield 7;11;end;end
""";
 private const string stage2="""
class Array;private :one?;end
""";
 private const string probe="""
begin;puts $a.one?{|v|v==2};rescue NoMethodError;puts "private";end
""";
}
