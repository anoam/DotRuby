using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayIndexTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "85199d12ced6284875c0c553e456d038c65bb6e8692f098d3e86fa8fc0990af5", json, optimize, exits];
   yield return ["equality", equality, "cc671373a0d25ae03cfa9a0e535279dcc2f30def179b2b50ad36faada124340b", json, optimize, exits];
   yield return ["forward", forward, "91f0becf86f68228526ccf7bc6c31a957ba2d82594c3391e9c915d84cbf18a0d", json, optimize, exits];
   yield return ["reverse", reverse, "8276ab290bfb0cb876e44fce2fbe729ff29143db7e9a013512195d56add433e1", json, optimize, exits];
   yield return ["control", control, "b0e8800a11167503ed8c0a511642140ec20d40432149bb2f62d53226dc8d9f1a", json, optimize, exits];
   yield return ["arguments", arguments, "2cae1014811470a150b34d39c976b2f38071e779ff8346b3a3d8269b1d3ae17a", json, optimize, exits];
   yield return ["warning", warning, "e6ce9e05c393fd53315461363aca4d11e813f8fb5cded0ea83ec67fde5bd26a0", json, optimize, exits];
   yield return ["bypass", bypass, "8b4af5ad2c82f25efe4536f3a06a4aea862a6ab646d5f80c404ec7d9a1ce4221", json, optimize, exits];
   yield return ["enumerator", enumerator, "5d4d98e3a969088c6d99e0360e27c241a5baf2a9eaae3c608d593df7caf5434b", json, optimize, exits];
   yield return ["dispatch", dispatch, "e6cc6fc2d2c693adea10d1349457552afb02b2305e39d98a95ef102d2d762519", json, optimize, exits];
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
a=[1,nil,false,2,1];puts a.index(1),a.find_index(1),a.rindex(1),a.index(nil),a.rindex(false),a.index(9).nil?
puts a.index{|v|v==2},a.find_index{|v|v==2},a.rindex{|v|v==2},[].index{}.nil?,[].rindex{}.nil?
puts [[1,2],[3]].index{|x,y|x==1 && y==2}
class TruthHook;def !;raise 'negation';end;end
puts [1].index{TruthHook.new},[1].rindex{0}
x=[];x<<x;y=[];y<<y;puts [x].index(y),[x].rindex(x)
x=Object.new;class << x;def ==(o);raise 'identity';end;end;puts [x].index(x),[x].rindex(x)
""";
 private const string equality="""
class QueryIndex;def ==(o);raise 'reverse equality';end;def to_ary;raise 'conversion';end;end
class ElementIndex
 def initialize(v);@v=v;end
 def ==(o);puts 'element';@v;end
 private :==
end
[false,nil,true,0,[],Object.new].each{|v|puts [ElementIndex.new(v)].index(QueryIndex.new),[ElementIndex.new(v)].rindex(QueryIndex.new)}
class ReenterIndex
 def ==(other);return false if @entered;@entered=true;$a.index(other);end
end
q=Object.new;$a=[ReenterIndex.new,q];puts $a.index(q)
""";
 private const string forward="""
a=[1,2];puts a.index{|v|puts v;a<<3 if v==1;v==3},a
 a=[1,2,3];puts a.find_index{|v|puts v;a.clear;false}.nil?,a.length
 a=[1,2,3];puts a.index{|v|a.clear;true},a.length
 a=[1,2,3];puts a.index{|v|puts v;a.shift if v==1;v==3},a
 a=[1,2];puts a.find_index{|v|puts v;a.replace([7,8,9]) if v==1;v==9},a
class GrowIndex;def ==(q);$a<<q;false;end;end
q=Object.new;$a=[GrowIndex.new];puts $a.index(q),$a.length
class ShrinkIndex;def ==(q);$a.clear;true;end;end
$a=[ShrinkIndex.new,1];puts $a.find_index(Object.new),$a.length
""";
 private const string reverse="""
a=[1,2,3];puts a.rindex{|v|puts v;a<<4 if v==3;v==1},a
 a=[1,2,3,4];puts a.rindex{|v|puts v;a.pop(3) if v==4;v==1},a
 a=[1,2,3,4];puts a.rindex{|v|a.clear;true},a.length
 a=[1,2,3];puts a.rindex{|v|puts v;a.replace([7,8,9,10]) if v==3;v==7},a
class ReverseFalse;def ==(q);puts 'equal-false';$a.pop(3);false;end;end
q=Object.new;$a=[q,2,3,ReverseFalse.new];puts $a.rindex(q).nil?,$a.length
class ReverseTrue;def ==(q);$a.clear;true;end;end
$a=[1,2,ReverseTrue.new];puts $a.rindex(Object.new),$a.length
class ReverseEdge;def ==(q);$a.pop;false;end;end
q=Object.new;$a=[q,ReverseEdge.new];puts $a.rindex(q),$a.length
""";
 private const string control="""
