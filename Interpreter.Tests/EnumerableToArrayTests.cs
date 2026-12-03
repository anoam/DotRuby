using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableToArrayTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each(*args);puts args.length,args;puts(yield).nil?;puts(yield nil).nil?;puts(yield false).nil?;puts(yield 1,2).nil?;puts(yield $a).nil?;91;end;end;$a=[3,4];r=E.new.to_a(7,8){raise 'ignored'};puts r.class,r.length,r[0].nil?,r[1].nil?,r[2]==false,r[3]==[1,2],r[4].equal?($a);r=E.new.entries(9);puts r.length;class Z;include Enumerable;def each;false;end;end;puts Z.new.to_a.class,Z.new.entries.length
""", "fc576f28872b66fae589933a23fecb639faa19a712c2479f515e95fc247e8b07", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["ownership", """
class E;include Enumerable;def each(x);puts 'private',x;yield 5;end;private :each;def to_a;raise 'override';end;end;class W<E;def entries(x);puts 'wrapper';super;end;end;puts W.new.entries(9);class M;include Enumerable;def method_missing(n,*args,**kw);puts n,args.length,args,kw.length,kw[:k];yield 7;end;private :method_missing;end;puts M.new.to_a(11,k:12);class E;def each(x);yield 6;end;private :each;end;puts W.new.entries(10);a=[1,2];class <<a;def each;yield 99;end;end;puts a.entries;puts a.to_a.equal?(a);puts({1=>2}.entries)
""", "48a9dca429661ee6c3893cbc61f82e233d7f4d002029ec0435aedc6d29b7140a", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["retained", """
class E;include Enumerable;def each;$late=->(x){yield x};puts(yield 1).nil?;99;end;end;r=E.new.entries;puts r.length,r[0];puts $late.call(2).nil?;puts r.length,r[1];r.clear;puts $late.call(3).nil?;puts r;class Z;include Enumerable;def each;$z=->(){yield};end;end;r=Z.new.to_a;puts r.length,$z.call.nil?,r.length,r[0].nil?;class Multi;include Enumerable;def each;$m=->(){yield 1,2};end;end;r=Multi.new.entries;$m.call;$m.call;puts r.length,r[0]==r[1],!r[0].equal?(r[1])
""", "2b506e73bd6dd65a020baafd840bfd1755b2db4207a1c520ac07115f88c57dbe", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;throw :done,17;ensure;puts 'ensure';end;end;end;puts catch(:done){E.new.to_a;99};class R;include Enumerable;def each;begin;yield 2;ensure;return 77;end;end;end;puts R.new.entries;class Bad;include Enumerable;def each;$late=->(x){yield x};yield 3;raise 'failure';end;end;begin;Bad.new.to_a;rescue RuntimeError=>e;puts e.message;end;puts $late.call(4).nil?
""", "900c888e9b2219432c9fd763d9e7155ada6ad71536c27e5d7193f53b3841e0d9", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["keywords", """
class E;include Enumerable;def each(*args,k: :none,**kw);puts args.length,args,k,kw.length,kw[:z];yield k;end;end;puts E.new.to_a(7,k:8,z:9);puts E.new.entries({k:10});puts E.new.to_a(**{});class Empty;include Enumerable;def each;puts 'empty';yield;end;end;puts Empty.new.to_a(**{}).length;class Reject;include Enumerable;def each(**nil);puts 'body';end;end;begin;Reject.new.entries(k:1);rescue ArgumentError=>e;puts e.message;end
""", "0baa5828d13496e9ae45dd85bb79ec3e39b616c4a6ca3a1552282d171e17fc00", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["keyword-copy", """
class E;include Enumerable;def each(h);puts h.equal?($h),h[:payload].equal?($payload),h.default,h.compare_by_identity?;h[:k]=88;h[:payload]<<3;$saved=h;yield 1;end;end;$payload=[1,2];$h={k:7,payload:$payload};$h.default=44;$h.compare_by_identity;puts E.new.to_a(**$h);puts $h[:k],$h[:payload].length,$saved[:k];puts E.new.entries($h);puts $h[:k];class Rest;include Enumerable;def each(*args);puts args.length,args[0].equal?($h);yield;end;end;Rest.new.to_a(**$h);Rest.new.entries($h)
""", "9d08cb863eecd9d43c5da7092ccdd68fc4c0f03d586b2bc0e086c075e0989069", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["keyword-consumption", """
def positional(a=:missing,k: :none);puts a.equal?($h),k;31;end;class E;include Enumerable;def each(k:,fallback: positional($h));puts k,fallback;positional($h);yield k;end;end;$h={k:7};puts E.new.to_a(**$h);positional($h);class N;include Enumerable;def each(k:);puts k;yield;E.new.entries(k:9);positional($h);end;end;N.new.entries(k:8);class Bad;include Enumerable;def each(k:,fallback: positional($h));raise 'bad';end;end;begin;Bad.new.to_a(k:1);rescue RuntimeError=>e;puts e.message;end;positional($h);puts E.new.entries(k:11)
""", "3445bcdd873f32daf34b5eb7e28f3f01f1d8a7ba3601114bb1f5c6e8d785ae63", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["keyword-missing", """
def positional(a=:missing,k: :none);puts a.equal?($h),k;end;class M;include Enumerable;def method_missing(n,*args,**kw);puts n,args.length,kw.length,kw[:k];positional($h);yield kw[:k];end;private :method_missing;end;$h={k:7};puts M.new.entries(**$h);positional($h);puts M.new.to_a($h)
""", "6c2eb2806465a2c9afc54fb8155533f2fa5966e5780b6f1f5f6763355086494c", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-keywords", """
def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;yield k:7;end;end;r=E.new.entries;f(r[0]);puts r.length;class Empty;include Enumerable;def each;yield **{};end;end;r=Empty.new.to_a;puts r.length,r[0].nil?,r[0].class
""", "8b126fd6259326f823c0037560efb78bc7a7f8cab95f58d3bf81ad19b2368fb9", json,optimize,exits];

  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-keyword-packing", """
def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;yield;yield **{};yield 1,**{};yield({});yield 1,{};yield 1,k:7;yield 1,2,k:8;end;end;r=E.new.entries;puts r.length,r[0].nil?,r[1].nil?,r[2],r[3].class,r[3].length,r[4].length,r[4][1].class,r[4][1].length,r[5].length,r[6].length;f(r[5][1]);f(r[6][2]);f(r[3])
""", "db2dc7ef5395113d17295f953f002f20c2674b37c8bacdfe40a5fa7cc9752e45", json,optimize,exits];

  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-keyword-identity", """
class Hash;def tag;@tag;end;def tag=(v);@tag=v;end;end;def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;yield **$h;yield $h;yield 1,**$h;yield 2,$h;end;end;$payload=[1,2];$h={k:7,payload:$payload};$h.default=44;$h.compare_by_identity;$h.tag=9;r=E.new.entries;puts r[0].equal?($h),r[1].equal?($h),r[2][1].equal?($h),r[3][1].equal?($h);puts r[0][:payload].equal?($payload),r[0].default,r[0].compare_by_identity?,r[0].tag;r[0][:payload]<<3;puts $payload.length;f(r[0]);f(r[1]);f(r[2][1]);f(r[3][1]);class Z;include Enumerable;def each;yield **$empty;yield $empty;end;end;$empty={};z=Z.new.to_a;puts z[0].nil?,z[1].equal?($empty)
""", "c60b051192009007fdd8112bfc9c0ea52c4884a7f475ac91f0483050149d538d", json,optimize,exits];

  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yield-keyword-retained", """
def f(a=:none,k: :none);puts a.class,k;end;class E;include Enumerable;def each;$late=->(){yield k:7};$empty=->(){yield **{}};$multi=->(){yield 1,k:8};end;end;r=E.new.entries;puts $late.call.nil?,$empty.call.nil?,$multi.call.nil?;puts r.length,r[1].nil?,r[2].length;f(r[0]);f(r[2][1]);r.clear;$late.call;f(r[0]);class N;include Enumerable;def each;yield k:9;E.new.to_a;yield **{};end;end;r=N.new.entries;f(r[0]);puts r[1].nil?
""", "42f3f8c623b435f8b82a60fd9dacfc66a568220fa5e4a8c46d6b1ac65ddaefae", json,optimize,exits];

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
 public void RetainedCallbackUsesLiveSameResultAndChecksFrozen(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string source){using var code=r.PrepareBytecode(source,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;$late=->(x){yield x};yield 1;end;end;$r=E.new.to_a;$r.clear;puts $late.call(2).nil?,$r.length");
  var result=Ref(Globals(r)["$r"]!);result.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(result,true);
  Run("begin;$late.call(3);rescue FrozenError=>e;puts e.class;end;puts $r.length,$r[0]");
  Assert.Equal("true\n1\nFrozenError\n1\n2\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void DefaultResultGrowthAndFreshPackedTuplesHaveNativeStorage(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class E;include Enumerable;def each;i=0;while i<$n;yield 1;i=i+1;end;$late=->(x){yield x};end;end");
  var g=Globals(r);int Capacity(int n){var c=3;while(c<n)c+=1+Math.Max(c/2,16);return c;}
  foreach(var n in new[]{0,1,3,4,19,20,36,37,78,79,129})
  {
   Run($"$n={n};$r=E.new.entries;$base=Array;$rc=$r.class");var a=Ref(g["$r"]!);
   Assert.Same(Ref(g["$base"]!),Ref(g["$rc"]!));Assert.Equal(3,Field(a,"nativeEmbedCapacity"));Assert.Equal(Capacity(n),Field(a,"nativeCapacity"));Assert.Equal(n,a.GetType().GetProperty("Count")!.GetValue(a));
   Run("$late.call(2)");Assert.Same(a,Ref(g["$r"]!));Assert.Equal(Capacity(n+1),Field(a,"nativeCapacity"));Assert.Equal(n+1,a.GetType().GetProperty("Count")!.GetValue(a));
  }
  Run("class M;include Enumerable;def each;yield 1,2,3,4;yield 1,2,3,4;end;end;$r=M.new.to_a;$a=$r[0];$b=$r[1];$ac=$a.class;$bc=$b.class");
  var first=Ref(g["$a"]!);var second=Ref(g["$b"]!);Assert.NotSame(first,second);
  foreach(var a in new[]{first,second}){Assert.Equal(8,Field(a,"nativeEmbedCapacity"));Assert.Equal(8,Field(a,"nativeCapacity"));Assert.Equal(4,a.GetType().GetProperty("Count")!.GetValue(a));}
  Assert.Same(Ref(g["$base"]!),Ref(g["$ac"]!));Assert.Same(Ref(g["$base"]!),Ref(g["$bc"]!));
 }
    [Theory][InlineData(false)][InlineData(true)]
    public void GenericTraversalPreservesFrozenBorrowedSubclassSource(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class S<Array;end;$sub=S;$seed=[3,1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end");
        var globals = Globals(runtime);
        var seed = Ref(globals["$seed"]!);
        var type = seed.GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)buffer.GetValue(seed)!;
        var before = borrowed.Cast<object>().ToArray();
        var source = type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single().Invoke([Ref(globals["$sub"]!), borrowed]);
        type.GetProperty("Count")!.SetValue(source, 2);
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => (f, f.GetValue(source))).ToArray();
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$r=Wrapper.new.entries;$base=Array;$result_class=$r.class;$r<<9");
        Assert.NotSame(source, Ref(globals["$r"]!));
        Assert.Same(Ref(globals["$base"]!), Ref(globals["$result_class"]!));
        Assert.Equal(3, type.GetProperty("Count")!.GetValue(Ref(globals["$r"]!)));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(source));
        Assert.Equal(before, borrowed.Cast<object>().ToArray());
    }


 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void YieldedKeywordFlagsBecomePlainValuesAndFrozenCallbacksRetainTheirPhase(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string source){using var code=r.PrepareBytecode(source,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;yield k:7;yield **{};yield 1,k:8;yield $h;yield 2,$h;$late=->(){yield k:9};$empty=->(){yield **{}};end;end;$h={};$r=E.new.entries;$a=$r[0];$b=$r[2][1];$c=$r[3];$d=$r[4][1];$late.call;$e=$r[5]");
  var g=Globals(r);var h=Ref(g["$h"]!);
  foreach(var name in new[]{"$a","$b","$c","$d","$e"})
  {
   var value=Ref(g[name]!);Assert.Equal(false,value.GetType().GetProperty("IsKeywordArguments")!.GetValue(value));
  }
  Assert.Same(h,Ref(g["$c"]!));Assert.Same(h,Ref(g["$d"]!));
  Run("puts $r[1].nil?,$r.length");
  var result=Ref(g["$r"]!);result.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(result,true);
  Run("begin;$late.call;rescue FrozenError=>e;puts e.class;end;begin;$empty.call;rescue FrozenError=>e;puts e.class;end;puts $r.length");
  Assert.Equal("true\n6\nFrozenError\nFrozenError\n6\n",output.ToString());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
