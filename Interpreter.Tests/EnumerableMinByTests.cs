using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableMinByTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each;yield 3;yield 1;yield 2;99;end;end;puts E.new.min_by{|x|x},E.new.min_by(nil){|x|x},E.new.min_by(2){|x|x},E.new.min_by(8){|x|x};class Z;include Enumerable;def each;false;end;end;puts Z.new.min_by{|x|raise 'key'}.nil?,Z.new.min_by(2){|x|raise 'key'}.length;puts({c:3,a:1,b:2}.min_by{|a|a[1]})
""", "3e26fb078902bad87aceedddea7b2d09df8a021c7733feabd4723e48bc42438d", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count", """
class E;include Enumerable;def each;puts 'each';yield 3;yield 1;end;end;class N;def to_int;puts 'to_int';2;end;end;e=E.new.min_by(N.new);puts e.class;puts e.each{|x|x};[-1,1152921504606846976,144115188075855872].each{|n|begin;E.new.min_by(n){|x|x};rescue ArgumentError=>e;puts e.message;end};[1.9,0.2,-0.2].each{|n|puts E.new.min_by(n){|x|x}.length};a=E.new.min_by(0){raise 'key'};b=E.new.min_by(0){raise 'key'};puts a.class,a.length,!a.equal?(b);begin;E.new.min_by('2'){|x|x};rescue TypeError=>e;puts e.class;end
""", "f55ce589697f8ca579e66dcb9733a5c0cd8a56acdd9b1d3dcc8fcb8baa11066c", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 3;yield 1;yield 2;ensure;puts 'each ensure';end;end;end;puts E.new.min_by{|x|break 44};puts E.new.min_by(2){|x|break 45};puts E.new.min_by{|x|next 0-x};n=0;puts E.new.min_by{|x|n=n+1;redo if n==1;x};puts n;def f;E.new.min_by(2){|x|return 88};end;puts f;puts catch(:done){E.new.min_by{|x|throw :done,99}};begin;E.new.min_by(2){|x|raise 'key'};rescue RuntimeError=>e;puts e.message;end
""", "fcf1b227f3a6596ced5c3bf3d26cb274633754b041d3d723dfcbf4dfdbb904d9", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count-ties", """
class V;def initialize(n,id);@n=n;@id=id;end;def n;@n;end;def id;@id;end;end;class E;include Enumerable;def each;i=0;while i<17;yield V.new(i%3,i);i=i+1;end;end;end;puts E.new.min_by{|a|a.n}.id;[1,2,3,4,8].each{|n|r=E.new.min_by(n){|a|a.n};puts 'n',n;r.each{|v|puts v.id}}
""", "b8a2eb2375a2a2813272df3ab2edcb8568f78235a38e279430256e08ac234f90", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["heap-schedule", """
class E;include Enumerable;def each;i=$len;while i>0;yield i;i=i-1;end;end;end;[0,1,21,37,80,81,140,200].each{|n|$len=n;calls=0;r=E.new.min_by(20){|x|calls=calls+1;x};puts n,calls,r.length,r[0],r[19]}
""", "56f6f9e00625e080a218eb60b6e706b7117854be5c09a18edd3db8195084aef1", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["protocol", """
class Private18;include Enumerable;def each;puts 'private';yield 4;yield 1;end;private :each;def size;puts 'size';10;end;private :size;end
class Deferred18;def to_int;puts 'convert';2;end;end
e=Private18.new.min_by(Deferred18.new);puts 'deferred';puts e.size;puts e.each{|x|x}
e=Private18.new.min_by(**{});puts e.size;puts e.each{|x|x}
e=Private18.new.min_by(nil);puts e.each{|x|x}
class MM18;include Enumerable;def method_missing(name);puts name;yield 8;yield 3;end;end
puts MM18.new.min_by(2){|x|x}
class Current18;include Enumerable;def each;yield 8;yield 4;end;end
e=Current18.new.min_by
class Current18;def each;yield 7;yield -3;end;end
puts e.each{|x|x}
class Cmp18;def initialize(v);@v=v;end;def v;@v;end;def <=>(o);puts @v;puts o.v;@v<=>o.v;end;private :<=>;end
puts [3,1,2].min_by{|x|Cmp18.new(x)}
puts [3,1,2].min_by(2){|x|Cmp18.new(x)}
class Ignore18;include Enumerable;def each;yield 3;yield 1;end;def to_a;raise 'to-a';end;end
puts Ignore18.new.min_by{|x|x}
puts({a:3,b:1}.min_by{|a,b|b})
class Array;def each;yield 8;yield -3;end;end
puts [3,2,1].min_by{|x|x}
""", "c5799ff9aad585c00f3ffe23910c999a8afb3a46ba484704b359938e294a41c8", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["packing", """
class Pack18;include Enumerable;def each;yield;yield 4;yield 2,8;yield **{};yield a:1;yield({a:2});yield 5,**{};end;end
i=0;r=Pack18.new.min_by{|x|puts x==nil;i+=1;i};puts r==nil
i=0;r=Pack18.new.min_by(8){|x|i+=1;i};puts r.length;puts r[0]==nil;puts r[1];puts r[2];puts r[3]==nil;puts r[4][:a];puts r[5][:a];puts r[6]
class Pos18;include Enumerable;def each;$hash18={a:5};yield $hash18;end;end
r=Pos18.new.min_by{|x|puts x.equal?($hash18);0};puts r.equal?($hash18)
""", "11e159c944eb5d77c84f6fcdefe4e04baa3cb6681da74c9d8ebfe6b358be78e4", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["errors", """
class Error18;include Enumerable;def each;puts 'source';yield 4;yield 2;raise 'source-error';end;end
begin;Error18.new.min_by{|x|puts x;x};rescue RuntimeError=>e;puts e.message;end
begin;Error18.new.min_by(2){|x|puts x;x};rescue RuntimeError=>e;puts e.message;end
puts Error18.new.min_by(0){|x|raise 'key'}.length
puts [4,2,8].min_by{|x|break 23}
puts [4,2,8].min_by(2){|x|break 24}
class Key18;def <=>(o);nil;end;end
begin;[2,1].min_by{|x|Key18.new};rescue ArgumentError;puts 'comparison-error';end
class Sign18;def >(x);puts 'gt';false;end;def <(x);puts 'lt';true;end;end
class SignKey18;def <=>(o);Sign18.new;end;end
puts [2,1].min_by{|x|SignKey18.new}
""", "ea3b9dfe03a9e0235d6c08e45f48ec75a095406fcd024477efa7ca82aff80bcc", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["live", """
class Live18;include Enumerable;def each;$cb18=->(v){yield v};yield 4;yield 2;yield 3;end;end
once=false
r=Live18.new.min_by{|x|puts 'key';puts x;if !once;once=true;puts $cb18.call(-1);end;x};puts r
puts $cb18.call(-2);puts r
once=false
r=Live18.new.min_by(2){|x|puts 'key-count';puts x;if !once;once=true;puts $cb18.call(-1);end;x};puts r
""", "922485a79e49d35111fc98ff0b2edc18e022af107365d43aae2a872e0eac00ae", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["normalized-argc", """
class Raw18;include Enumerable;def each;yield;yield **{};yield 3,30;yield 2,20;yield 1,10;end;end
puts Raw18.new.min_by{|x|puts x.nil?;0}==nil
""", "d4c9e95a1abb242c9b8d9debfa63cacb6b501819fb36e17dd86ed7283aca9ab2", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["trace", """
class KeyTrace18;def initialize(id,k);@id=id;@k=k;end;def id;@id;end;def k;@k;end;def <=>(o);puts 'cmp';puts @id;puts o.id;@k<=>o.k;end;end
class Trace18;include Enumerable;def each;i=0;while i<35;yield i;i+=1;end;end;end
r=Trace18.new.min_by(2){|x|puts 'key';puts x;KeyTrace18.new(x,x%7)};puts 'result';puts r
puts [8,3,6,1,9,2,4,0,7,5].min_by(3){|x|KeyTrace18.new(x,x%3)}
""", "771f778e6d3fd40b97df5415a97e58655ac7b3cc28157c8eaba1012b1f967358", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["replay", """
class Replay18;include Enumerable;def each;yield 8;yield 3;end;def size;puts 'size';10;end;private :size;end
$arg18=Object.new;e=Replay18.new.min_by($arg18);puts e.size
class Replay18;def min_by(x);puts x.equal?($arg18);yield 77;end;end
puts e.each{|x|x}
class KwReplay18;include Enumerable;def each;yield 8;end;end
$kw18={a:5};e=KwReplay18.new.min_by(**$kw18)
class KwReplay18;def min_by(a:);puts a;yield 99;end;end
puts e.each{|x|x}
class EmptyReplay18;include Enumerable;def each;yield 3;end;end
e=EmptyReplay18.new.min_by(**{})
class EmptyReplay18;def min_by;yield 88;end;end
puts e.each{|x|x}
""", "a74e899a17794ac5455452532efb45cd94d7ea0cd550711513c12167b8c62d00", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["retained", """
class Retained18;include Enumerable;def each;$ret18=->(v){yield v};yield 4;yield 2;yield 3;end;end
class RetKey18;def initialize(v);@v=v;end;def v;@v;end;def <=>(other);if !$once18;$once18=true;puts $ret18.call(-1);end;puts @v;puts other.v;@v<=>other.v;end;end
$once18=false
r=Retained18.new.min_by(10){|x|puts 'key';puts x;RetKey18.new(x)}
puts 'result';puts r
""", "f336ba60d17426a40f7c8d215fee25f0d3e700c0a9df40ac8752b90b172ecf93", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["memo", """
class Memo18;include Enumerable;def each;$memo18=->(v){yield v};yield 4;yield 2;yield 3;end;end
once=false
r=Memo18.new.min_by{|x|puts 'key';puts x;if x==2 && !once;once=true;puts $memo18.call(-1);end;x};puts r
class Tuple18;include Enumerable;def each;yield 7,8;end;end
r=Tuple18.new.min_by{|x|$tuple18=x;x[0]=9;0};puts r.equal?($tuple18);puts r
class MemoKey18;def initialize(v);@v=v;end;def v;@v;end;def <=>(other);if !$memo_once18;$memo_once18=true;puts $memo18.call(-1);end;@v<=>other.v;end;end
$memo_once18=false
r=Memo18.new.min_by{|x|MemoKey18.new(x)};puts r
""", "63ef3dc907b5a89e35d5d7c9c546133f871157e648856ccd83ae0e5dbde18599", json,optimize,exits];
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
 public void PairedHiddenFactoryTracksIndividualPushesFilterAndFoldResize(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;i=$len;while i>0;yield i;i=i-1;end;end;end");
  foreach(var n in new[]{1,2,3,4,8,10,19,20,21,30}) foreach(var length in new[]{0,1,3,20,21,36,37,79,80,81,120,140,200})
  {
   var factory=n*8;var slot=factory>78?3:factory<=3?3:factory<=8?8:factory<=18?18:factory<=38?38:78;
   long capacity=Math.Max(slot,factory);var raw=0;var curlen=0;
   void Resize(int next){if(raw==next)return;var old=raw;raw=next;if(next<=slot)capacity=slot;else if(old>next+16)capacity=next;}
   void Filter(){if(curlen<=n)return;curlen=n;Resize(n*2);}
   void Push(){if(raw==capacity)capacity=raw+1+Math.Max(capacity/2,16);raw++;}
   for(var i=0;i<length;i++){Push();Push();curlen++;if(curlen==n*4)Filter();}Filter();Resize(raw/2);
   Run($"$len={length};$r=E.new.min_by({n}){{|x|x}};$base=Array;$rc=$r.class");var g=Globals(r);var a=Ref(g["$r"]!);
   Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));Assert.Equal(slot,Field(a,"nativeEmbedCapacity"));Assert.Equal((int)capacity,Field(a,"nativeCapacity"));Assert.Equal(Math.Min(length,n),a.GetType().GetProperty("Count")!.GetValue(a));
   Run("$r<<999");if(raw==capacity)capacity=raw+1+Math.Max(capacity/2,16);Assert.Equal((int)capacity,Field(a,"nativeCapacity"));
  }
  Run("class M;include Enumerable;def each;yield 1,2,3,4;yield 1,2,3,4;end;end;$r=M.new.min_by(8){|x|0};$a=$r[0];$b=$r[1]");var first=Ref(Globals(r)["$a"]!);var second=Ref(Globals(r)["$b"]!);Assert.NotSame(first,second);
  foreach(var a in new[]{first,second}){Assert.Equal(8,Field(a,"nativeEmbedCapacity"));Assert.Equal(8,Field(a,"nativeCapacity"));}
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedDispatchUsesCurrentPrivateEachAndEnumerableReplacement(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;yield 3;yield 1;end;private :each;end;$e=E.new");using var query=r.PrepareBytecode("puts $e.min_by{|x|x};puts $e.min_by(1){|x|x}",useJson:json);
  query.Execute();Run("class E;def each;yield 8;yield 4;end;private :each;end");query.Execute();Run("module Enumerable;def min_by(*a);99;end;end");query.Execute();Assert.Equal("1\n1\n4\n4\n99\n99\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void GenericFrozenBorrowedSubclassSourceRemainsUntouched(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class S<Array;end;$sub=S;$seed=[3,1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end");var g=Globals(r);var seed=Ref(g["$seed"]!);var type=seed.GetType();var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var borrowed=(Array)buffer.GetValue(seed)!;var before=borrowed.Cast<object>().ToArray();
  var source=type.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Single().Invoke([Ref(g["$sub"]!),borrowed]);type.GetProperty("Count")!.SetValue(source,2);type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(source,true);var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(f=>(f,f.GetValue(source))).ToArray();g["$a"]=g["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[source]);
  Run("$scalar=Wrapper.new.min_by{|x|x};$r=Wrapper.new.min_by(8){|x|x};$base=Array;$rc=$r.class;raise 'value' if $scalar!=1 || $r!=[1,3];$r<<9");Assert.NotSame(source,Ref(g["$r"]!));Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));foreach(var(f,old)in fields)Assert.Equal(old,f.GetValue(source));Assert.Equal(before,borrowed.Cast<object>().ToArray());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
