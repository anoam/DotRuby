using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableSortTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each;yield 3;yield 1;yield 2;99;end;end;r=E.new.sort;puts r.class,r.length,r;puts E.new.sort{|a,b|b<=>a};class Z;include Enumerable;def each;false;end;end;puts Z.new.sort.class,Z.new.sort.length;class O;include Enumerable;def each;yield nil;end;end;puts O.new.sort[0].nil?;puts({c:3,a:1,b:2}.sort{|a,b|a[1]<=>b[1]})
""", "f36eb8e48291617026c77e07317849203cdb3e91c96e5b308b11050a76635232", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 3;yield 1;end;private :each;def to_a;raise 'to_a';end;end;class W<E;def sort;puts 'wrapper';super;end;end;puts W.new.sort;class E;def each;puts 'current';yield 8;yield 4;end;private :each;end;puts W.new.sort;class M;include Enumerable;def method_missing(n,*a,**kw);puts n,a.length,kw.length;yield 9;yield 2;end;private :method_missing;end;puts M.new.sort;class Array;def sort!;raise 'sort!';end;end;puts E.new.sort
""", "fd9b47ac707a03c1074bbea3c8126cda265e54e1aca80aa3879baa9a185758a9", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["arity", """
class E;include Enumerable;def each;puts 'each';yield 2;yield 1;end;end;begin;E.new.sort(1);rescue ArgumentError=>e;puts e.message;end;begin;E.new.sort(1,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end;begin;E.new.sort(k:1);rescue ArgumentError=>e;puts e.message;end;puts E.new.sort(**{});puts E.new.sort.class
""", "649c2c8d1c1a981f5e712ee7a8304cc68e0256ee66af274c6d8e768bba7acd57", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["packing", """
class E;include Enumerable;def each;puts(yield).nil?;puts(yield nil).nil?;puts(yield 1,2).nil?;puts(yield $a).nil?;yield 1,2;end;end;$a=[4,5];r=E.new.sort{|a,b|0};puts r.length,r[0].nil?,r[1].nil?,r[2]==[1,2],r[3].equal?($a),!r[2].equal?(r[4]);puts r[2].class
""", "f4d2ffe05e898d8331a77abb0301d448fe260d7b9a96754aa8899dc8155dc067", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["materialization", """
class E;include Enumerable;def each;puts 'start';yield 3;puts 'middle';yield 1;yield 2;puts 'end';88;end;end;puts E.new.sort{|a,b|puts 'cmp',a,b;a<=>b};class Bad;include Enumerable;def each;begin;yield 2;yield 1;raise 'materialize';ensure;puts 'ensure';end;end;end;begin;Bad.new.sort{|a,b|raise 'wrong cmp'};rescue RuntimeError=>e;puts e.message;end;class R;include Enumerable;def each;begin;yield 2;yield 1;ensure;return 77;end;end;end;puts R.new.sort
""", "5cc4ae7ba22c8b9100e18822a4eaf9d061df5621063b0fe368ce15f3b781bcf5", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["retained", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 3;yield 1;yield 2;end;end;r=E.new.sort;puts r;puts $late.call(0).nil?,r.length,r[3];r.clear;puts $late.call(7).nil?,r[0];class B;include Enumerable;def each;$failed=->(x){yield x};yield 2;raise 'each failed';end;end;begin;B.new.sort;rescue RuntimeError=>e;puts e.message;end;puts $failed.call(8).nil?
""", "7ea20a0ef95ab874e6efd77836b2126c344aa41608a46c11b4ae0a128165cf71", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["comparator-callback", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 3;yield 1;yield 2;end;end;n=0;r=E.new.sort{|a,b|n=n+1;puts $late.call(99).nil? if n==1;a<=>b};puts n,r.length,r;puts $late.call(88).nil?,r.length,r[3];begin;E.new.sort{|a,b|$late.call(7);raise 'cmp'};rescue RuntimeError=>e;puts e.message;end;puts $late.call(8).nil?
""", "cffa70d596fe5ac6d2b0e41d41951027412f7769a820c5fb687247bc42e33756", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 3;yield 1;yield 2;ensure;puts 'each ensure';end;end;end;puts E.new.sort{|a,b|break 44};puts E.new.sort{|a,b|next b<=>a};n=0;puts E.new.sort{|a,b|n=n+1;redo if n==1;a<=>b};puts n;def f;E.new.sort{|a,b|return 88};end;puts f;puts catch(:done){E.new.sort{|a,b|throw :done,99}};begin;E.new.sort{|a,b|raise 'compare'};rescue RuntimeError=>e;puts e.message;end
""", "0ddc165c9879161128670feacec9cc9abc93a80470ab4728e9857c354a1c01d8", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-keywords", """
def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;yield;yield **{};yield 1,**{};yield({});yield 1,{};yield 1,k:7;yield 1,2,k:8;yield $h;end;end;$h={};r=E.new.sort{|a,b|0};puts r.length,r[0].nil?,r[1].nil?,r[2],r[3].class,r[4].length,r[5].length,r[6].length,r[7].equal?($h);f(r[5][1]);f(r[6][2]);class Late;include Enumerable;def each;$kw=->(){yield k:9};$empty=->(){yield **{}};end;end;r=Late.new.sort;puts $kw.call.nil?,$empty.call.nil?,r.length,r[1].nil?;f(r[0])
""", "215b521c57b63f5765306c0404b165d8877223205186d8bfd8960d42d204437e", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["default-comparison", """
class V;def initialize(n);@n=n;end;def n;@n;end;def <=>(other);puts @n,other.n;@n<=>other.n;end;private :<=>;end;class E;include Enumerable;def each;yield V.new(3);yield V.new(1);yield V.new(2);end;end;r=E.new.sort;puts r[0].n,r[1].n,r[2].n;class G;include Enumerable;def each;yield $a;yield $b;end;end;[[1,nil],[1,false],[2.0,1.0],[9223372036854775808,-9223372036854775809]].each{|p|$a=p[0];$b=p[1];begin;r=G.new.sort;puts r[0],r[1];rescue ArgumentError,NoMethodError=>e;puts e.class;end}
""", "559999a3677293277299f53f711702544c8982be0117a3c4ac927cae1c766869", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["comparison-sign", """
class S;def >(n);puts '>';true;end;def <(n);puts '<';false;end;private :>;private :<;end;class E;include Enumerable;def each;yield 2;yield 1;end;end;puts E.new.sort{|a,b|S.new};[nil,false,1.5,-1.5,0].each{|v|begin;puts E.new.sort{|a,b|v};rescue ArgumentError,NoMethodError=>e;puts e.class;end}
""", "b6f3a08706059314abd5d348c0d87b65fef78c13fd5ecb2610b28bdd7c1e4da2", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["large-live", """
class E;include Enumerable;def each;$late=->(x){yield x};i=$n;while i>0;yield i;i=i-1;end;end;end;[3,4,20,78,79,80,129].each{|n|$n=n;calls=0;r=E.new.sort{|a,b|calls=calls+1;puts $late.call(999).nil? if calls==1;a<=>b};puts n,calls,r.length,r[0],r[n-1];puts $late.call(888).nil?,r.length,r[n]};
""", "b1d62b7b39011a259d8a0ef6cd97dac26b6b4887db09698de2ef372573b493ad", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["reentry", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 3;yield 2;yield 1;end;end;once=false;r=E.new.sort{|a,b|if !once;once=true;puts E.new.sort{|x,y|x<=>y};end;a<=>b};puts r;puts $late.call(9).nil?,r.length
""", "df07cffb0c87dc985a3458b56ccf7bb32b40dcc50e20a139dfffecca2b2cc485", json,optimize,exits];
 }
 [Theory][MemberData(nameof(Cases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  Assert.NotEmpty(name);using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static IDictionary Globals(RubyInterpreter r)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(r)!;
 private static object Ref(object v)=>v.GetType().GetProperty("Reference")!.GetValue(v)!;
 private static object? Field(object v,string n)=>v.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(v);
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void RetainedCollectorAppendsToSortedResultAndChecksFrozen(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class E;include Enumerable;def each;$late=->(x){yield x};yield 3;yield 1;yield 2;end;end;$r=E.new.sort;puts $r;puts $late.call(0).nil?,$r.length,$r[3]");
  var result=Ref(Globals(r)["$r"]!);result.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(result,true);
  Run("begin;$late.call(9);rescue FrozenError=>e;puts e.class;end;puts $r.length,$r[3]");
  Assert.Same(result,Ref(Globals(r)["$r"]!));Assert.Equal("1\n2\n3\ntrue\n4\n0\nFrozenError\n4\n0\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void DefaultGrowthSurvivesDirectDestructiveSortAndLateWrites(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class E;include Enumerable;def each;i=$n;while i>0;yield i;i=i-1;end;$late=->(x){yield x};end;end");
  int Capacity(int n){var c=3;while(c<n)c+=1+Math.Max(c/2,16);return c;}
  foreach(var n in new[]{0,1,2,3,4,19,20,36,37,78,79,80,129})
  {
   Run($"$n={n};$r=E.new.sort;$base=Array;$rc=$r.class");var g=Globals(r);var a=Ref(g["$r"]!);
   Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));Assert.Equal(3,Field(a,"nativeEmbedCapacity"));Assert.Equal(Capacity(n),Field(a,"nativeCapacity"));Assert.Equal(n,a.GetType().GetProperty("Count")!.GetValue(a));
   Run("$late.call(999)");Assert.Same(a,Ref(g["$r"]!));Assert.Equal(Capacity(n+1),Field(a,"nativeCapacity"));Assert.Equal(n+1,a.GetType().GetProperty("Count")!.GetValue(a));
  }
  Run("class M;include Enumerable;def each;yield 1,2,3,4;yield 1,2,3,4;end;end;$r=M.new.sort{|a,b|0};$a=$r[0];$b=$r[1]");var first=Ref(Globals(r)["$a"]!);var second=Ref(Globals(r)["$b"]!);Assert.NotSame(first,second);
  foreach(var a in new[]{first,second}){Assert.Equal(8,Field(a,"nativeEmbedCapacity"));Assert.Equal(8,Field(a,"nativeCapacity"));}
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void GenericFrozenBorrowedSubclassSourceRemainsUntouched(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class S<Array;end;$sub=S;$seed=[3,1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;def to_a;raise 'wrong';end;end");
  var g=Globals(r);var seed=Ref(g["$seed"]!);var type=seed.GetType();var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var borrowed=(Array)buffer.GetValue(seed)!;var before=borrowed.Cast<object>().ToArray();
  var source=type.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Single().Invoke([Ref(g["$sub"]!),borrowed]);type.GetProperty("Count")!.SetValue(source,2);type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(source,true);
  var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(f=>(f,f.GetValue(source))).ToArray();g["$a"]=g["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[source]);
  Run("$r=Wrapper.new.sort;$base=Array;$rc=$r.class;$r<<9");Assert.NotSame(source,Ref(g["$r"]!));Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));foreach(var(f,old)in fields)Assert.Equal(old,f.GetValue(source));Assert.Equal(before,borrowed.Cast<object>().ToArray());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
