using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableMinTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each;yield 3;yield 1;yield 2;99;end;end;puts E.new.min,E.new.min(nil),E.new.min(2),E.new.min(8);puts E.new.min{|a,b|b<=>a};puts E.new.min(2){|a,b|b<=>a};class Z;include Enumerable;def each;false;end;end;puts Z.new.min.nil?,Z.new.min(nil).nil?,Z.new.min(2).length,Z.new.min(2).class;puts({c:3,a:1,b:2}.min{|a,b|a[1]<=>b[1]})
""", "35d0dffa1d8b9fab4f507a2b066321913cc6bd3ab3c2eb495299790580db981d", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 3;yield 1;end;private :each;def to_a;raise 'to_a';end;end;class W<E;def min(*a);puts 'wrapper';super;end;end;puts W.new.min,W.new.min(1);class E;def each;puts 'current';yield 8;yield 4;end;private :each;end;puts W.new.min;class M;include Enumerable;def method_missing(n,*a,**kw);puts n,a.length,kw.length;yield 9;yield 2;end;private :method_missing;end;puts M.new.min,M.new.min(2);class Array;def each;raise 'array each';end;end;puts [3,1,2].min,[3,1,2].min(2)
""", "a47a9264d9b5092bbaa4a2f60ef2e9d2b4dd8e95beb2bda1022d9063fb6d17db", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["arity", """
class E;include Enumerable;def each;puts 'each';yield 2;yield 1;end;end;begin;E.new.min(1,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end;begin;E.new.min(k:1);rescue TypeError=>e;puts e.class;end;puts E.new.min(**{});puts E.new.min(nil,**{})
""", "f3b032e6d24628abc0bc0291615a75bded2056a3f0b38cbc1be66c13353d5170", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count", """
class E;include Enumerable;def each;puts 'each';yield 3;yield 1;end;end;class N;def to_int;puts 'to_int';2;end;end;puts E.new.min(N.new);[-1,2305843009213693952,288230376151711744].each{|n|begin;E.new.min(n);rescue ArgumentError=>e;puts e.message;end};[1.9,0.2,-0.2].each{|n|puts E.new.min(n).length};a=E.new.min(0);b=E.new.min(0);puts a.class,a.length,!a.equal?(b);begin;E.new.min('2');rescue TypeError=>e;puts e.class;end
""", "877d657b141c1fd4c2fe148e53a89fb3357bc705f1f3c2bd534fd55e642cae0f", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["packing", """
class E;include Enumerable;def each;puts(yield).nil?;puts(yield nil).nil?;puts(yield 1,2).nil?;puts(yield $a).nil?;yield 1,2;end;end;$a=[4,5];r=E.new.min{|a,b|0};puts r.nil?;r=E.new.min(8){|a,b|0};puts r.length,r[0].nil?,r[1].nil?,r[2]==[1,2],r[3].equal?($a),!r[2].equal?(r[4]);puts r[2].class
""", "89421b3102db05d17447a507e9908ca245686429bbd006bd60504d3e8e7fb9d0", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-keywords", """
def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;yield;yield **{};yield 1,**{};yield({});yield 1,{};yield 1,k:7;yield 1,2,k:8;yield $h;end;end;$h={};r=E.new.min(9){|a,b|0};puts r.length,r[0].nil?,r[1].nil?,r[2],r[3].class,r[4].length,r[5].length,r[6].length,r[7].equal?($h);f(r[5][1]);f(r[6][2]);class S;include Enumerable;def each;yield k:9;end;end;r=S.new.min;f(r);puts r.class;class Z;include Enumerable;def each;yield **{};end;end;puts Z.new.min.nil?
""", "316b5c2af8ac131b1e46164d4e0bce67d333d4f4f6f334b8072a002c48a9e00b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["compare-direction", """
class V;def initialize(n);@n=n;end;def n;@n;end;def <=>(other);puts @n,other.n;@n<=>other.n;end;private :<=>;end;class E;include Enumerable;def each;yield V.new(3);yield V.new(1);yield V.new(2);end;end;puts E.new.min.n;puts E.new.min(2)[0].n;puts E.new.min{|a,b|puts a.n,b.n;a.n<=>b.n}.n
""", "0079335b03f382336d1b2dbdd7515dd8dd7360657991c3c2d7c29d3a59f6f7b0", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["compare-sign", """
class S;def >(n);puts '>';true;end;def <(n);puts '<';false;end;private :>;private :<;end;class E;include Enumerable;def each;yield 2;yield 1;end;end;puts E.new.min{|a,b|S.new};puts E.new.min(2){|a,b|S.new};[nil,false,1.5,-1.5,0].each{|v|begin;puts E.new.min{|a,b|v};rescue ArgumentError,NoMethodError=>e;puts e.class;end;begin;puts E.new.min(2){|a,b|v};rescue ArgumentError,NoMethodError=>e;puts e.class;end}
""", "cfc24d28c3d29fedd5db8361befe1503dd872471d80300463f6899478eb42ea7", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["primitives", """
class E;include Enumerable;def each;$input.each{|v|yield v};end;end;[[3,1,2],['c','a','b'],[3.0,1.0,2.0],[9223372036854775808,-9223372036854775809],[3,1.5,2],[nil],[false],[1,nil],[1,false]].each{|v|$input=v;begin;puts E.new.min;rescue ArgumentError,NoMethodError=>e;puts e.class;end;begin;puts E.new.min(2);rescue ArgumentError,NoMethodError=>e;puts e.class;end}
""", "3e916be33a1611fe08a3477afd6856546a7313923b616b94f83ebdff6028c5d3", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 3;yield 1;yield 2;ensure;puts 'each ensure';end;end;end;puts E.new.min{|a,b|break 44};puts E.new.min(2){|a,b|break 45};puts E.new.min{|a,b|next b<=>a};n=0;puts E.new.min{|a,b|n=n+1;redo if n==1;a<=>b};puts n;def f;E.new.min(2){|a,b|return 88};end;puts f;puts catch(:done){E.new.min{|a,b|throw :done,99}};begin;E.new.min(2){|a,b|raise 'compare'};rescue RuntimeError=>e;puts e.message;end
""", "fa6e063c05e266f4acaf5d59f2c95a26d16314210fe3a8128c7f5d287a71771f", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["scalar-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 3;yield 2;yield 1;end;end;r=E.new.min;puts r,$late.call(0).nil?,$late.call(9).nil?;once=false;r=E.new.min{|a,b|if !once;once=true;puts $late.call(0).nil?;end;a<=>b};puts r;class B;include Enumerable;def each;$failed=->(x){yield x};yield 2;raise 'each failed';end;end;begin;B.new.min;rescue RuntimeError=>e;puts e.message;end;puts $failed.call(8).nil?
""", "345b3a1dbb50705588fdbe42d9911962c8d5fae0795b4f1b59828bde25d6daa7", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count-live", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 3;yield 2;yield 1;end;end;once=false;r=E.new.min(8){|a,b|if !once;once=true;puts $late.call(0).nil?;end;a<=>b};puts r.length,r;class F;include Enumerable;def each;yield 2;yield 1;end;end;once=false;r=F.new.min(1){|a,b|if !once;once=true;puts F.new.min(2);end;a<=>b};puts r
""", "20c7abf3991940c9a8b9e09ed98c3688ed417295603f5d72d2276545ae6b7d70", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count-trace", """
class E;include Enumerable;def each;$input.each{|v|puts 'yield',v;yield v};end;end;[[9,8,7,6,5,4,3,2,1],[3,1,2,1,0,2,0,3,0],[1,2,3,4,5,6,7,8,9]].each{|v|$input=v;calls=0;r=E.new.min(2){|a,b|calls=calls+1;puts 'cmp',a,b;a<=>b};puts 'result',calls,r}
""", "4239e4c44df80b78d69cedbd26ce8851392ccfa9f3d4e3a5869c68e0f27f3e2d", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count-ties", """
class V;def initialize(n,id);@n=n;@id=id;end;def n;@n;end;def id;@id;end;end;class E;include Enumerable;def each;i=0;while i<17;yield V.new(i%3,i);i=i+1;end;end;end;puts E.new.min{|a,b|a.n<=>b.n}.id;[1,2,3,4,8].each{|n|r=E.new.min(n){|a,b|a.n<=>b.n};puts 'n',n;r.each{|v|puts v.id}}
""", "b8a2eb2375a2a2813272df3ab2edcb8568f78235a38e279430256e08ac234f90", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["live-each", """
class E;include Enumerable;def each;yield 3;yield 1;yield 2;end;end;class R;include Enumerable;def each;begin;yield 2;yield 1;ensure;return 77;end;end;end;puts R.new.min,R.new.min(1);class F;include Enumerable;def each;yield 2;raise 'each';end;end;begin;F.new.min(1){raise 'wrong'};rescue RuntimeError=>e;puts e.message;end;$a=[5,4,3];class A;include Enumerable;def each;$a.each{|x|yield x};end;end;once=false;puts A.new.min{|a,b|if !once;once=true;$a<<1;end;a<=>b}
""", "d4f3b4c7462cb212b156f0bf3994e932982bdffbab2f04f11fe40fa136548619", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["heap-schedule", """
class E;include Enumerable;def each;i=$len;while i>0;yield i;i=i-1;end;end;end;[0,1,21,37,80,81,140,200].each{|n|$len=n;calls=0;r=E.new.min(20){|a,b|calls=calls+1;a<=>b};puts n,calls,r.length,r[0],r[19]}
""", "640244b2cff376b45b7c16d67614cddbdd9cbea6dc07218ac21ea635998b3e1d", json,optimize,exits];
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
 public void HiddenFactoryCapacityTracksEveryPushAndFilterResize(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;i=$len;while i>0;yield i;i=i-1;end;end;end");
  foreach(var n in new[]{1,2,3,4,8,10,19,20,21,30}) foreach(var length in new[]{0,1,3,20,21,36,37,79,80,81,120,140,200})
  {
   var factory=n*4;var slot=factory>78?3:factory<=3?3:factory<=8?8:factory<=18?18:factory<=38?38:78;
   long capacity=Math.Max(slot,factory);var count=0;
   void Resize(){if(count<=n)return;var old=count;count=n;if(n<=slot)capacity=slot;else if(old>n+16)capacity=n;}
   for(var i=0;i<length;i++){if(count==capacity)capacity=count+1+Math.Max(capacity/2,16);count++;if(count==factory)Resize();}Resize();
   Run($"$len={length};$r=E.new.min({n});$base=Array;$rc=$r.class");var g=Globals(r);var a=Ref(g["$r"]!);
   Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));Assert.Equal(slot,Field(a,"nativeEmbedCapacity"));Assert.Equal((int)capacity,Field(a,"nativeCapacity"));Assert.Equal(Math.Min(length,n),a.GetType().GetProperty("Count")!.GetValue(a));
   Run("$r<<999");if(count==capacity)capacity=count+1+Math.Max(capacity/2,16);Assert.Equal((int)capacity,Field(a,"nativeCapacity"));
  }
  Run("class M;include Enumerable;def each;yield 1,2,3,4;yield 1,2,3,4;end;end;$r=M.new.min(8){|a,b|0};$a=$r[0];$b=$r[1]");var first=Ref(Globals(r)["$a"]!);var second=Ref(Globals(r)["$b"]!);Assert.NotSame(first,second);
  foreach(var a in new[]{first,second}){Assert.Equal(8,Field(a,"nativeEmbedCapacity"));Assert.Equal(8,Field(a,"nativeCapacity"));}
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedDispatchUsesCurrentPrivateEachAndEnumerableReplacement(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;yield 3;yield 1;end;private :each;end;$e=E.new");using var query=r.PrepareBytecode("puts $e.min;puts $e.min(1)",useJson:json);
  query.Execute();Run("class E;def each;yield 8;yield 4;end;private :each;end");query.Execute();Run("module Enumerable;def min(*a);99;end;end");query.Execute();Assert.Equal("1\n1\n4\n4\n99\n99\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void GenericFrozenBorrowedSubclassSourceRemainsUntouched(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class S<Array;end;$sub=S;$seed=[3,1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end");var g=Globals(r);var seed=Ref(g["$seed"]!);var type=seed.GetType();var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var borrowed=(Array)buffer.GetValue(seed)!;var before=borrowed.Cast<object>().ToArray();
  var source=type.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Single().Invoke([Ref(g["$sub"]!),borrowed]);type.GetProperty("Count")!.SetValue(source,2);type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(source,true);var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(f=>(f,f.GetValue(source))).ToArray();g["$a"]=g["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[source]);
  Run("$scalar=Wrapper.new.min;$r=Wrapper.new.min(8);$base=Array;$rc=$r.class;raise 'value' if $scalar!=1 || $r!=[1,3];$r<<9");Assert.NotSame(source,Ref(g["$r"]!));Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));foreach(var(f,old)in fields)Assert.Equal(old,f.GetValue(source));Assert.Equal(before,borrowed.Cast<object>().ToArray());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