a=[1,2,3];puts a.index{|v|begin;break 37 if v==2;false;ensure;puts 'ensure';end}
puts a.rindex{|v|next true if v==2;false}
i=0;puts a.find_index{|v|i=i+1;redo if i==1;puts v;i==3},i
class ReturnIndex;def run(a);a.rindex{|v|return 43 if v==2;false};end;end;puts ReturnIndex.new.run(a)
begin;a.index{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a
""";
 private const string arguments="""
def idx_arg;puts 'arg';1;end
begin;[1].index(idx_arg,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[1].rindex(1,2);rescue ArgumentError=>e;puts e.message;end
puts [1].index(**{}).size.nil?,[1].find_index(**{}).size.nil?,[1].rindex(**{}).size.nil?
begin;[1].index(k:1);rescue NoMethodError=>e;puts e.class;end
""";
 private const string warning="""
module Warning
 class << self;def warn(message);puts 'warning',message.include?('warning: given block not used');$a<<9 if $a;raise 'warn-error' if $warn_error;end;end
end
$a=[1,2];puts $a.index(9){raise 'ignored'},$a
$a=[1,2];puts $a.find_index(9){raise 'ignored'},$a
$a=[1,2];puts $a.rindex(9){raise 'ignored'}.nil?,$a
$a=[];puts $a.rindex(9){raise 'ignored'}.nil?,$a
$warn_error=true;$a=[1];begin;$a.index(1){raise 'ignored'};rescue RuntimeError=>e;puts e.message;end;puts $a
""";
 private const string bypass="""
class Array
 def each;raise 'each';end
 def [];raise 'aref';end
 def length;raise 'length';end
 def size;raise 'size';end
end
puts [1,2].index(2),[1,2].find_index{|v|v==2},[1,2].rindex(1),[1].index.size.nil?
""";
 private const string enumerator="""
a=[1,2];e=a.index;f=a.find_index;r=a.rindex;puts e.class,e.size.nil?,f.size.nil?,r.size.nil?,e.each.equal?(e)
a<<3;puts e.size.nil?,f.size.nil?,r.size.nil?,e.each{|v|v==3},r.each{|v|v>1}
g=e.each(9);k=g.each(10);puts g.size.nil?,k.size.nil?,e.size.nil?,g.equal?(e)
begin;k.each{};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
puts a.map.size,a.reject.size,a.select.size,a.map.each(9).size.nil?
class << a
 def index(x=17,y=19);puts 'live-index',x,y;yield [31,37];41;end
 def find_index;puts 'live-find';yield 43;47;end
 def rindex;puts 'live-reverse';yield 53;59;end
 private :index
 private :find_index
 private :rindex
end
puts e.each{|x,y|puts x,y},f.each{|v|puts v},r.each{|v|puts v},g.each{|v|puts v},k.each{|v|puts v},e.size.nil?,k.size.nil?
""";
 private const string dispatch="""
module IndexPrefix;def index;puts 'prefix';super;end;end
class Array;prepend IndexPrefix;end
puts [1].index{|v|v==1}
a=[1];e=a.index;f=a.find_index;r=a.rindex
class Array;def index;puts 'override';yield 7;11;end;private :index;end
puts e.each{|v|puts v},f.each{|v|v},r.each{|v|v}
class << a;def find_index;puts 'singleton';yield 17;19;end;end;puts f.each{|v|puts v}
begin;a.index{};rescue NoMethodError;puts 'private';end
""";
 private const string lifetime="""
a=[1];e=a.index
class << a;def index;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class IndexScope;def run(e);e.each{|v|return v};end;end
class << a;def index;yield 43;end;end;puts IndexScope.new.run(e)
""";
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedSearchNamesRemainIndependent(bool json)
 {
  foreach(var name in new[]{"index","find_index","rindex"})
  {
   using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
   void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
   Run("$a=[1,2];$e=$a."+name);
   using var call=runtime.PrepareBytecode("$a."+name+"{|v|v==2}",useJson:json);call.Execute();
   Run("class Array;def "+name+";puts 'late';yield 7;11;end;end");call.Execute();
   Run("class Array;private :"+name+";end");Assert.Throws<RubyRaisedException>(()=>call.Execute());
   Run("puts $e.each{|v|puts v}");Assert.Equal("late\nlate\n7\n11\n",output.ToString());
  }
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void SearchPreservesFrozenBorrowedSubclassStorageMetadataAndPayload(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class IndexSource < Array;end;$sub=IndexSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
  var seed=Reference(globals["$seed"]!);var type=seed.GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var buffer=type.GetField("buffer",flags)!;var owns=type.GetField("ownsBuffer",flags)!;
  var external=(Array)((Array)buffer.GetValue(seed)!).Clone();var slots=external.Cast<object>().ToArray();
  var a=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),external]);
  globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[a]);
  Run("class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed");
  type.GetProperty("IsFrozen",flags)!.SetValue(a,true);
  var fields=typeof(RubyObject).GetFields(flags);var metadata=fields.Select(f=>f.GetValue(a)).ToArray();
  var key=Reference(globals["$key"]!);var cacheFields=key.GetType().GetFields(flags);var cache=cacheFields.Select(f=>f.GetValue(key)).ToArray();
  Run("raise 'index' unless $a.index($key)==0;raise 'find' unless $a.find_index(nil)==1;raise 'rindex' unless $a.rindex(false)==2;raise 'block' unless $a.rindex{|v|v.equal?($key)}==0;raise 'enum' unless $a.index.size.nil? && $a.find_index.size.nil? && $a.rindex.size.nil?;raise 'meta' unless $a.marker==17 && $a.class==IndexSource");
  Assert.Same(external,buffer.GetValue(a));Assert.False((bool)owns.GetValue(a)!);Assert.Equal(slots,external.Cast<object>().ToArray());
  Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void ReverseWarningShrinkUsesCanonicalLogicalNil(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  using var p=runtime.PrepareBytecode("module Warning;class << self;def warn(message);$a.clear;end;end;end;$a=[1,2,3];puts $a.rindex(nil){raise 'ignored'},$a.length",useJson:json);p.Execute();
  // Native may expose a stale physical slot. This assertion covers the explicit managed safety bound.
  Assert.Equal("2\n0\n",output.ToString());
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
