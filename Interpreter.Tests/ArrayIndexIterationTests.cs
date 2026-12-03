using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayIndexIterationTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["each_index_basic", each_index_basic, "d9b6e913888d1363c16085997068f40a257cd597f7e71ff7638870a2ec888c0e", json, optimize, exits];
   yield return ["each_index_arguments", each_index_arguments, "e050b08150bd5786e5fcb38c271b87fac72b76be2dd5f955ba3bf6594238aabd", json, optimize, exits];
   yield return ["each_index_control", each_index_control, "1396acef3511692543a0ec065f0f4925c44e47b2faea19d1ea55ee876320611f", json, optimize, exits];
   yield return ["each_index_enumerator", each_index_enumerator, "f51e61430f0a9635e275b7d921a365787a8a7eee81fb9447df6b8a99fdad4c39", json, optimize, exits];
   yield return ["each_index_dispatch", each_index_dispatch, "1b7e392f5a2c70b786475a7c68020924c460b8be52230117638f01089aca66b7", json, optimize, exits];
   yield return ["each_index_bypass", each_index_bypass, "c0efc3156b8d4cfad20dbca09bb7a302368e60c0e4fb465e19b88d1e99d69fc7", json, optimize, exits];
   yield return ["each_index_lifetime", each_index_lifetime, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["each_index_copies", each_index_copies, "36a939d7be8e8a008d8c0038e624192af88601b7227a034b0c56cdb6dba14db7", json, optimize, exits];
   yield return ["reverse_each_basic", reverse_each_basic, "8266415afcd0275d950f56c98bd7e0de8a466586d8c34d3684591ecfc0a7de26", json, optimize, exits];
   yield return ["reverse_each_arguments", reverse_each_arguments, "a718f0206274b627d3dc20b06a9e7db21330a531ed07a49f6d93bd3cbf4ffd17", json, optimize, exits];
   yield return ["reverse_each_control", reverse_each_control, "473f914447d0b48e0761a8fc0e8f05b7ae1e489ceaaf55cbf7455af9d637f267", json, optimize, exits];
   yield return ["reverse_each_enumerator", reverse_each_enumerator, "4076974998815cd98c96366082481a7bd481ffc3974354d4d7e2ac95fb598ca9", json, optimize, exits];
   yield return ["reverse_each_dispatch", reverse_each_dispatch, "371b0c335df2a798186b026b755bdd39c06c91ba616e4261439b832597e40b20", json, optimize, exits];
   yield return ["reverse_each_bypass", reverse_each_bypass, "1ee523093dbcf70c9fac800608d8dbbf9eb422c894289c1fa91f028fe9ed4554", json, optimize, exits];
   yield return ["reverse_each_lifetime", reverse_each_lifetime, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
   yield return ["reverse_each_copies", reverse_each_copies, "36a939d7be8e8a008d8c0038e624192af88601b7227a034b0c56cdb6dba14db7", json, optimize, exits];
   yield return ["each_index_mutation", each_index_mutation, "692bc8ca1c470bbc4df73591b2dec94b5a4dcbcd48458d06aa7b492d6c21412c", json, optimize, exits];
   yield return ["reverse_each_mutation", reverse_each_mutation, "2e641adae2faab4df07037dcc9088ea73dffbadecb2604c936efef07e613a199", json, optimize, exits];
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
 private const string each_index_basic="""
a=[nil,false,0,'x',[7,8]];puts a.each_index{|v|puts v.class,v}.equal?(a)
puts [].each_index{raise 'empty'}.length
[[1,2],[3]].each_index{|x,y|puts x,y.nil?}
s='x';[s].each_index{|v|puts v};puts s
""";
 private const string each_index_arguments="""
def iter_arg;puts 'arg';1;end
begin;[1].each_index(iter_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[].each_index(1,2);rescue ArgumentError=>e;puts e.message;end
begin;[1].each_index(k:1);rescue ArgumentError=>e;puts e.message;end
puts [1].each_index(**{}).size,[1].each_index(**{}){|v|puts v}.length
""";
 private const string each_index_control="""
a=[1,2,3];puts a.each_index{|v|begin;break 37 if v==1;ensure;puts 'ensure';end}
a.each_index{|v|next if v==1;puts v}
i=0;a.each_index{|v|i=i+1;redo if i==1;puts 'redo',v};puts i
class IterReturn;def run(a);a.each_index{|v|return 43 if v==1};end;end;puts IterReturn.new.run(a)
begin;a.each_index{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a
""";
 private const string each_index_enumerator="""
a=[1,2];e=a.each_index;puts e.class,e.size,e.each.equal?(e);a<<3;puts e.size,e.each{|v|puts v}.equal?(a)
g=e.each(9);k=g.each(10);puts g.class,g.size.nil?,k.size.nil?,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def each_index(x=17,y=19);puts 'live',x,y;yield [31,37];41;end
 private :each_index
 def size;raise 'size';end
 def length;raise 'length';end
end
puts e.size,e.each{|x,y|puts x,y},g.each{|v|puts v},k.each{|v|puts v}
a.clear;puts e.size
""";
 private const string each_index_dispatch="""
module IterPrefix;def each_index;puts 'prefix';super;end;end
class Array;prepend IterPrefix;end
a=[1];e=a.each_index;puts e.each{|v|puts v}.equal?(a)
class Array;def reverse_each;raise 'other';end;def each_index;puts 'override';yield 7;11;end;private :each_index;end
puts e.each{|v|puts v}
begin;a.each_index{};rescue NoMethodError;puts 'private';end
class << a;def each_index;puts 'singleton';yield 17;19;end;end
puts a.each_index{|v|puts v}
class << a;private :each_index;end
puts e.each{|v|puts v}
""";
 private const string each_index_bypass="""
class Array;def [];raise 'aref';end;def length;raise 'length';end;def size;raise 'size';end;def each;raise 'each';end;def reverse_each;raise 'other';end;end
a=[1,2];e=a.each_index;puts e.size,a.each_index{|v|puts v}.equal?(a)
""";
 private const string each_index_lifetime="""
a=[1];e=a.each_index
class << a;def each_index;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class IterScope;def run(e);e.each{|v|return v};end;end
class << a;def each_index;yield 43;end;end;puts IterScope.new.run(e)
""";
 private const string each_index_copies="""
a=[1];e=a.each_index
class << e;def seed;@tag=17;end;def marker;@tag;end;end
e.seed;g=e.each(9);puts g.class,g.size.nil?
class Enumerator;def marker;@tag;end;end
puts g.marker
class << a;def each_index(x);puts 'saved',x;yield 29;31;end;end
puts g.each{|v|puts v}
""";
 private const string reverse_each_basic="""
a=[nil,false,0,'x',[7,8]];puts a.reverse_each{|v|puts v.class,v}.equal?(a)
puts [].reverse_each{raise 'empty'}.length
[[1,2],[3]].reverse_each{|x,y|puts x,y.nil?}
s='x';[s].reverse_each{|v|puts v};puts s
""";
 private const string reverse_each_arguments="""
def iter_arg;puts 'arg';1;end
begin;[1].reverse_each(iter_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;[].reverse_each(1,2);rescue ArgumentError=>e;puts e.message;end
begin;[1].reverse_each(k:1);rescue ArgumentError=>e;puts e.message;end
puts [1].reverse_each(**{}).size,[1].reverse_each(**{}){|v|puts v}.length
""";
 private const string reverse_each_control="""
a=[1,2,3];puts a.reverse_each{|v|begin;break 37 if v==1;ensure;puts 'ensure';end}
a.reverse_each{|v|next if v==1;puts v}
i=0;a.reverse_each{|v|i=i+1;redo if i==1;puts 'redo',v};puts i
class IterReturn;def run(a);a.reverse_each{|v|return 43 if v==1};end;end;puts IterReturn.new.run(a)
begin;a.reverse_each{|v|a<<9;raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts a
""";
 private const string reverse_each_enumerator="""
a=[1,2];e=a.reverse_each;puts e.class,e.size,e.each.equal?(e);a<<3;puts e.size,e.each{|v|puts v}.equal?(a)
g=e.each(9);k=g.each(10);puts g.class,g.size.nil?,k.size.nil?,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def reverse_each(x=17,y=19);puts 'live',x,y;yield [31,37];41;end
 private :reverse_each
 def size;raise 'size';end
 def length;raise 'length';end
end
puts e.size,e.each{|x,y|puts x,y},g.each{|v|puts v},k.each{|v|puts v}
a.clear;puts e.size
""";
 private const string reverse_each_dispatch="""
module IterPrefix;def reverse_each;puts 'prefix';super;end;end
class Array;prepend IterPrefix;end
a=[1];e=a.reverse_each;puts e.each{|v|puts v}.equal?(a)
class Array;def each_index;raise 'other';end;def reverse_each;puts 'override';yield 7;11;end;private :reverse_each;end
puts e.each{|v|puts v}
begin;a.reverse_each{};rescue NoMethodError;puts 'private';end
class << a;def reverse_each;puts 'singleton';yield 17;19;end;end
puts a.reverse_each{|v|puts v}
class << a;private :reverse_each;end
puts e.each{|v|puts v}
""";
 private const string reverse_each_bypass="""
class Array;def [];raise 'aref';end;def length;raise 'length';end;def size;raise 'size';end;def each;raise 'each';end;def each_index;raise 'other';end;end
a=[1,2];e=a.reverse_each;puts e.size,a.reverse_each{|v|puts v}.equal?(a)
""";
 private const string reverse_each_lifetime="""
a=[1];e=a.reverse_each
class << a;def reverse_each;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class IterScope;def run(e);e.each{|v|return v};end;end
class << a;def reverse_each;yield 43;end;end;puts IterScope.new.run(e)
""";
 private const string reverse_each_copies="""
a=[1];e=a.reverse_each
class << e;def seed;@tag=17;end;def marker;@tag;end;end
e.seed;g=e.each(9);puts g.class,g.size.nil?
class Enumerator;def marker;@tag;end;end
puts g.marker
class << a;def reverse_each(x);puts 'saved',x;yield 29;31;end;end
puts g.each{|v|puts v}
""";
 private const string each_index_mutation="""
a=[1,2];puts a.each_index{|i|puts i;a<<3 if i==0}.equal?(a)
a=[1,2,3];a.each_index{|i|puts i;a.shift if i==0};puts a
a=[1,2,3];a.each_index{|i|puts i;a.clear};puts a.length
a=[1,2];a.each_index{|i|puts i;a.replace([7,8,9]) if i==0};puts a
a=[1];a.each_index{|i|puts i;a[3]=9 if i==0};puts a
""";
 private const string reverse_each_mutation="""
a=[1,2,3];puts a.reverse_each{|v|puts v;a<<4 if v==3}.equal?(a);puts a
a=[1,2,3,4];a.reverse_each{|v|puts v;a.pop(3) if v==4};puts a
a=[1,2,3,4];a.reverse_each{|v|puts v;a.pop(2) if v==4};puts a
a=[1,2,3];a.reverse_each{|v|puts v;a.shift if v==3};puts a
a=[1,2,3];a.reverse_each{|v|puts v;a.clear};puts a.length
a=[1,2,3];a.reverse_each{|v|puts v;a[1]=9 if v==3};puts a
a=[1,2,3];a.reverse_each{|v|puts v;a.replace([7,8,9,10]) if v==3};puts a
s='x';[s].reverse_each{|v|puts v.equal?(s);v<<'!'};puts s
""";
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void ReadOnly_each_index_PreservesFrozenBorrowedOwnedSource(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class EachSource < Array;end;$sub=EachSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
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
   Run("$e=$a.each_index;$r=$a.each_index{|v|};$seen=[];$e.each{|v|$seen<<v};raise 'self' unless $r.equal?($a);raise 'size' unless $e.size==3;raise 'values' unless $seen[0]==0 && $seen[1]==1 && $seen[2]==2;raise 'count' unless $seen.length==3;raise 'metadata' unless $a.marker==17");
   Assert.Same(backing,buffer.GetValue(a));Assert.Equal(owned,(bool)owns.GetValue(a)!);Assert.Equal(slots,backing.Cast<object>().ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  }
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void ReadOnly_reverse_each_PreservesFrozenBorrowedOwnedSource(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class EachSource < Array;end;$sub=EachSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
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
   Run("$e=$a.reverse_each;$r=$a.reverse_each{|v|};$seen=[];$e.each{|v|$seen<<v};raise 'self' unless $r.equal?($a);raise 'size' unless $e.size==3;raise 'values' unless $seen[2].equal?($key) && $seen[1].nil? && $seen[0].equal?(false);raise 'count' unless $seen.length==3;raise 'metadata' unless $a.marker==17");
   Assert.Same(backing,buffer.GetValue(a));Assert.Equal(owned,(bool)owns.GetValue(a)!);Assert.Equal(slots,backing.Cast<object>().ToArray());
   Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(cache,cacheFields.Select(f=>f.GetValue(key)).ToArray());
  }
 }
 [Theory][InlineData(false,"each_index")][InlineData(true,"each_index")][InlineData(false,"reverse_each")][InlineData(true,"reverse_each")]
 public void PreparedCallsUseCurrentVisibility(bool json,string method)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("$a=[1,2];$e=$a."+method);
  using var call=runtime.PrepareBytecode("$a."+method+"{|v|puts v}",useJson:json);
  call.Execute();
  Run("class Array;def "+method+";puts 'late';yield 7;11;end;end");call.Execute();
  Run("class Array;private :"+method+";end");Assert.Throws<RubyRaisedException>(()=>call.Execute());
  Run("puts $e.each{|v|puts v}");Assert.Equal((method=="each_index"?"0\n1\n":"2\n1\n")+"late\n7\nlate\n7\n11\n",output.ToString());
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
