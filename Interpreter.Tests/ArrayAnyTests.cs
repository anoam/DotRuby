using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayAnyTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"962fc96f4c5ac75abdfaa5136706588c65dce5c7d0fb78b971fb38089d649355",json,optimize,exits];
   yield return ["pattern",pattern,"96528ad6a8ed38684fb17539151e44971acece264be9c106b0a0aa9d67e1899e",json,optimize,exits];
   yield return ["builtin_patterns",builtin_patterns,"9bd6286c32c5819e8b053ac58f4e21af5843c117fffaf5de4a0cc70cf5fcb589",json,optimize,exits];
   yield return ["block_mutation",block_mutation,"9332248d23a951cf4cffbde4b70a10071785e676092769373f7911b74cd6758e",json,optimize,exits];
   yield return ["pattern_mutation",pattern_mutation,"77b4b30300c40e42bf4ee2a5f087b23e2a7927a1147d857a7a5557b637c7bcaf",json,optimize,exits];
   yield return ["warning",warning,"db636b27158072ff40ded2f4b3e55c0e3e7400b57fc04a1847aa769ba4740647",json,optimize,exits];
   yield return ["warning_clear",warning_clear,"5e67a427f6539fe731330bd6e3ca1a0e398348cc4e1c0775fd97a3afe4540d30",json,optimize,exits];
   yield return ["arguments",arguments,"01b6e9631fa12e998a7b0655ea6595eb587816239632e612977b4a70f2c7a441",json,optimize,exits];
   yield return ["control",control,"1f1ba52c6ac232d8dcc9adc7e0fc1c322150bb051474e6705baeab761d4ae4ad",json,optimize,exits];
   yield return ["pattern_errors",pattern_errors,"0f425e98550c64f907fbcac878dceba9d5842c06eb62ab5309d7e37efd074d2c",json,optimize,exits];
   yield return ["current_private",current_private,"3b5a90088482596a265bfab4d0d7a0784acaafb623d4fcca926ac2db06b2d98d",json,optimize,exits];
   yield return ["bypass",bypass,"36768a89e8faf166700f48bc8df99361609e43956dd7d2bffebde9439ea5033c",json,optimize,exits];
   yield return ["dispatch",dispatch,"d0158a1b253eca1a5df42938250c4b108de6076a87a6133f975a8fa88e240617",json,optimize,exits];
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
 public void PreparedAnyUsesCurrentMethod(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,stage0,json);using var call=runtime.PrepareBytecode(probe,useJson:json);call.Execute();
  Run(runtime,stage1,json);call.Execute();Run(runtime,stage2,json);call.Execute();
  Assert.Equal("1aae0f7d5724b2131ceb84f135a7538c8611bfa28f06f6994002f0bf44cd1ecf",Hash(output.ToString()));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void AnyPreservesOwnedBorrowedFrozenSubclassMetadataAndReferences(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  Run(runtime,"class AnySource < Array;end;$sub=AnySource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]",json);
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
   Run(runtime,"raise 'raw' unless $a.any?.equal?(true);raise 'block' unless $a.any?{|v|v.equal?($key)}.equal?(true);raise 'pattern' unless $a.any?($key).equal?(true);raise 'false' unless $a.any?(9).equal?(false);raise 'nil' unless $a.any?(nil).equal?(true);raise 'bool' unless $a.any?(false).equal?(true);raise 'all-false' unless $a.any?{false}.equal?(false);raise 'meta' unless $a.marker==17;raise 'sub' unless $a.class==AnySource || $a.class==Array",json);
   Assert.Same(backing,buffer.GetValue(a));Assert.Equal(owned,(bool)owns.GetValue(a)!);Assert.Equal(slots,backing.Cast<object>().ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void LogicalEmptyAndFalseySlotsIgnoreCapacity(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$a=[];$a.push(1,2,3,4,5,6,7,8);$a.clear;raise 'empty' unless $a.any?.equal?(false);$a.push(nil,false);raise 'falsey' unless $a.any?.equal?(false)",json);
  var a=Reference(Globals(runtime)["$a"]!);var type=a.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var buffer=(Array)type.GetField("buffer",flags)!.GetValue(a)!;Assert.True(buffer.Length>2);
  type.GetProperty("IsFrozen",flags)!.SetValue(a,true);
  Run(runtime,"raise 'frozen' unless $a.any?{false}.equal?(false);raise 'no-enum' unless $a.any?.equal?(false)",json);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void WarningHookKeepsSourcePrefixAndEmptyPrecedence(bool json)
 {
  var directory=Path.Combine(Path.GetTempPath(),"dotruby-any-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(directory);
  try
  {
   var path=Path.Combine(directory,"predicate.rb");File.WriteAllText(path,"module Warning;class << self;def warn(m);$warning=m;end;end;end;[1].any?(1){raise 'ignored'}");
   var runtime=new RubyInterpreter(TextWriter.Null);using var script=json?runtime.PrepareFileJson(path):runtime.PrepareFile(path);script.Execute();
   using var output=new StringWriter{NewLine="\n"};
   var warning=Reference(Globals(runtime)["$warning"]!);
   Assert.Equal(path+": warning: given block not used\n",warning.GetType().GetProperty("Value")!.GetValue(warning));
   Run(runtime,"$warning=nil;[].any?(1){raise 'ignored'};raise 'empty-warning' unless $warning.nil?",json);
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
puts [].any?,[nil,false].any?,[nil,false,0].any?,[false,[]].any?,[nil,''].any?
puts [].any?{raise 'empty'},[nil,false].any?{|v|v},[nil,false,0].any?{|v|v}
puts [1,2].any?(2),[1,2].any?(3),[nil,false].any?(nil),[nil,false].any?(false)
puts [1].any?(**{}),[[1,2],[3]].any?{|x,y|x==1 && y==2}
class AnyTruthy;def !;raise 'not';end;def nil?;raise 'nil';end;def ==(v);raise 'equal';end;end
puts [AnyTruthy.new].any?,[1].any?{AnyTruthy.new}
class FalseClass;def !;raise 'false-not';end;def nil?;raise 'false-nil';end;end
puts [false].any?,[1].any?{false}

""";
 private const string pattern="""
class AnyPattern
def initialize(v);@v=v;end
def ===(x);puts 'pattern';@v;end
private :===
def ==(x);raise 'wrong-equal';end
def to_ary;raise 'coerce';end
end
class AnyElement;def ===(x);raise 'reversed';end;def ==(x);raise 'equal-element';end;end
[nil,false,true,0,[],Object.new].each{|v|puts [1,2].any?(AnyPattern.new(v))}
puts [AnyElement.new].any?(AnyPattern.new(true))
class Object;def ===(v);puts 'self-pattern';false;end;end
x=Object.new;puts [x].any?(x)

""";
 private const string builtin_patterns="""
module AnyMember;end
x=Object.new;class << x;include AnyMember;end
puts [x].any?(AnyMember),[Object.new].any?(AnyMember),[1].any?(Integer),[nil,1.0].any?(1)
puts [:a].any?(:a),['a'].any?('a'),[2].any?(1..3)
class AnyReverse;def ==(v);puts v;0;end;private :==;end
puts [AnyReverse.new].any?(1),[AnyReverse.new].any?(1.5)

""";
 private const string block_mutation="""
a=[1,2];puts a.any?{|v|puts v;a<<3 if v==1;v==3},a
a=[1,2,3];puts a.any?{|v|puts v;a.clear;false},a.length
a=[1,2,3];puts a.any?{|v|puts v;a.shift if v==1;v==3},a
a=[1,2];puts a.any?{|v|puts v;a.replace([7,8,9]) if v==1;v==9},a
a=[1,2];puts a.any?{|v|a[0]=9;puts v;v==1},a
a=[1,2];puts a.any?{|v|a.clear;true},a.length
a=[1];puts a.any?{|v|a[3]=9;false},a

""";
 private const string pattern_mutation="""
class AnyGrow;def ===(v);puts v;$a<<3 if v==1;v==3;end;private :===;end
$a=[1,2];puts $a.any?(AnyGrow.new),$a
class AnyShrink;def ===(v);puts v;$a.clear;true;end;end
$a=[1,2];puts $a.any?(AnyShrink.new),$a.length
class AnyReplace;def ===(v);puts v;$a.replace([7,8,9]) if v==1;v==9;end;end
$a=[1,2];puts $a.any?(AnyReplace.new),$a
class AnyReenter;def ===(v);return false if @entered;@entered=true;$a.any?(2);end;end
$a=[1,2];puts $a.any?(AnyReenter.new)

""";
 private const string warning="""
module Warning;class << self;def warn(message);puts 'warning',message.include?('warning: given block not used');$a<<9;raise 'warn-error' if $err;end;end;end
class AnyWarnPattern;def ===(v);puts v;v==9;end;end
$a=[];puts $a.any?(AnyWarnPattern.new){raise 'ignored'},$a.length
$a=[1];puts $a.any?(AnyWarnPattern.new){raise 'ignored'},$a.length
$err=true;$a=[1];begin;$a.any?(AnyWarnPattern.new){raise 'ignored'};rescue RuntimeError=>e;puts e.message;end;puts $a

""";
 private const string warning_clear="""
module Warning;class << self;def warn(message);puts 'warning';$a.clear;end;end;end
class AnyUnusedPattern;def ===(v);raise 'unused-pattern';end;end
$a=[1];puts $a.any?(AnyUnusedPattern.new){raise 'ignored'},$a.length

""";
 private const string arguments="""
module Warning;class << self;def warn(m);raise 'warning';end;end;end
def any_arg;puts 'arg';1;end
begin;[].any?(any_arg,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[1].any?(any_arg,2);rescue ArgumentError=>e;puts e.message;end
$a=[1];def any_clear;$a.clear;puts 'eval';1;end
puts $a.any?(any_clear){raise 'block'},$a.length

""";
 private const string control="""
a=[1,2,3];puts a.any?{|v|begin;break 37 if v==2;false;ensure;puts 'ensure';end}
puts a.any?{|v|next true if v==2;false}
i=0;puts a.any?{|v|i=i+1;redo if i==1;puts v;i>2},i
class AnyReturn;def run(a);a.any?{|v|return 43 if v==2;false};end;end
puts AnyReturn.new.run(a)
begin;a.any?{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a

""";
 private const string pattern_errors="""
class AnyRaise;def ===(v);$a<<9;raise 'pattern';end;end
$a=[1];begin;$a.any?(AnyRaise.new);rescue RuntimeError=>e;puts e.message;end;puts $a
class AnyNoArg;def ===;raise 'body';end;end
begin;[1].any?(AnyNoArg.new);rescue ArgumentError=>e;puts e.message;end
puts [].any?(AnyNoArg.new)

""";
 private const string current_private="""
class AnyChange
def ===(v);puts 'first';class << self;def ===(v);puts 'second';true;end;private :===;end;false;end
private :===
end
puts [1,2].any?(AnyChange.new)
class AnyShort;def ===(v);puts 'first';class << self;def ===(v);raise 'late';end;end;$a.clear;true;end;end
$a=[1,2];puts $a.any?(AnyShort.new),$a.length

""";
 private const string bypass="""
class Array
def each;raise 'each';end
def [];raise 'aref';end
def length;raise 'length';end
def size;raise 'size';end
def empty?;raise 'empty';end
end
puts [nil,false,0].any?,[1,2].any?(2),[1,2].any?{|v|v==2}

""";
 private const string dispatch="""
module AnyPrefix;def any?;puts 'prefix';super;end;end
class Array;prepend AnyPrefix;end
puts [1,2].any?{|v|v==2}
a=[1];class << a;def any?;puts 'singleton';yield 7;11;end;end
puts a.any?{|v|puts v}
class Array;private :any?;end
begin;[1].any?;rescue NoMethodError;puts 'private';end

""";
 private const string stage0="""
$a=[1,2]
""";
 private const string stage1="""
class Array;def any?;puts "late";yield 7;11;end;end
""";
 private const string stage2="""
class Array;private :any?;end
""";
 private const string probe="""
begin;puts $a.any?{|v|v==2};rescue NoMethodError;puts "private";end
""";
}
