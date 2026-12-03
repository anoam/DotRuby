using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableMaxTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each;yield 3;yield 1;yield 2;99;end;end;puts E.new.max,E.new.max(nil),E.new.max(2),E.new.max(8);puts E.new.max{|a,b|b<=>a};puts E.new.max(2){|a,b|b<=>a};class Z;include Enumerable;def each;false;end;end;puts Z.new.max.nil?,Z.new.max(nil).nil?,Z.new.max(2).length,Z.new.max(2).class;puts({c:3,a:1,b:2}.max{|a,b|a[1]<=>b[1]})
""", "85d8174fc11b3f9a12cba6d80504611fa5ce387ade879b611895f73135a85fd0", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 3;yield 1;end;private :each;def to_a;raise 'to_a';end;end;class W<E;def max(*a);puts 'wrapper';super;end;end;puts W.new.max,W.new.max(1);class E;def each;puts 'current';yield 8;yield 4;end;private :each;end;puts W.new.max;class M;include Enumerable;def method_missing(n,*a,**kw);puts n,a.length,kw.length;yield 9;yield 2;end;private :method_missing;end;puts M.new.max,M.new.max(2);class Array;def each;raise 'array each';end;end;puts [3,1,2].max,[3,1,2].max(2)
""", "27ed3c2e33171f58f4b4b26725360727f53a67f0cbea5fe6220e6b8dcc90b60a", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["arity", """
class E;include Enumerable;def each;puts 'each';yield 2;yield 1;end;end;begin;E.new.max(1,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end;begin;E.new.max(k:1);rescue TypeError=>e;puts e.class;end;puts E.new.max(**{});puts E.new.max(nil,**{})
""", "2018024d81951a293baa152de0849d17b2ac3d502d853c0352fafa511fae9982", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count", """
class E;include Enumerable;def each;puts 'each';yield 3;yield 1;end;end;class N;def to_int;puts 'to_int';2;end;end;puts E.new.max(N.new);[-1,2305843009213693952,288230376151711744].each{|n|begin;E.new.max(n);rescue ArgumentError=>e;puts e.message;end};[1.9,0.2,-0.2].each{|n|puts E.new.max(n).length};a=E.new.max(0);b=E.new.max(0);puts a.class,a.length,!a.equal?(b);begin;E.new.max('2');rescue TypeError=>e;puts e.class;end
""", "c2ce609ff1393a203f09615d6ae21375e7a9df08a2d2cc0aee72392b0db0733e", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["packing", """
class E;include Enumerable;def each;puts(yield).nil?;puts(yield nil).nil?;puts(yield 1,2).nil?;puts(yield $a).nil?;yield 1,2;end;end;$a=[4,5];r=E.new.max{|a,b|0};puts r.nil?;r=E.new.max(8){|a,b|0}.reverse;puts r.length,r[0].nil?,r[1].nil?,r[2]==[1,2],r[3].equal?($a),!r[2].equal?(r[4]);puts r[2].class
""", "89421b3102db05d17447a507e9908ca245686429bbd006bd60504d3e8e7fb9d0", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-keywords", """
def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;yield;yield **{};yield 1,**{};yield({});yield 1,{};yield 1,k:7;yield 1,2,k:8;yield $h;end;end;$h={};r=E.new.max(9){|a,b|0}.reverse;puts r.length,r[0].nil?,r[1].nil?,r[2],r[3].class,r[4].length,r[5].length,r[6].length,r[7].equal?($h);f(r[5][1]);f(r[6][2]);class S;include Enumerable;def each;yield k:9;end;end;r=S.new.max;f(r);puts r.class;class Z;include Enumerable;def each;yield **{};end;end;puts Z.new.max.nil?
""", "316b5c2af8ac131b1e46164d4e0bce67d333d4f4f6f334b8072a002c48a9e00b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["compare-direction", """
class V;def initialize(n);@n=n;end;def n;@n;end;def <=>(other);puts @n,other.n;@n<=>other.n;end;private :<=>;end;class E;include Enumerable;def each;yield V.new(3);yield V.new(1);yield V.new(2);end;end;puts E.new.max.n;puts E.new.max(2)[0].n;puts E.new.max{|a,b|puts a.n,b.n;a.n<=>b.n}.n
""", "5897d68ccff8d04fee26db785c00ad71544f16e3beee2dd9905517297f539619", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["compare-sign", """
class S;def >(n);puts '>';true;end;def <(n);puts '<';false;end;private :>;private :<;end;class E;include Enumerable;def each;yield 2;yield 1;end;end;puts E.new.max{|a,b|S.new};puts E.new.max(2){|a,b|S.new};[nil,false,1.5,-1.5,0].each{|v|begin;puts E.new.max{|a,b|v};rescue ArgumentError,NoMethodError=>e;puts e.class;end;begin;puts E.new.max(2){|a,b|v};rescue ArgumentError,NoMethodError=>e;puts e.class;end}
""", "62da11386c5d8f3a62f4bedade606e4f2035cb5537b4cc25fd68f9db944373a3", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["primitives", """
class E;include Enumerable;def each;$input.each{|v|yield v};end;end;[[3,1,2],['c','a','b'],[3.0,1.0,2.0],[9223372036854775808,-9223372036854775809],[3,1.5,2],[nil],[false],[1,nil],[1,false]].each{|v|$input=v;begin;puts E.new.max;rescue ArgumentError,NoMethodError=>e;puts e.class;end;begin;puts E.new.max(2);rescue ArgumentError,NoMethodError=>e;puts e.class;end}
""", "2cf4807d7df598b90825f8262bd3016ce26d056a28974dbfe2d0510860f6ead7", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 3;yield 1;yield 2;ensure;puts 'each ensure';end;end;end;puts E.new.max{|a,b|break 44};puts E.new.max(2){|a,b|break 45};puts E.new.max{|a,b|next b<=>a};n=0;puts E.new.max{|a,b|n=n+1;redo if n==1;a<=>b};puts n;def f;E.new.max(2){|a,b|return 88};end;puts f;puts catch(:done){E.new.max{|a,b|throw :done,99}};begin;E.new.max(2){|a,b|raise 'compare'};rescue RuntimeError=>e;puts e.message;end
""", "7b33b763c941274b646bfa6545867beb3ce74b50ca003efa934a4c58ab1e6f83", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["scalar-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 3;yield 2;yield 1;end;end;r=E.new.max;puts r,$late.call(0).nil?,$late.call(9).nil?;once=false;r=E.new.max{|a,b|if !once;once=true;puts $late.call(0).nil?;end;a<=>b};puts r;class B;include Enumerable;def each;$failed=->(x){yield x};yield 2;raise 'each failed';end;end;begin;B.new.max;rescue RuntimeError=>e;puts e.message;end;puts $failed.call(8).nil?
""", "8e76ba5491f67b17c19dd928b69d816f87f67a12e789a2c6fb2c91670380fa94", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count-live", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 3;yield 2;yield 1;end;end;once=false;r=E.new.max(8){|a,b|if !once;once=true;puts $late.call(0).nil?;end;a<=>b};puts r.length,r;class F;include Enumerable;def each;yield 2;yield 1;end;end;once=false;r=F.new.max(1){|a,b|if !once;once=true;puts F.new.max(2);end;a<=>b};puts r
""", "4846370e4a15ded27c109b4fb412d042090c3ce18fee551fa7d6045edaf38711", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count-trace", """
class E;include Enumerable;def each;$input.each{|v|puts 'yield',v;yield v};end;end;[[9,8,7,6,5,4,3,2,1],[3,1,2,1,0,2,0,3,0],[1,2,3,4,5,6,7,8,9]].each{|v|$input=v;calls=0;r=E.new.max(2){|a,b|calls=calls+1;puts 'cmp',a,b;a<=>b};puts 'result',calls,r}
""", "036483c2de85f27b723291f6bcc9c5d2f6b6fb3c0610b24d59a0d5ce408885f1", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count-ties", """
class V;def initialize(n,id);@n=n;@id=id;end;def n;@n;end;def id;@id;end;end;class E;include Enumerable;def each;i=0;while i<17;yield V.new(i%3,i);i=i+1;end;end;end;puts E.new.max{|a,b|a.n<=>b.n}.id;[1,2,3,4,8].each{|n|r=E.new.max(n){|a,b|a.n<=>b.n};puts 'n',n;r.each{|v|puts v.id}}
""", "c94934ee64db9af2778565bb87a698deb471c23a760e4924ecfa9dc6c6312ccc", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["live-each", """
class E;include Enumerable;def each;yield 3;yield 1;yield 2;end;end;class R;include Enumerable;def each;begin;yield 2;yield 1;ensure;return 77;end;end;end;puts R.new.max,R.new.max(1);class F;include Enumerable;def each;yield 2;raise 'each';end;end;begin;F.new.max(1){raise 'wrong'};rescue RuntimeError=>e;puts e.message;end;$a=[5,4,3];class A;include Enumerable;def each;$a.each{|x|yield x};end;end;once=false;puts A.new.max{|a,b|if !once;once=true;$a<<1;end;a<=>b}
""", "086ab396ff490af25af38dc1e48690f456f99804fc2c037ae5edb46717a56b47", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["heap-schedule", """
class E;include Enumerable;def each;i=1;while i<=$len;yield i;i=i+1;end;end;end;[0,1,21,37,80,81,140,200].each{|n|$len=n;calls=0;r=E.new.max(20){|a,b|calls=calls+1;a<=>b};puts n,calls,r.length,r[0],r[19]}
""", "57593fa11f7e1e8a2d3d786f6d7e4c203efa2344815924c67e2ec7e8ba3693b2", json,optimize,exits];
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
  Run("class E;include Enumerable;def each;i=1;while i<=$len;yield i;i=i+1;end;end;end");
  foreach(var n in new[]{1,2,3,4,8,10,19,20,21,30}) foreach(var length in new[]{0,1,3,20,21,36,37,79,80,81,120,140,200})
  {
   var factory=n*4;var slot=factory>78?3:factory<=3?3:factory<=8?8:factory<=18?18:factory<=38?38:78;
   long capacity=Math.Max(slot,factory);var count=0;
   void Resize(){if(count<=n)return;var old=count;count=n;if(n<=slot)capacity=slot;else if(old>n+16)capacity=n;}
   for(var i=0;i<length;i++){if(count==capacity)capacity=count+1+Math.Max(capacity/2,16);count++;if(count==factory)Resize();}Resize();
   Run($"$len={length};$r=E.new.max({n});$base=Array;$rc=$r.class");var g=Globals(r);var a=Ref(g["$r"]!);
   Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));Assert.Equal(slot,Field(a,"nativeEmbedCapacity"));Assert.Equal((int)capacity,Field(a,"nativeCapacity"));Assert.Equal(Math.Min(length,n),a.GetType().GetProperty("Count")!.GetValue(a));
   Run("$r<<999");if(count==capacity)capacity=count+1+Math.Max(capacity/2,16);Assert.Equal((int)capacity,Field(a,"nativeCapacity"));
  }
  Run("class M;include Enumerable;def each;yield 1,2,3,4;yield 1,2,3,4;end;end;$r=M.new.max(8){|a,b|0};$a=$r[0];$b=$r[1]");var first=Ref(Globals(r)["$a"]!);var second=Ref(Globals(r)["$b"]!);Assert.NotSame(first,second);
  foreach(var a in new[]{first,second}){Assert.Equal(8,Field(a,"nativeEmbedCapacity"));Assert.Equal(8,Field(a,"nativeCapacity"));}
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedDispatchUsesCurrentPrivateEachAndEnumerableReplacement(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;yield 3;yield 1;end;private :each;end;$e=E.new");using var query=r.PrepareBytecode("puts $e.max;puts $e.max(1)",useJson:json);
  query.Execute();Run("class E;def each;yield 8;yield 4;end;private :each;end");query.Execute();Run("module Enumerable;def max(*a);99;end;end");query.Execute();Assert.Equal("3\n3\n8\n8\n99\n99\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void GenericFrozenBorrowedSubclassSourceRemainsUntouched(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class S<Array;end;$sub=S;$seed=[3,1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end");var g=Globals(r);var seed=Ref(g["$seed"]!);var type=seed.GetType();var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var borrowed=(Array)buffer.GetValue(seed)!;var before=borrowed.Cast<object>().ToArray();
  var source=type.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Single().Invoke([Ref(g["$sub"]!),borrowed]);type.GetProperty("Count")!.SetValue(source,2);type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(source,true);var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(f=>(f,f.GetValue(source))).ToArray();g["$a"]=g["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[source]);
  Run("$scalar=Wrapper.new.max;$r=Wrapper.new.max(8);$base=Array;$rc=$r.class;raise 'value' if $scalar!=3 || $r!=[3,1];$r<<9");Assert.NotSame(source,Ref(g["$r"]!));Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));foreach(var(f,old)in fields)Assert.Equal(old,f.GetValue(source));Assert.Equal(before,borrowed.Cast<object>().ToArray());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
