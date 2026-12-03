using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableMinMaxByTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["shared-core", """
a=[];b=[];c=[];d=[]
r=[a,b].minmax_by{|x|0};puts r[0].equal?(a);puts r[1].equal?(a)
r=[a,b,c,d].minmax_by{|x|0};puts r[0].equal?(a);puts r[1].equal?(a)
r=[a].minmax_by{|x|0};puts r[0].equal?(a);puts r[1].equal?(a)
x=[].minmax_by{|x|raise 'key'};y=[].minmax_by{|x|0};puts x.length;puts x[0]==nil;puts x[1]==nil;puts x.equal?(y)
puts [7,2,9,1,6].minmax_by{|x|x}
class Tuple20;include Enumerable;def each;yield 7,8;end;end
r=Tuple20.new.minmax_by{|x|$tuple20=x;x[0]=9;0};puts r[0].equal?($tuple20);puts r[1].equal?($tuple20);puts r
""", "74965e717f2d83fdfefeef965526e05ec446cd4a7a79413b1d09906b40981d57", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["shared-errors", """
class Error20;include Enumerable;def each;puts 'source';yield 4;yield 2;raise 'source-error';end;end
begin;Error20.new.minmax_by{|x|puts x;x};rescue RuntimeError=>e;puts e.message;end
begin;Error20.new.minmax_by{|x|raise 'key-error'};rescue RuntimeError=>e;puts e.message;end
puts [4,2,8].minmax_by{|x|break 23}
class BadKey20;def <=>(o);nil;end;end
begin;[2,1].minmax_by{|x|BadKey20.new};rescue ArgumentError;puts 'comparison-error';end
class Sign20;def >(x);puts 'gt';false;end;def <(x);puts 'lt';true;end;end
class SignKey20;def <=>(o);Sign20.new;end;end
puts [2,1].minmax_by{|x|SignKey20.new}
begin;[].minmax_by(1);rescue ArgumentError;puts 'arity';end
begin;[].minmax_by(1){|x|x};rescue ArgumentError;puts 'arity-block';end
begin;[].minmax_by(a:1);rescue ArgumentError;puts 'kwargs-arity';end
""", "36e0fd81ced89a2b1c10e09c67b50bfc2c6709f2715e5c485550dbd481e398c0", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["shared-live", """
class Live20;include Enumerable;def each;$cb20=->(v){yield v};yield 4;yield 2;yield 3;yield 1;yield 5;end;end
class LiveKey20;def initialize(v);@v=v;end;def v;@v;end;def <=>(o);puts 'cmp';puts @v;puts o.v;if !$once20 && @v==$left20 && o.v==$right20;$once20=true;puts 'nested';puts $cb20.call(-9);puts $cb20.call(99);end;@v<=>o.v;end;end
[[4,2],[1,2],[3,4],[5,1],[5,4]].each{|t|$left20=t[0];$right20=t[1];$once20=false;puts 'case';puts t;r=Live20.new.minmax_by{|x|puts 'key';puts x;LiveKey20.new(x)};puts 'result';puts r}
""", "42140403bff446788defe1de52962efe806354c8e542ecc0536ef2df86e918c4", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["shared-memo", """
class Memo20;include Enumerable;def each;$cb20=->(v){yield v};yield 4;yield 2;yield 3;end;end
once=false
r=Memo20.new.minmax_by{|x|puts 'key';puts x;if x==2 && !once;once=true;puts $cb20.call(-1);end;x};puts 'result';puts r
once=false
r=Memo20.new.minmax_by{|x|puts 'key-first';puts x;if !once;once=true;puts $cb20.call(-2);end;x};puts 'result';puts r
""", "a30200b3b9b11d6fc9d7c79d19f36e39995e245189f6a889274bb5bb5e4bcdee", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["shared-packing", """
class Pack20;include Enumerable;def each;yield;yield 4;yield 2,8;yield **{};yield a:1;yield({a:2});yield 5,**{};end;end
i=0;r=Pack20.new.minmax_by{|x|puts x==nil;i+=1;i};puts r[0]==nil;puts r[1]
class Pos20;include Enumerable;def each;$hash20={a:5};yield $hash20;end;end
r=Pos20.new.minmax_by{|x|puts x.equal?($hash20);0};puts r[0].equal?($hash20);puts r[1].equal?($hash20)
class Multi20;include Enumerable;def each;yield 3,30;yield 1,10;end;end
r=Multi20.new.minmax_by{|a,b|puts a;puts b;b};puts r
""", "de05b4ffaea41eb3b6b9d50a4a72e4e7ac9d0b94e3016a778b865288d3224195", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["shared-protocol", """
class Private20;include Enumerable;def each;puts 'private';yield 4;yield 1;end;private :each;def size;puts 'size';10;end;private :size;end
e=Private20.new.minmax_by;puts 'deferred';puts e.size;puts e.each{|x|x}
e=Private20.new.minmax_by(**{});puts e.size;puts e.each{|x|x}
class MM20;include Enumerable;def method_missing(name);puts name;yield 8;yield 3;end;end
puts MM20.new.minmax_by{|x|x}
class Current20;include Enumerable;def each;yield 8;yield 4;end;end
e=Current20.new.minmax_by
class Current20;def each;yield 7;yield -3;end;end
puts e.each{|x|x}
class Cmp20;def initialize(v);@v=v;end;def v;@v;end;def <=>(o);puts @v;puts o.v;@v<=>o.v;end;private :<=>;end
puts [3,1,2].minmax_by{|x|Cmp20.new(x)}
class Ignore20;include Enumerable;def each;yield 3;yield 1;end;def to_a;raise 'to-a';end;end
puts Ignore20.new.minmax_by{|x|x}
puts({a:3,b:1}.minmax_by{|a,b|b})
class Array;def each;yield 8;yield -3;end;end
puts [3,2,1].minmax_by{|x|x}
""", "05778aca639b43080d79d5fd99868a7011fe9fdf2598307402ad40949587fe7b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["shared-retained", """
class Retained20;include Enumerable;def each;$cb20=->(v){yield v};yield 4;yield 2;yield 3;end;end
r=Retained20.new.minmax_by{|x|puts 'key';puts x;x};puts 'result';puts r
puts $cb20.call(-1);puts $cb20.call(99);puts $cb20.call(-10);puts 'snapshot';puts r
""", "4c33f97b76390862ec141db311d7e6ba4e4775686484dbf8d9a0a701812cc2e1", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["shared-trace", """
class Key20;def initialize(id,k);@id=id;@k=k;end;def id;@id;end;def k;@k;end;def <=>(o);puts 'cmp';puts @id;puts o.id;@k<=>o.k;end;end
r=[8,3,6,1,9,2,4,0,7].minmax_by{|x|puts 'key';puts x;Key20.new(x,x%3)};puts 'result';puts r
""", "d1652a3db6e5d5b94dd67a9945b79ba59c2be03ef273783d295786dee455be8c", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 3;yield 1;yield 2;ensure;puts 'ensure';end;end;end
puts E.new.minmax_by{|x|break 44};puts E.new.minmax_by{|x|next 0-x};n=0;puts E.new.minmax_by{|x|n+=1;redo if n==1;x};puts n
def f;E.new.minmax_by{|x|return 88};end;puts f;puts catch(:done){E.new.minmax_by{|x|throw :done,99}}
class K;def <=>(o);raise 'compare';end;end
begin;E.new.minmax_by{|x|K.new};rescue RuntimeError=>e;puts e.message;end
""", "70912a1c74d79c80cebccc331e239164b5b6598123d9c39621a4ff4b22ef698c", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["mutation-recursion", """
a=[5,3,1];once=false;r=a.minmax_by{|x|if !once;once=true;a<<9;end;x};puts r,a
once=false;r=[5,3,1].minmax_by{|x|if !once;once=true;puts [8,2,6].minmax_by{|v|v};end;x};puts r
nan=0.0/0.0;r=[nan].minmax_by{|x|x};puts r[0].equal?(nan),r[1].equal?(nan)
begin;[nan,1.0].minmax_by{|x|x};rescue ArgumentError;puts 'nan';end
puts [1.0,2.0,-3.0].minmax_by{|x|x}
puts ['b','a','c'].minmax_by{|x|x}
""", "ea478b6c50afa4e087a61eb6e44dfcaa105469ae7f7f4eca9196df3fe3d49916", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["replay", """
class E;include Enumerable;def each;raise 'each';end;def size;puts 'size';false;end;private :size;end
e=E.new.minmax_by;puts e.size;puts e.each.equal?(e)
class E;def minmax_by;puts 'replacement';yield 77;end;private :minmax_by;end
puts e.each{|x|x}
class N;include Enumerable;def each;yield 3;yield 1;end;end
e=N.new.minmax_by(**{});class N;def minmax_by;yield 88;end;end;puts e.each{|x|x}
""", "5ae32646e530c2ae3a4fdb04658f45635c63092e951d5469b65da9b91dbfacec", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["odd-live", """
class E;include Enumerable;def each;$cb=->(v){yield v};yield 4;yield 2;yield 3;end;end
class K;def initialize(v);@v=v;end;def v;@v;end;def <=>(o);puts 'cmp';puts @v;puts o.v;if @v==3 && !$once;$once=true;puts $cb.call(-9);puts $cb.call(8);end;@v<=>o.v;end;end
$once=false;r=E.new.minmax_by{|x|puts 'key';puts x;K.new(x)};puts 'result';puts r;puts $cb.call(11);puts r
""", "38420d4dd9b220ca67c5d17d60afd2d27bc7b307f2603aed7b2e90c8243738a3", json,optimize,exits];
 }
 [Theory][MemberData(nameof(Cases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  Assert.NotEmpty(name);using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static IDictionary Globals(RubyInterpreter r)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(r)!;
 private static object Ref(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private static object? Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(value);
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void ResultUsesNativePairFactoryAndCopiesLiveMemoReferences(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;$cb=->(v){yield v};yield 4;yield 2;yield 3;end;end;$r=E.new.minmax_by{|x|x};$base=Array;$rc=$r.class");
  var g=Globals(r);var pair=Ref(g["$r"]!);Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));Assert.Equal(3,Field(pair,"nativeEmbedCapacity"));Assert.Equal(3,Field(pair,"nativeCapacity"));
  Run("$cb.call(-9);$cb.call(99);raise 'snapshot' if $r!=[2,4];$r<<8");Assert.Equal(3,Field(pair,"nativeCapacity"));Run("$r<<9");Assert.Equal(20,Field(pair,"nativeCapacity"));
  Run("$x=Object.new;$r=[$x].minmax_by{|x|0};raise 'identity' if !$r[0].equal?($x) || !$r[1].equal?($x);$empty=[].minmax_by{|x|0};$empty2=[].minmax_by{|x|0};raise 'fresh' if $empty.equal?($empty2)");
  Assert.Equal(3,Field(Ref(g["$empty"]!),"nativeCapacity"));
  Run("class T;include Enumerable;def each;yield 1,2,3,4;yield 5,6,7,8;end;end;$r=T.new.minmax_by{|x|x[0]};$a=$r[0];$b=$r[1]");
  foreach(var name in new[]{"$a","$b"}){var tuple=Ref(g[name]!);Assert.Equal(8,Field(tuple,"nativeEmbedCapacity"));Assert.Equal(8,Field(tuple,"nativeCapacity"));}Assert.NotSame(Ref(g["$a"]!),Ref(g["$b"]!));
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedDispatchUsesCurrentPrivateEach(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;yield 3;yield 1;end;private :each;end;$e=E.new");using var query=r.PrepareBytecode("puts $e.minmax_by{|x|x}",useJson:json);
  query.Execute();Run("class E;def each;yield 8;yield 4;end;private :each;end");query.Execute();Assert.Equal("1\n3\n4\n8\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void GenericFrozenBorrowedSubclassSourceRemainsUntouched(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class S<Array;end;$sub=S;$seed=[3,1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end");var g=Globals(r);var seed=Ref(g["$seed"]!);var type=seed.GetType();var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var borrowed=(Array)buffer.GetValue(seed)!;var before=borrowed.Cast<object>().ToArray();
  var source=type.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Single().Invoke([Ref(g["$sub"]!),borrowed]);type.GetProperty("Count")!.SetValue(source,2);type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(source,true);var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(f=>(f,f.GetValue(source))).ToArray();g["$a"]=g["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[source]);
  Run("$r=Wrapper.new.minmax_by{|x|x};$base=Array;$rc=$r.class;raise 'value' if $r!=[1,3];$r<<9");Assert.NotSame(source,Ref(g["$r"]!));Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));foreach(var(f,old)in fields)Assert.Equal(old,f.GetValue(source));Assert.Equal(before,borrowed.Cast<object>().ToArray());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}


}
