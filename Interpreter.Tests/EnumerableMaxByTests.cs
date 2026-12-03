using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableMaxByTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each;yield 3;yield 1;yield 2;99;end;end;puts E.new.max_by{|x|x},E.new.max_by(nil){|x|x},E.new.max_by(2){|x|x},E.new.max_by(8){|x|x};class Z;include Enumerable;def each;false;end;end;puts Z.new.max_by{|x|raise 'key'}.nil?,Z.new.max_by(2){|x|raise 'key'}.length;puts({c:3,a:1,b:2}.max_by{|a|a[1]})
""", "c1ab9a223b8ca08482092696870481d8d821d8b900dcc14a21b091085a93c695", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count", """
class E;include Enumerable;def each;puts 'each';yield 3;yield 1;end;end;class N;def to_int;puts 'to_int';2;end;end;e=E.new.max_by(N.new);puts e.class;puts e.each{|x|x};[-1,1152921504606846976,144115188075855872].each{|n|begin;E.new.max_by(n){|x|x};rescue ArgumentError=>e;puts e.message;end};[1.9,0.2,-0.2].each{|n|puts E.new.max_by(n){|x|x}.length};a=E.new.max_by(0){raise 'key'};b=E.new.max_by(0){raise 'key'};puts a.class,a.length,!a.equal?(b);begin;E.new.max_by('2'){|x|x};rescue TypeError=>e;puts e.class;end
""", "028a5effb407403fad3364fc557df8baad5642e63896bae055223408205ee256", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 3;yield 1;yield 2;ensure;puts 'each ensure';end;end;end;puts E.new.max_by{|x|break 44};puts E.new.max_by(2){|x|break 45};puts E.new.max_by{|x|next 0-x};n=0;puts E.new.max_by{|x|n=n+1;redo if n==1;x};puts n;def f;E.new.max_by(2){|x|return 88};end;puts f;puts catch(:done){E.new.max_by{|x|throw :done,99}};begin;E.new.max_by(2){|x|raise 'key'};rescue RuntimeError=>e;puts e.message;end
""", "6f37ac32de2c8a5bdfe28d533fa3dbe4d1d09395d8e007f3556e39d38aef81c7", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["count-ties", """
class V;def initialize(n,id);@n=n;@id=id;end;def n;@n;end;def id;@id;end;end;class E;include Enumerable;def each;i=0;while i<17;yield V.new(i%3,i);i=i+1;end;end;end;puts E.new.max_by{|a|a.n}.id;[1,2,3,4,8].each{|n|r=E.new.max_by(n){|a|a.n};puts 'n',n;r.each{|v|puts v.id}}
""", "c94934ee64db9af2778565bb87a698deb471c23a760e4924ecfa9dc6c6312ccc", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["heap-schedule", """
class E;include Enumerable;def each;i=$len;while i>0;yield i;i=i-1;end;end;end;[0,1,21,37,80,81,140,200].each{|n|$len=n;calls=0;r=E.new.max_by(20){|x|calls=calls+1;x};puts n,calls,r.length,r[0],r[19]}
""", "2f90b49b2a380e98e3933e435f093e5c334bbc7e98423332a368f6cb7026c667", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["protocol", """
class Private18;include Enumerable;def each;puts 'private';yield 4;yield 1;end;private :each;def size;puts 'size';10;end;private :size;end
class Deferred18;def to_int;puts 'convert';2;end;end
e=Private18.new.max_by(Deferred18.new);puts 'deferred';puts e.size;puts e.each{|x|x}
e=Private18.new.max_by(**{});puts e.size;puts e.each{|x|x}
e=Private18.new.max_by(nil);puts e.each{|x|x}
class MM18;include Enumerable;def method_missing(name);puts name;yield 8;yield 3;end;end
puts MM18.new.max_by(2){|x|x}
class Current18;include Enumerable;def each;yield 8;yield 4;end;end
e=Current18.new.max_by
class Current18;def each;yield 7;yield -3;end;end
puts e.each{|x|x}
class Cmp18;def initialize(v);@v=v;end;def v;@v;end;def <=>(o);puts @v;puts o.v;@v<=>o.v;end;private :<=>;end
puts [3,1,2].max_by{|x|Cmp18.new(x)}
puts [3,1,2].max_by(2){|x|Cmp18.new(x)}
class Ignore18;include Enumerable;def each;yield 3;yield 1;end;def to_a;raise 'to-a';end;end
puts Ignore18.new.max_by{|x|x}
puts({a:3,b:1}.max_by{|a,b|b})
class Array;def each;yield 8;yield -3;end;end
puts [3,2,1].max_by{|x|x}
""", "643b1e8b5127a83be0c62a6f0390cd9e457623043479226f4ed2c0e9e964ee3b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["packing", """
class Pack18;include Enumerable;def each;yield;yield 4;yield 2,8;yield **{};yield a:1;yield({a:2});yield 5,**{};end;end
i=0;r=Pack18.new.max_by{|x|puts x==nil;i+=1;i};puts r==nil
i=0;r=Pack18.new.max_by(8){|x|i+=1;i};puts r.length;puts r[6]==nil;puts r[5];puts r[4];puts r[3]==nil;puts r[2][:a];puts r[1][:a];puts r[0]
class Pos18;include Enumerable;def each;$hash18={a:5};yield $hash18;end;end
r=Pos18.new.max_by{|x|puts x.equal?($hash18);0};puts r.equal?($hash18)
""", "7a7d4b43f61a35ff6a843bb50a59dd1e5616586d547b2e48ccd5508a96fc878b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["errors", """
class Error18;include Enumerable;def each;puts 'source';yield 4;yield 2;raise 'source-error';end;end
begin;Error18.new.max_by{|x|puts x;x};rescue RuntimeError=>e;puts e.message;end
begin;Error18.new.max_by(2){|x|puts x;x};rescue RuntimeError=>e;puts e.message;end
puts Error18.new.max_by(0){|x|raise 'key'}.length
puts [4,2,8].max_by{|x|break 23}
puts [4,2,8].max_by(2){|x|break 24}
class Key18;def <=>(o);nil;end;end
begin;[2,1].max_by{|x|Key18.new};rescue ArgumentError;puts 'comparison-error';end
class Sign18;def >(x);puts 'gt';false;end;def <(x);puts 'lt';true;end;end
class SignKey18;def <=>(o);Sign18.new;end;end
puts [2,1].max_by{|x|SignKey18.new}
""", "b5dc1b830c0159c12513bd55ce635ea44ac8d038ae46c0bc666f07c16bdbcbe1", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["live", """
class Live18;include Enumerable;def each;$cb18=->(v){yield v};yield 4;yield 2;yield 3;end;end
once=false
r=Live18.new.max_by{|x|puts 'key';puts x;if !once;once=true;puts $cb18.call(-1);end;x};puts r
puts $cb18.call(-2);puts r
once=false
r=Live18.new.max_by(2){|x|puts 'key-count';puts x;if !once;once=true;puts $cb18.call(-1);end;x};puts r
""", "d372cc4af42a25bb6b35e24ed038a23b96796f0a88c5449bc6be0e6df4ff2d8b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["normalized-argc", """
class Raw18;include Enumerable;def each;yield;yield **{};yield 3,30;yield 2,20;yield 1,10;end;end
puts Raw18.new.max_by{|x|puts x.nil?;0}==nil
""", "d4c9e95a1abb242c9b8d9debfa63cacb6b501819fb36e17dd86ed7283aca9ab2", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["trace", """
class KeyTrace18;def initialize(id,k);@id=id;@k=k;end;def id;@id;end;def k;@k;end;def <=>(o);puts 'cmp';puts @id;puts o.id;@k<=>o.k;end;end
class Trace18;include Enumerable;def each;i=0;while i<35;yield i;i+=1;end;end;end
r=Trace18.new.max_by(2){|x|puts 'key';puts x;KeyTrace18.new(x,x%7)};puts 'result';puts r
puts [8,3,6,1,9,2,4,0,7,5].max_by(3){|x|KeyTrace18.new(x,x%3)}
""", "e08d93592fc97370fb784bbd7d3247f7825f63e3f884b80005043ee3095cd46b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["replay", """
class Replay18;include Enumerable;def each;yield 8;yield 3;end;def size;puts 'size';10;end;private :size;end
$arg18=Object.new;e=Replay18.new.max_by($arg18);puts e.size
class Replay18;def max_by(x);puts x.equal?($arg18);yield 77;end;end
puts e.each{|x|x}
class KwReplay18;include Enumerable;def each;yield 8;end;end
$kw18={a:5};e=KwReplay18.new.max_by(**$kw18)
class KwReplay18;def max_by(a:);puts a;yield 99;end;end
puts e.each{|x|x}
class EmptyReplay18;include Enumerable;def each;yield 3;end;end
e=EmptyReplay18.new.max_by(**{})
class EmptyReplay18;def max_by;yield 88;end;end
puts e.each{|x|x}
""", "a74e899a17794ac5455452532efb45cd94d7ea0cd550711513c12167b8c62d00", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["retained", """
class Retained18;include Enumerable;def each;$ret18=->(v){yield v};yield 4;yield 2;yield 3;end;end
class RetKey18;def initialize(v);@v=v;end;def v;@v;end;def <=>(other);if !$once18;$once18=true;puts $ret18.call(-1);end;puts @v;puts other.v;@v<=>other.v;end;end
$once18=false
r=Retained18.new.max_by(10){|x|puts 'key';puts x;RetKey18.new(x)}
puts 'result';puts r
""", "f849a99eac93a3434a79477fc48f642e5a37f227bc072edc15922032a9d15115", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["memo", """
class Memo18;include Enumerable;def each;$memo18=->(v){yield v};yield 4;yield 2;yield 3;end;end
once=false
r=Memo18.new.max_by{|x|puts 'key';puts x;if x==2 && !once;once=true;puts $memo18.call(-1);end;x};puts r
class Tuple18;include Enumerable;def each;yield 7,8;end;end
r=Tuple18.new.max_by{|x|$tuple18=x;x[0]=9;0};puts r.equal?($tuple18);puts r
class MemoKey18;def initialize(v);@v=v;end;def v;@v;end;def <=>(other);if !$memo_once18;$memo_once18=true;puts $memo18.call(-1);end;@v<=>other.v;end;end
$memo_once18=false
r=Memo18.new.max_by{|x|MemoKey18.new(x)};puts r
""", "412be4dc74581ebe2400ed3022b889cf064689f825beb28f2638d571dd544f52", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["core", """
class Core19
include Enumerable
def each;puts 'each';yield 5;yield 2;yield 2;yield 9;yield -1;end
end
puts Core19.new.max_by{|x|x}
puts Core19.new.max_by(nil){|x|x}
puts Core19.new.max_by(3){|x|puts x;0-x}
puts Core19.new.max_by(0){|x|raise 'key'}.length
puts Core19.new.max_by(20){|x|x}
class Empty19;include Enumerable;def each;end;end
puts Empty19.new.max_by{|x|x}==nil
puts Empty19.new.max_by(2){|x|x}.length
class Count19;def to_int;puts 'int';2;end;private :to_int;end
puts Core19.new.max_by(Count19.new){|x|x}
begin;Core19.new.max_by(-1){|x|x};rescue ArgumentError=>e;puts e.message;end
begin;Core19.new.max_by(1152921504606846976){|x|x};rescue ArgumentError=>e;puts e.message;end
begin;Core19.new.max_by(1,2);rescue ArgumentError=>e;puts e.message;end
puts [3,2,1].max_by{|x|x}
puts [3,2,1].max_by(2){|x|x}
""", "7573969055643ce96be2b57306c01cb6ff44549f8fd839253934024fdc66fe19", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["bounds", """
class Bounds19;include Enumerable;def each;raise 'each-unexpected';end;end
begin;Bounds19.new.max_by(144115188075855872){|x|x};rescue ArgumentError=>e;puts e.message;end
begin;Bounds19.new.max_by(1152921504606846976){|x|x};rescue ArgumentError=>e;puts e.message;end
class InvalidCount19;def to_int;puts 'int';nil;end;end
begin;Bounds19.new.max_by(InvalidCount19.new){|x|x};rescue TypeError;puts 'type-error';end
class RaisingCount19;def to_int;puts 'int';raise 'conversion-error';end;end
begin;Bounds19.new.max_by(RaisingCount19.new){|x|x};rescue RuntimeError=>e;puts e.message;end
""", "610492ff3788b7e143ecfd1ed88db37c7ee8702e22b220a3998a36b36d7f49d6", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["nan", """
nan=0.0/0.0
puts [nan].max_by{|x|x}.equal?(nan)
puts [nan].max_by(2){|x|x}[0].equal?(nan)
begin;[1.0,nan].max_by{|x|x};rescue ArgumentError;puts 'scalar-nan';end
begin;[1.0,nan].max_by(2){|x|x};rescue ArgumentError;puts 'count-nan';end
puts [3,3,3].max_by{|x|x}

""", "4322fd90fbe6e4975ebfc92bdb5b2d428d0fb2f326c76e4d1c607419af0be3af", json,optimize,exits];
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
   Run($"$len={length};$r=E.new.max_by({n}){{|x|0-x}};$base=Array;$rc=$r.class");var g=Globals(r);var a=Ref(g["$r"]!);
   Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));Assert.Equal(slot,Field(a,"nativeEmbedCapacity"));Assert.Equal((int)capacity,Field(a,"nativeCapacity"));Assert.Equal(Math.Min(length,n),a.GetType().GetProperty("Count")!.GetValue(a));
   Run("$r<<999");if(raw==capacity)capacity=raw+1+Math.Max(capacity/2,16);Assert.Equal((int)capacity,Field(a,"nativeCapacity"));
  }
  Run("class M;include Enumerable;def each;yield 1,2,3,4;yield 1,2,3,4;end;end;$r=M.new.max_by(8){|x|0};$a=$r[0];$b=$r[1]");var first=Ref(Globals(r)["$a"]!);var second=Ref(Globals(r)["$b"]!);Assert.NotSame(first,second);
  foreach(var a in new[]{first,second}){Assert.Equal(8,Field(a,"nativeEmbedCapacity"));Assert.Equal(8,Field(a,"nativeCapacity"));}
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedDispatchUsesCurrentPrivateEach(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;yield 3;yield 1;end;private :each;end;$e=E.new");using var query=r.PrepareBytecode("puts $e.max_by{|x|x};puts $e.max_by(1){|x|x}",useJson:json);
  query.Execute();Run("class E;def each;yield 8;yield 4;end;private :each;end");query.Execute();Assert.Equal("3\n3\n8\n8\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void GenericFrozenBorrowedSubclassSourceRemainsUntouched(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var code=r.PrepareBytecode(s,useJson:json);code.Execute();}
  Run("class S<Array;end;$sub=S;$seed=[3,1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end");var g=Globals(r);var seed=Ref(g["$seed"]!);var type=seed.GetType();var buffer=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var borrowed=(Array)buffer.GetValue(seed)!;var before=borrowed.Cast<object>().ToArray();
  var source=type.GetConstructors(BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public).Single().Invoke([Ref(g["$sub"]!),borrowed]);type.GetProperty("Count")!.SetValue(source,2);type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(source,true);var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(f=>(f,f.GetValue(source))).ToArray();g["$a"]=g["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[source]);
  Run("$scalar=Wrapper.new.max_by{|x|x};$r=Wrapper.new.max_by(8){|x|x};$base=Array;$rc=$r.class;raise 'value' if $scalar!=3 || $r!=[3,1];$r<<9");Assert.NotSame(source,Ref(g["$r"]!));Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));foreach(var(f,old)in fields)Assert.Equal(old,f.GetValue(source));Assert.Equal(before,borrowed.Cast<object>().ToArray());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
