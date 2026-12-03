using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableToHashTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each(*args);puts args.length,args;puts (yield :a,1).class;(yield [:b,2]);yield :a,3;91;end;end;r=E.new.to_h(7,8);puts r.class,r.length,r[:a],r[:b],r.default.nil?,r.default_proc.nil?,r.compare_by_identity?;class Z;include Enumerable;def each;99;end;end;puts Z.new.to_h.class,Z.new.to_h.length
""", "9e4cd5cfd3fcc81b485bac8518ec1ada9f0b3a58884bb5dc40ef8b25a8d60a79", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["block", """
class E;include Enumerable;def each;yield;yield nil;yield 1,2;yield [3,4];yield false;end;end;i=0;r=E.new.to_h{|a,b|i=i+1;puts i,a.class,b.class;[i,[a,b]]};puts r.length,r[3]==[1,2],r[4]==[3,4];class K;include Enumerable;def each;yield 9,10;end;end;puts K.new.to_h{|a|[a.class,a]}.length
""", "c218d85fd0779570b23f5c620ce752d660c28ec8efa00272a4679fd4cfc17f1e", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["ownership", """
class E;include Enumerable;def each(x);puts 'private',x;yield :a,1;end;private :each;def to_a;raise 'wrong';end;end;class W<E;def to_h(x);puts 'wrapper';super;end;end;puts W.new.to_h(9)[:a];class E;def each(x);yield :b,x;end;private :each;end;puts W.new.to_h(10)[:b];class M;include Enumerable;def method_missing(n,*args,**kw);puts n,args.length,args,kw.length;yield :k,7;end;private :method_missing;end;puts M.new.to_h(11,k:12)[:k]
""", "016300a6435ad8211985ce1c833dfcb90d13bff9cee19bf461a785cddce4c2dc", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["keywords", """
class E;include Enumerable;def each(*args,k: :none,**kw);puts args.length,k,kw.length;puts args[0].class if args.length>0;yield :a,1;end;end;puts E.new.to_h(k:7)[:a];E.new.to_h(**{});class R;include Enumerable;def each(k:);raise 'body';end;end;begin;R.new.to_h(k:8);rescue ArgumentError=>e;puts e.message;end;class N;include Enumerable;def each(**nil);puts 'body';end;end;begin;N.new.to_h(k:1);rescue ArgumentError=>e;puts e.message;end
""", "4861254f8bcba29c0ae0fe3c9cca7d7c69fc04a8f934f54bdf365e2d4bf78b73", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["keyword-copy", """
class E;include Enumerable;def each(h);puts h.equal?($h),h[:payload].equal?($payload),h.default,h.compare_by_identity?;h[:k]=88;h[:payload]<<3;yield :a,h;end;end;$payload=[1,2];$h={k:7,payload:$payload};$h.default=44;$h.compare_by_identity;r=E.new.to_h(**$h);puts $h[:k],$h[:payload].length,r[:a][:k];E.new.to_h($h);puts $h[:k]
""", "56985321dc4688fbb644ed6ff4ded03bad47d94f340044821c647b6c64d5cfda", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["conversion", """
class P;def to_ary;puts 'private';[:a,1];end;private :to_ary;end;class E;include Enumerable;def each;yield P.new;end;end;puts E.new.to_h[:a];class P;def to_ary;puts 'current';[:b,2];end;private :to_ary;end;puts E.new.to_h[:b];class A<Array;def to_ary;raise 'wrong';end;end;$a=[:c,3];class <<$a;def to_ary;raise 'wrong';end;end;class Z;include Enumerable;def each;yield $a;end;end;puts Z.new.to_h[:c]
""", "e38eb72ecb0479768faf1e647cbe0745f76be61e5d41f8f158f87598f2ba8d51", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["conversion-hooks", """
class P;def respond_to?(n,*a);puts 'respond',n;true;end;def method_missing(n,*a);puts 'missing',n,a.length;[:m,7];end;private :method_missing;end;class E;include Enumerable;def each;yield P.new;end;end;puts E.new.to_h[:m];class Q;def respond_to_missing?(n,p);puts n,p;true;end;def method_missing(n,*a);puts n;[:q,8];end;private :respond_to_missing?;private :method_missing;end;class F;include Enumerable;def each;yield Q.new;end;end;puts F.new.to_h[:q]
""", "a74279e8c06bdce0157933750f10e63892b27cd36e6ccb08ee721afd1405a122", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["errors", """
class E;include Enumerable;def each;yield $entry;end;end;class N;def to_ary;puts 'nilhook';nil;end;end;class Bad;def to_ary;puts 'badhook';false;end;end;[nil,false,7,N.new,Bad.new,[],[1],[1,2,3]].each{|x|$entry=x;begin;E.new.to_h;rescue TypeError=>e;puts e.message;rescue ArgumentError=>e;puts e.message;end};begin;E.new.to_h{|x|nil};rescue TypeError=>e;puts e.message;end
""", "cdd27ab2bd41ef8cbd6f78b606013c03046b73d399323c9ec3aa110334d89ed8", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["retained", """
class E;include Enumerable;def each;$late=->(x){yield x};$multi=->(a,b){yield a,b};$seen=yield :a,1;99;end;end;r=E.new.to_h;puts $seen.equal?(r),$late.call([:b,2]).equal?(r),r.length;$seen.clear;puts $multi.call(:c,3).equal?(r),r.length,r[:c];class B;include Enumerable;def each;$bad=->(x){yield x};yield :x,4;raise 'failure';end;end;begin;B.new.to_h;rescue RuntimeError=>e;puts e.message;end;puts $bad.call([:y,5]).length;class C;include Enumerable;def each;$c=->(x){yield x};end;end;i=0;r=C.new.to_h{|x|i=i+1;[i,x]};puts $c.call(8).equal?(r),r[1],$c.call(9).equal?(r),r[2]
""", "a8a4fd3c65c684b48bff36f581f3e3ba9b25d47792cb6bcdb4dda37d79bc1a41", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield :a,1;throw :done,17;ensure;puts 'ensure';end;end;end;puts catch(:done){E.new.to_h;99};class R;include Enumerable;def each;begin;yield :a,1;ensure;return 77;end;end;end;puts R.new.to_h[:a];class B;include Enumerable;def each;begin;yield 1;ensure;puts 'cleanup';end;end;end;puts B.new.to_h{|x|break 44};r=B.new.to_h{|x|next [:n,x]};puts r[:n]
""", "ccd2ed5aebdb05b498513e0e889e0ef718edc17a8a2704ef3d7a62edb3af8f60", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-keywords", """
def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;yield;yield **{};yield 1,**{};yield({});yield 1,{};yield 1,k:7;yield 1,2,k:8;end;end;i=0;r=E.new.to_h{|a,b,c|i=i+1;puts i,a.class,b.class,c.class;f(a) if i==4;f(b) if i==6;f(c) if i==7;[i,[a,b,c]]};puts r.length;class K;include Enumerable;def each;yield :k,**{v:7};end;end;r=K.new.to_h;f(r[:k]);puts r[:k][:v]
""", "02f3d929425ae4c8f50470f477c0a9af7e8fd1be93e3f9b896827bf162b444c5", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-retained", """
def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;$late=->(){yield k:7};$empty=->(){yield **{}};$multi=->(){yield 1,k:8};end;end;i=0;r=E.new.to_h{|a,b|i=i+1;f(a);f(b);[i,a]};puts $late.call.equal?(r),$empty.call.equal?(r),$multi.call.equal?(r),r.length;class N;include Enumerable;def each;yield k:9;E.new.to_h{|a|[:a,a]};yield **{};end;end;i=0;r=N.new.to_h{|a|i=i+1;[i,a]};f(r[1]);puts r[2].nil?
""", "2185e2fedb2b11943128d091a264c60d63cd999ddb87fc496993172e17da44ee", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["string-keys", """
class E;include Enumerable;def each;yield $key,$payload;$key<<'x';yield 'a',9;yield :b,2;yield :b,3;end;end;$key='a';$payload=[1,2];r=E.new.to_h;puts r.length,r['a'],r['ax'].nil?,r[:b];puts r.keys[0].equal?($key),r.values[0]==9;class K;include Enumerable;def each;yield 'z',$payload;end;end;r=K.new.to_h;puts r['z'].equal?($payload);r['z']<<3;puts $payload.length
""", "18f7e830fc3ef3538b4fdeb2c15dc1dd50becf34e7973558954b92a7d112c6c9", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["special-errors", """
class E;include Enumerable;def each;yield $x;end;end;[nil,true,false].each{|x|$x=x;begin;E.new.to_h;rescue TypeError=>e;puts e.message;end;begin;E.new.to_h{|v|x};rescue TypeError=>e;puts e.message;end}
""", "32de98d8971424977a486a685da9c41ea735f8e1a5f53885fdcfded7eafdecfe", json,optimize,exits];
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
 public void RetainedFrozenCallbacksConvertAndValidateBeforeCheckingMutable(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  void Freeze(string name){var h=Ref(Globals(r)[name]!);h.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(h,true);}
  Run("class P;def to_ary;puts 'convert';$pair;end;private :to_ary;end;class E;include Enumerable;def each;$late=->(x){yield x};end;end;$r=E.new.to_h");Freeze("$r");
  Run("[nil,[],[1,2,3],[:a,1]].each{|p|$pair=p;begin;$late.call(P.new);rescue TypeError=>e;puts e.class;rescue ArgumentError=>e;puts e.class;rescue FrozenError=>e;puts e.class;end};puts $r.length;class B;include Enumerable;def each;$block=->(x){yield x};end;end;$calls=0;$b=B.new.to_h{|x|$calls=$calls+1;puts 'block';x}");Freeze("$b");
  Run("begin;$block.call([:b,2]);rescue FrozenError=>e;puts e.class;end;puts $calls,$b.length");
  Assert.Equal("convert\nTypeError\nconvert\nArgumentError\nconvert\nArgumentError\nconvert\nFrozenError\n0\nblock\nFrozenError\n1\n0\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void FreshBaseHashKeepsNativeInsertionModeAndRetainedWrites(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class E;include Enumerable;def each;i=0;while i<$n;yield i,i;i=i+1;end;$late=->(k,v){yield k,v};end;end");
  foreach(var n in new[]{0,1,7,8,9,16,33})
  {
   Run($"$n={n};$r=E.new.to_h;$base=Hash;$rc=$r.class");var g=Globals(r);var h=Ref(g["$r"]!);Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));Assert.Equal(n>8,Field(h,"hasStAssociationLookup"));Assert.Equal(false,h.GetType().GetProperty("ComparesByIdentity",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
   Run("$seen=$late.call(999,7)");Assert.Same(h,Ref(g["$seen"]!));Assert.Equal(n+1,h.GetType().GetProperty("Count")!.GetValue(h));Assert.Equal(n+1>8,Field(h,"hasStAssociationLookup"));
  }
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void YieldedKeywordHashesLoseInvocationMarkerAndKeepPositionalIdentity(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);using var c=r.PrepareBytecode("class E;include Enumerable;def each;yield :a,k:7;yield :b,$h;$late=->(){yield :c,k:8};end;end;$h={};$r=E.new.to_h;$late.call;$a=$r[:a];$b=$r[:b];$c=$r[:c]",useJson:json);c.Execute();var g=Globals(r);
  foreach(var name in new[]{"$a","$b","$c"}){var h=Ref(g[name]!);Assert.Equal(false,h.GetType().GetProperty("IsKeywordArguments")!.GetValue(h));}
  Assert.Same(Ref(g["$h"]!),Ref(g["$b"]!));
 }
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
