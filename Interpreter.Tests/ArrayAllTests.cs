using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayAllTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"b3f184648fcd105664828385b25b89cf369700a8c0f5482ced50052bbf99d433",json,optimize,exits];
   yield return ["pattern",pattern,"619fc3a9e78d6e15d0d85b9713ecc9b12a1b006c1bf6509c43d2f1a8f84ce622",json,optimize,exits];
   yield return ["builtin_patterns",builtin_patterns,"694d9b877f02e4c4d29127b062538199a014fcd79dbb26fc036a4ea542d48292",json,optimize,exits];
   yield return ["block_mutation",block_mutation,"b5754d3534eb0e3fcb70f2e97de2f4526b88c1018ae637af2add1241ddd6b61b",json,optimize,exits];
   yield return ["pattern_mutation",pattern_mutation,"bad54c1ee9e5ed751179db0fd99ebcb299b31287ad12fd271d4661aac4382f8e",json,optimize,exits];
   yield return ["warning",warning,"ade18b985804152d27fbf36a0e4b89e89b8b87a4bf875914a932f773f30379ec",json,optimize,exits];
   yield return ["warning_clear",warning_clear,"28ee6f6024ced599689139fbe2d31e3027820bad2e81c6098aeeea3560b2e57a",json,optimize,exits];
   yield return ["arguments",arguments,"8c84d7eca857f233c28f921ee6c0a3257b09c02e266c3caa88bcc3236fab6cf3",json,optimize,exits];
   yield return ["control",control,"831d184f137a7253c4c6f9795d56b5c148afdcc8ba8cd7ab9788b0d8fdcc82a9",json,optimize,exits];
   yield return ["pattern_errors",pattern_errors,"eea0294543ce7b46619359d26a542c47a43ceacc8493e0f3220de3688c0149af",json,optimize,exits];
   yield return ["current_private",current_private,"8c1080c66e55c43bd41efbf87a924c7558ab72afdc6e6d43972f94c8d0be6a57",json,optimize,exits];
   yield return ["bypass",bypass,"7330e2de0f2a2f3b818a026b32d7b58a9aa78833f31eda1804e8a45b00464c2e",json,optimize,exits];
   yield return ["dispatch",dispatch,"2d6d4909a3c5ceb2df6174eb31789eb9fa438cab1b1708ccaf69ebe8d0463068",json,optimize,exits];
   yield return ["universal",universal,"aa8fa94bd09f41e3c16c31e4d3d0d08b5802ae94a35261045b12d424093fdfab",json,optimize,exits];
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
 public void PreparedAllUsesCurrentMethod(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,stage0,json);using var call=runtime.PrepareBytecode(probe,useJson:json);call.Execute();
  Run(runtime,stage1,json);call.Execute();Run(runtime,stage2,json);call.Execute();
  Assert.Equal("c4696c387353c7505c781e8f65a5c31efd50dbb443535e4a006ccc1835d3c2c5",Hash(output.ToString()));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void AllPreservesOwnedBorrowedFrozenSubclassMetadataAndReferences(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  Run(runtime,"class AllSource < Array;end;$sub=AllSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]",json);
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
   Run(runtime,"raise 'raw' unless $a.all?.equal?(false);raise 'block' unless $a.all?{|v|v.equal?($key)}.equal?(false);raise 'pattern' unless $a.all?($key).equal?(false);raise 'false' unless $a.all?(9).equal?(false);raise 'nil' unless $a.all?(nil).equal?(false);raise 'bool' unless $a.all?(false).equal?(false);raise 'all-false' unless $a.all?{false}.equal?(false);raise 'all-true' unless $a.all?{true}.equal?(true);raise 'all-types' unless $a.all?(Object).equal?(true);raise 'meta' unless $a.marker==17;raise 'sub' unless $a.class==AllSource || $a.class==Array",json);
   Assert.Same(backing,buffer.GetValue(a));Assert.Equal(owned,(bool)owns.GetValue(a)!);Assert.Equal(slots,backing.Cast<object>().ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void LogicalEmptyAndFalseySlotsIgnoreCapacity(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$a=[];$a.push(1,2,3,4,5,6,7,8);$a.clear;raise 'empty' unless $a.all?.equal?(true);$a.push(nil,false);raise 'falsey' unless $a.all?.equal?(false)",json);
  var a=Reference(Globals(runtime)["$a"]!);var type=a.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var buffer=(Array)type.GetField("buffer",flags)!.GetValue(a)!;Assert.True(buffer.Length>2);
  type.GetProperty("IsFrozen",flags)!.SetValue(a,true);
  Run(runtime,"raise 'frozen' unless $a.all?{false}.equal?(false);raise 'no-enum' unless $a.all?.equal?(false)",json);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void WarningHookKeepsSourcePrefixAndEmptyPrecedence(bool json)
 {
  var directory=Path.Combine(Path.GetTempPath(),"dotruby-all-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
  try
  {
   var path=Path.Combine(directory,"predicate.rb");File.WriteAllText(path,"module Warning;class << self;def warn(m);$warning=m;end;end;end;[1].all?(1){raise 'ignored'}");
   var runtime=new RubyInterpreter(TextWriter.Null);using var script=json?runtime.PrepareFileJson(path):runtime.PrepareFile(path);script.Execute();
   using var output=new StringWriter{NewLine="\n"};
   var warning=Reference(Globals(runtime)["$warning"]!);
   Assert.Equal(path+": warning: given block not used\n",warning.GetType().GetProperty("Value")!.GetValue(warning));
   Run(runtime,"$warning=nil;[].all?(1){raise 'ignored'};raise 'empty-warning' unless $warning.nil?",json);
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
puts [].all?,[nil,false].all?,[nil,false,0].all?,[false,[]].all?,[nil,''].all?
puts [].all?{raise 'empty'},[nil,false].all?{|v|v},[nil,false,0].all?{|v|v}
puts [1,2].all?(2),[1,2].all?(3),[nil,false].all?(nil),[nil,false].all?(false)
puts [1].all?(**{}),[[1,2],[3]].all?{|x,y|x==1 && y==2}
class AllTruthy;def !;raise 'not';end;def nil?;raise 'nil';end;def ==(v);raise 'equal';end;end
puts [AllTruthy.new].all?,[1].all?{AllTruthy.new}
class FalseClass;def !;raise 'false-not';end;def nil?;raise 'false-nil';end;end
puts [false].all?,[1].all?{false}

""";
 private const string pattern="""
class AllPattern
def initialize(v);@v=v;end
def ===(x);puts 'pattern';@v;end
private :===
def ==(x);raise 'wrong-equal';end
def to_ary;raise 'coerce';end
end
class AllElement;def ===(x);raise 'reversed';end;def ==(x);raise 'equal-element';end;end
[nil,false,true,0,[],Object.new].each{|v|puts [1,2].all?(AllPattern.new(v))}
puts [AllElement.new].all?(AllPattern.new(true))
class Object;def ===(v);puts 'self-pattern';false;end;end
x=Object.new;puts [x].all?(x)

""";
 private const string builtin_patterns="""
module AllMember;end
x=Object.new;class << x;include AllMember;end
puts [x].all?(AllMember),[Object.new].all?(AllMember),[1].all?(Integer),[nil,1.0].all?(1)
puts [:a].all?(:a),['a'].all?('a'),[2].all?(1..3)
class AllReverse;def ==(v);puts v;0;end;private :==;end
puts [AllReverse.new].all?(1),[AllReverse.new].all?(1.5)

""";
 private const string block_mutation="""
a=[1,2];puts a.all?{|v|puts v;a<<3 if v==1;v==3},a
a=[1,2,3];puts a.all?{|v|puts v;a.clear;false},a.length
a=[1,2,3];puts a.all?{|v|puts v;a.shift if v==1;v==3},a
a=[1,2];puts a.all?{|v|puts v;a.replace([7,8,9]) if v==1;v==9},a
a=[1,2];puts a.all?{|v|a[0]=9;puts v;v==1},a
a=[1,2];puts a.all?{|v|a.clear;true},a.length
a=[1];puts a.all?{|v|a[3]=9;false},a

""";
 private const string pattern_mutation="""
class AllGrow;def ===(v);puts v;$a<<3 if v==1;v==3;end;private :===;end
$a=[1,2];puts $a.all?(AllGrow.new),$a
class AllShrink;def ===(v);puts v;$a.clear;true;end;end
$a=[1,2];puts $a.all?(AllShrink.new),$a.length
class AllReplace;def ===(v);puts v;$a.replace([7,8,9]) if v==1;v==9;end;end
$a=[1,2];puts $a.all?(AllReplace.new),$a
class AllReenter;def ===(v);return false if @entered;@entered=true;$a.all?(2);end;end
$a=[1,2];puts $a.all?(AllReenter.new)

""";
 private const string warning="""
module Warning;class << self;def warn(message);puts 'warning',message.include?('warning: given block not used');$a<<9;raise 'warn-error' if $err;end;end;end
class AllWarnPattern;def ===(v);puts v;v==9;end;end
$a=[];puts $a.all?(AllWarnPattern.new){raise 'ignored'},$a.length
$a=[1];puts $a.all?(AllWarnPattern.new){raise 'ignored'},$a.length
$err=true;$a=[1];begin;$a.all?(AllWarnPattern.new){raise 'ignored'};rescue RuntimeError=>e;puts e.message;end;puts $a

""";
 private const string warning_clear="""
module Warning;class << self;def warn(message);puts 'warning';$a.clear;end;end;end
class AllUnusedPattern;def ===(v);raise 'unused-pattern';end;end
$a=[1];puts $a.all?(AllUnusedPattern.new){raise 'ignored'},$a.length

""";
 private const string arguments="""
module Warning;class << self;def warn(m);raise 'warning';end;end;end
def all_arg;puts 'arg';1;end
begin;[].all?(all_arg,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[1].all?(all_arg,2);rescue ArgumentError=>e;puts e.message;end
$a=[1];def all_clear;$a.clear;puts 'eval';1;end
puts $a.all?(all_clear){raise 'block'},$a.length

""";
 private const string control="""
a=[1,2,3];puts a.all?{|v|begin;break 37 if v==2;false;ensure;puts 'ensure';end}
puts a.all?{|v|next true if v==2;false}
i=0;puts a.all?{|v|i=i+1;redo if i==1;puts v;i>2},i
class AllReturn;def run(a);a.all?{|v|return 43 if v==2;false};end;end
puts AllReturn.new.run(a)
begin;a.all?{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a

""";
 private const string pattern_errors="""
class AllRaise;def ===(v);$a<<9;raise 'pattern';end;end
$a=[1];begin;$a.all?(AllRaise.new);rescue RuntimeError=>e;puts e.message;end;puts $a
class AllNoArg;def ===;raise 'body';end;end
begin;[1].all?(AllNoArg.new);rescue ArgumentError=>e;puts e.message;end
puts [].all?(AllNoArg.new)

""";
 private const string current_private="""
class AllChange
def ===(v);puts 'first';class << self;def ===(v);puts 'second';true;end;private :===;end;false;end
private :===
end
puts [1,2].all?(AllChange.new)
class AllShort;def ===(v);puts 'first';class << self;def ===(v);raise 'late';end;end;$a.clear;true;end;end
$a=[1,2];puts $a.all?(AllShort.new),$a.length

""";
 private const string bypass="""
class Array
def each;raise 'each';end
def [];raise 'aref';end
def length;raise 'length';end
def size;raise 'size';end
def empty?;raise 'empty';end
end
puts [nil,false,0].all?,[1,2].all?(2),[1,2].all?{|v|v==2}

""";
 private const string dispatch="""
module AllPrefix;def all?;puts 'prefix';super;end;end
class Array;prepend AllPrefix;end
puts [1,2].all?{|v|v==2}
a=[1];class << a;def all?;puts 'singleton';yield 7;11;end;end
puts a.all?{|v|puts v}
class Array;private :all?;end
begin;[1].all?;rescue NoMethodError;puts 'private';end

""";
 private const string universal="""
puts [true,false].all?,[false,true].all?,[1,0,'',[],Object.new].all?
a=[1,2];puts a.all?{|v|puts v;a<<3 if v==1;v<3},a
a=[1,2];puts a.all?{|v|puts v;a.clear;false},a.length
a=[1,2];puts a.all?{|v|puts v;a.clear;true},a.length
a=[1];puts a.all?{|v|puts v;a[3]=9 if v==1;v},a
class AllLive;def ===(v);puts v;$a<<3 if v==1;v<3;end;private :===;end
$a=[1,2];puts $a.all?(AllLive.new),$a
class AllClearFalse;def ===(v);puts v;$a.clear;false;end;private :===;end
$a=[1,2];puts $a.all?(AllClearFalse.new),$a.length
class AllChangeTrue;def ===(v);puts 'first';class << self;def ===(v);puts 'second';false;end;private :===;end;true;end;private :===;end
puts [1,2].all?(AllChangeTrue.new)
class AllFalseFirst;def ===(v);puts 'first';class << self;def ===(v);raise 'late';end;end;false;end;end
puts [1,2].all?(AllFalseFirst.new)
a=[1,2,3];puts a.all?{|v|begin;break 37 if v==2;true;ensure;puts 'ensure-all';end}
puts [1,2,3].all?{|v|next false if v==2;true}
class AllReturnLive;def run(a);a.all?{|v|return 43 if v==2;true};end;end
puts AllReturnLive.new.run([1,2])

""";
 private const string stage0="""
$a=[1,2]
""";
 private const string stage1="""
class Array;def all?;puts "late";yield 7;11;end;end
""";
 private const string stage2="""
class Array;private :all?;end
""";
 private const string probe="""
begin;puts $a.all?{|v|v==2};rescue NoMethodError;puts "private";end
""";
}
