using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayCountTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "065c40d4b2e944a7eadde4e029de90a3a00ea73b6c9a7c99e19733cfc86a1907", json, optimize, exits];
   yield return ["equality", equality, "7d575af94f38655049b21be510e8737f93217c8f448f9f5a92eec3f30b3a2a5c", json, optimize, exits];
   yield return ["predicate_mutation", predicate_mutation, "720747e5d5f98cb1add521235cd3c472a753526bfea28ecda93fecc6a1ac8ef2", json, optimize, exits];
   yield return ["equality_mutation", equality_mutation, "625a045c0b01c60004c7b231941f1a33c321292219f1b158eca3ac1a7eb12521", json, optimize, exits];
   yield return ["control", control, "5e376b83162b0b46fdf57298f6a2e3eba39d55265a402876bbe390153d83715d", json, optimize, exits];
   yield return ["arguments_warning", arguments_warning, "0a5789b7d529a80f3ecea363060174ec38a1b964ae3843420dafc96263c26fec", json, optimize, exits];
   yield return ["bypass_dispatch", bypass_dispatch, "6934c86a7be77f1e06073e8ffc2f66c569cee616bef7e73a05e6a3c85a00ab0b", json, optimize, exits];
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
puts [].count,[1,nil,false,1].count,[1,nil,false,1].count(1),[nil,false,nil].count(nil),[nil,false,nil].count(false),[1,2].count(9)
puts [1,nil,false,0,[]].count{|v|v},[].count{raise 'empty'},[[1,2],[3]].count{|x,y|x==1 && y==2}
class CountTruth;def !;raise 'negation';end;end;puts [1,2].count{CountTruth.new}
puts [0,1,0.0].count(0),[1].count(**{})
x=[];x<<x;y=[];y<<y;puts [x].count(y),[x].count(x)
""";
 private const string equality="""
class CountQuery;def ==(o);raise 'reverse';end;def to_ary;raise 'conversion';end;end
class CountElement;def initialize(v);@v=v;end;def ==(o);puts 'element';@v;end;private :==;end
[false,nil,true,0,[],Object.new].each{|v|puts [CountElement.new(v)].count(CountQuery.new)}
x=Object.new;class << x;def ==(o);raise 'identity';end;end;puts [x,x].count(x)
class ReenterCount;def ==(q);return false if @entered;@entered=true;$a.count(q);end;end
q=Object.new;$a=[ReenterCount.new,q];puts $a.count(q)
""";
 private const string predicate_mutation="""
a=[1,2];puts a.count{|v|puts v;a<<3 if v==1;true},a
a=[1,2,3];puts a.count{|v|puts v;a.clear;true},a.length
a=[1,2,3];puts a.count{|v|puts v;a.shift if v==1;v>1},a
a=[1,2];puts a.count{|v|puts v;a.replace([7,8,9]) if v==1;v>1},a
a=[1,2];puts a.count{|v|a[0]=9;puts v;v==1},a
a=[1,2];puts a.count{|v|v==1 ? a.count(2) : false}
""";
 private const string equality_mutation="""
class CountGrow;def ==(q);$a<<q;false;end;end
q=Object.new;$a=[CountGrow.new];puts $a.count(q),$a.length
class CountShrink;def ==(q);$a.clear;true;end;end
$a=[CountShrink.new,1];puts $a.count(Object.new),$a.length
class CountReplace;def ==(q);$a.replace([q,q,q]);false;end;end
q=Object.new;$a=[CountReplace.new,1];puts $a.count(q),$a.length
class CountRaise;def ==(q);$a<<9;raise 'equal-error';end;end
$a=[CountRaise.new];begin;$a.count(1);rescue RuntimeError=>e;puts e.message;end;puts $a.length
""";
 private const string control="""
a=[1,2,3];puts a.count{|v|begin;break 37 if v==2;true;ensure;puts 'ensure';end}
puts a.count{|v|next true if v==2;false}
i=0;puts a.count{|v|i=i+1;redo if i==1;puts v;i>2},i
class ReturnCount;def run(a);a.count{|v|return 43 if v==2;false};end;end;puts ReturnCount.new.run(a)
begin;a.count{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a
""";
 private const string arguments_warning="""
module Warning;class << self;def warn(message);puts 'warning',message.include?('warning: given block not used');$a<<9 if $a;raise 'warn-error' if $warn_error;end;end;end
def count_arg;puts 'arg';1;end
begin;[1].count(count_arg,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
$a=[];puts $a.count(9){raise 'ignored'},$a.length
$a=[1];puts $a.count(9){raise 'ignored'},$a.length
$warn_error=true;$a=[1];begin;$a.count(1){raise 'ignored'};rescue RuntimeError=>e;puts e.message;end;puts $a.length
""";
 private const string bypass_dispatch="""
class Array;def each;raise 'each';end;def [];raise 'aref';end;def length;raise 'length';end;def size;raise 'size';end;end
puts [1,2].count,[1,2].count(2),[1,2].count{|v|v==1}
module CountPrefix;def count;puts 'prefix';super;end;end
class Array;prepend CountPrefix;end;puts [1,2].count{true}
a=[1];class << a;def count;puts 'singleton';yield 7;11;end;end;puts a.count{|v|puts v}
class Array;private :count;end;begin;[1].count;rescue NoMethodError;puts 'private';end
""";
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedCountUsesCurrentLookup(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  void Run(string source){using var p=runtime.PrepareBytecode(source,useJson:json);p.Execute();}
  Run("$a=[1,2]");using var call=runtime.PrepareBytecode("puts $a.count{|v|v==2}",useJson:json);call.Execute();
  Run("class Array;def count;puts 'late';yield 7;11;end;end");call.Execute();
  Run("class Array;private :count;end");Assert.Throws<RubyRaisedException>(()=>call.Execute());
  Assert.Equal("1\nlate\n11\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void CountPreservesFrozenBorrowedSubclassStorageMetadataAndPayload(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class CountSource < Array;end;$sub=CountSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
  var seed=Reference(globals["$seed"]!);var type=seed.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var buffer=type.GetField("buffer",flags)!;var owns=type.GetField("ownsBuffer",flags)!;
  var external=(Array)((Array)buffer.GetValue(seed)!).Clone();var slots=external.Cast<object>().ToArray();
  var a=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),external]);
  globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[a]);
  Run("class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed");
  type.GetProperty("IsFrozen",flags)!.SetValue(a,true);
  var fields=typeof(RubyObject).GetFields(flags);var metadata=fields.Select(f=>f.GetValue(a)).ToArray();
  var key=Reference(globals["$key"]!);var cacheFields=key.GetType().GetFields(flags);var cache=cacheFields.Select(f=>f.GetValue(key)).ToArray();
  Run("raise 'count' unless $a.count==3 && $a.count($key)==1 && $a.count(nil)==1 && $a.count(false)==1;raise 'predicate' unless $a.count{|v|v.equal?($key)}==1;raise 'meta' unless $a.marker==17 && $a.class==CountSource");
  Assert.Same(external,buffer.GetValue(a));Assert.False((bool)owns.GetValue(a)!);Assert.Equal(slots,external.Cast<object>().ToArray());
  Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
