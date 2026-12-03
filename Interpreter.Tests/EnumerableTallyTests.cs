using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableTallyTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each;yield;yield nil;yield false;yield 0;yield 0;yield :k;91;end;end;r=E.new.tally{raise 'ignored'};puts r.class,r.length,r[nil],r[false],r[0],r[:k],r.keys,r.default.nil?,r.default_proc.nil?;class Empty;include Enumerable;def each;false;end;end;r=Empty.new.tally;puts r.class,r.length;begin;E.new.tally(1,2);rescue ArgumentError=>e;puts e.message;end;puts [1,2,1].tally.values
""", "86d8f965e868c5e9113e2e55ad96a650ff470d34b6333c1c3d186d060c38e3fd", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["conversion", """
class E;include Enumerable;def each;puts 'each';yield 1;end;end;class V;def to_hash;puts 'private convert';$h;end;private :to_hash;end;$h={1=>9};puts E.new.tally(V.new).equal?($h),$h[1];class V;def to_hash;nil;end;end;begin;E.new.tally(V.new);rescue TypeError=>e;puts e.message;end;class V;def to_hash;false;end;end;begin;E.new.tally(V.new);rescue TypeError=>e;puts e.message;end;class N;end;begin;E.new.tally(N.new);rescue TypeError=>e;puts e.message;end;begin;E.new.tally(nil);rescue TypeError=>e;puts e.message;end;class <<$h;def to_hash;raise 'bad conversion';end;end;puts E.new.tally($h).equal?($h),$h[1]
""", "b31f74ed4bb093dfbdefc9c0316cea5de4c3f1cba58688aeeee696845998e917", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["conversion-hooks", """
class E;include Enumerable;def each;puts 'each';yield 1;end;end;$h={};class V;def to_hash;puts 'conversion';$h;end;def respond_to?(n,p);puts n,p;false;end;end;begin;E.new.tally(V.new);rescue TypeError=>e;puts e.message;end;class V;def respond_to?(n);puts n;true;end;end;puts E.new.tally(V.new).equal?($h);class M;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;$h;end;private :method_missing;end;puts E.new.tally(M.new).equal?($h);class No;def respond_to_missing?(n,p);puts n,p;false;end;private :respond_to_missing?;def method_missing(n,*args);raise 'bad missing';end;end;begin;E.new.tally(No.new);rescue TypeError=>e;puts e.message;end
""", "d29e9a58343ccc82d3a41367bd8175612e6ce62b905c1ae106b4b680a7f46c6b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["reached-errors", """
h={1=>4,2=>false,3=>nil};class E;include Enumerable;def each;begin;yield 1;yield 2;yield 3;ensure;puts 'ensure';end;end;end;begin;E.new.tally(h);rescue TypeError=>e;puts e.message;end;puts h.values;puts [].tally(h).equal?(h);class I;def to_int;raise 'no coercion';end;def +(v);raise 'no plus';end;end;h={1=>I.new};begin;[1].tally(h);rescue TypeError=>e;puts e.message;end;h={1=>4611686018427387902};puts [1].tally(h)[1];begin;[1].tally(h);rescue TypeError=>e;puts e.message;end;h={1=>4611686018427387904};puts [1,1].tally(h)[1];h={1=>-999999999999999999999999};puts [1].tally(h)[1]
""", "1ef96162610d4d1a975484cc682bca4d2ef1371fce987f0523bb91cdbdf7bb15", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["defaults", """
h={};h.default=90;puts [1,1,2].tally(h).equal?(h),h.values,h.default;h={};h.default_proc=->(r,k){raise 'default'};puts [1,1].tally(h)[1],h.default_proc.class;class <<h;def [](k);raise 'read';end;def []=(k,v);raise 'write';end;def default(k);raise 'default override';end;end;puts [1,2].tally(h).values;class Integer;def +(x);raise 'user plus';end;end;puts [1,1].tally({1=>3})[1]
""", "a25844f505eb2e3258d68a59829635eace1692860ca4b399c3611e3f110cd839", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end;class W<E;def tally;puts 'wrapper';super;end;end;puts W.new.tally[5];class M;include Enumerable;def method_missing(n,*args);puts n,args.length;yield 7;if false;super;end;end;private :method_missing;end;puts M.new.tally[7];a=[1,2];class <<a;def each;yield 99;end;end;puts a.tally[99];class Missing;include Enumerable;end;begin;Missing.new.tally;rescue NoMethodError=>e;puts e.class;end
""", "6e4cf466405a464c506ccb53f2c0053e332d631af4699c77acaf5beed6dec693", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["retained", """
class E;include Enumerable;def each;$late=->(x){yield x};puts(yield 1).nil?;99;end;end;h={1=>2};r=E.new.tally(h);puts r.equal?(h),h[1];h[1]=7;puts $late.call(1).nil?,h[1];h.clear;h.default=99;puts $late.call(3).nil?,h[3],h.default;h[3]=false;begin;$late.call(3);rescue TypeError=>e;puts e.message;end;h[3]=10;puts $late.call(3).nil?,h[3];class N;include Enumerable;def each;begin;yield 1;rescue TypeError;puts 'rescued';yield 2;ensure;yield 3;end;end;end;h={1=>false};puts N.new.tally(h).values
""", "d10639c4fc28abb8f973df7ca7bb16af3d9d78123fa8d5a66dbbecc3578aaf01", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["string-identity", """
s='abc';h=[s,s].tally;puts h.keys[0].equal?(s),h['abc'];s.replace('def');puts h.keys,h['abc'].nil?,h['def'].nil?;a='x';b='x';h={};h.compare_by_identity;h.default=9;puts [a,b,a].tally(h).equal?(h),h.compare_by_identity?,h.length,h[a],h[b],h.default;h={};i=0;while i<12;h[i]=1;i=i+1;end;puts [0,11,12].tally(h).keys,h.values
""", "3858e862ae3aa2ba2539595c6f3027a82c01ae6fcfe95fda597a90dab47af037", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;throw :done,17;ensure;puts 'ensure';end;end;end;h={};puts catch(:done){E.new.tally(h);99};puts h[1];class R;include Enumerable;def each;begin;yield 2;ensure;return 77;end;end;end;puts R.new.tally[2];class Bad;include Enumerable;def each;yield 3;raise 'failure';end;end;h={};begin;Bad.new.tally(h);rescue RuntimeError=>e;puts e.message;end;puts h[3]
""", "4dd77654cbac31296be1824351181d76147b568c594ed82f6efbbdc09f4d04df", json,optimize,exits];

  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["fixnum-iteration", """
h={1=>-1};begin;[1].tally(h);rescue TypeError=>e;puts e.message;end;puts h[1];h={1=>-4611686018427387904};begin;[1].tally(h);rescue TypeError=>e;puts e.message;end;h={1=>-4611686018427387905};puts [1].tally(h)[1];h={1=>1};h.each{|k,v|[2].tally(h)};puts h.keys,h.values;h={};i=0;while i<8;h[i]=1;i=i+1;end;begin;h.each{|k,v|[8].tally(h)};rescue RuntimeError=>e;puts e.message;end;puts h.length,h[8];h={};i=0;while i<9;h[i]=1;i=i+1;end;h.each{|k,v|[9].tally(h)};puts h.length,h[9]
""", "9c429f0dfb2bf1d5b08cbda2bdc3d44ce1476b3fcf2f8f24ba849f7441387389", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["negative-normalization", """
h={1=>-4611686018427387905};puts [1].tally(h)[1];begin;[1].tally(h);rescue TypeError=>e;puts e.message;end;puts h[1];h={1=>false};class R;include Enumerable;def each;yield 1;end;end;begin;R.new.tally(h);rescue TypeError=>e;puts e.message;end
""", "2f8421214a7fc6d5a06d184392c488cca41ba350377679d408e95b8f99a5a813", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["error-names", """
[nil,true,false,:a,'a',1.5,[],{}].each{|v|h={1=>v};begin;[1].tally(h);rescue TypeError=>e;puts e.message;end};h={2=>nil};puts [].tally(h).equal?(h);begin;[2].tally(h);rescue TypeError=>e;puts e.message;end
""", "c08ca01d80fd61a4e84cd65de3b9981f7d0d02c30009d38ddbba5d50386e8acb", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["yielded-keyword-arguments", """
def accept(positional = :missing, k: :missing)
  puts positional.class, k
end

$positional = {p: 7}
$keywords = {k: 'value'}
$solo = 'solo'

class Entries
  include Enumerable
  def each
    $later = ->(empty) do
      if empty
        yield **{}
      else
        yield $positional
      end
    end
    puts (yield **$keywords).nil?
    puts (yield **{}).nil?
    yield $positional
    yield $solo, **{}
    yield :pair, **$keywords
  end
  private :each
end

target = {nil => 4, $positional => 5, $solo => 6}
result = Entries.new.tally(target)
puts result.equal?(target), result.size
puts result[nil], result[$positional], result[$solo], result.keys[1].equal?($positional)
copied = result.keys[3]
accept(copied)
puts copied.equal?($keywords), copied[:k].equal?($keywords[:k]), result[copied]
pair = result.keys[-1]
puts pair.class, pair.size, pair[0]
accept(pair[1])
puts pair[1].equal?(copied), result[pair]

target[nil] = 9
target[$positional] = 12
puts $later.call(true).nil?, $later.call(false).nil?, target[nil], target[$positional]
""", "f1e5d697b5755e83857d81c04d39fd7fd5a7c9f607a1954b598ac35ba9261836", json,optimize,exits];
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
 public void InitialFrozenGuardFollowsConversionAndRetainedWritesBypassIt(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class E;include Enumerable;def each;puts 'each';yield 1;end;end;$h={};class V;def to_hash;puts 'convert';$h;end;private :to_hash;end");
  var g=Globals(r);var h=Ref(g["$h"]!);h.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(h,true);
  Run("begin;E.new.tally($h);rescue FrozenError=>e;puts e.class;end;begin;E.new.tally(V.new);rescue FrozenError=>e;puts e.class;end;class R;include Enumerable;def each;$late=->(x){yield x};yield 1;end;end;$r=R.new.tally");
  h=Ref(g["$r"]!);h.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(h,true);
  Run("puts $late.call(1).nil?,$late.call(2).nil?,$r.values");
  Assert.Equal("FrozenError\nconvert\nFrozenError\ntrue\ntrue\n2\n1\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void FrozenGroupingHashAllowsExistingArrayAndRejectsWriteAfterKeyAndDefault(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class G;include Enumerable;def each;$late=->(x){yield x};end;end;$r=G.new.group_by{|x|puts 'key';:k};$r[:k]=[];$a=$r[:k]");
  var g=Globals(r);var h=Ref(g["$r"]!);var frozen=h.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!;frozen.SetValue(h,true);
  Run("puts $late.call(3).nil?,$a");frozen.SetValue(h,false);
  Run("$r[:k]=false");frozen.SetValue(h,true);
  Run("begin;$late.call(4);rescue FrozenError=>e;puts e.class;end;puts $r[:k]==false");frozen.SetValue(h,false);
  Run("$r.clear;$r.default_proc=->(h,k){puts 'default';[8]}");frozen.SetValue(h,true);
  Run("puts $late.call(5).nil?,$r.length");frozen.SetValue(h,false);
  Run("$r.default_proc=->(h,k){puts 'default';false}");frozen.SetValue(h,true);
  Run("begin;$late.call(6);rescue FrozenError=>e;puts e.class;end;puts $r.length");
  Assert.Equal("key\ntrue\n3\nkey\nFrozenError\ntrue\nkey\ndefault\ntrue\n0\nkey\ndefault\nFrozenError\n0\n",output.ToString());
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void PackedKeyRetainsNativeStorageAndExistingTupleEqualityBoundary(bool json)
 {
  var r=new RubyInterpreter(TextWriter.Null);using var c=r.PrepareBytecode("class E;include Enumerable;def each;yield 1,2,3,4;yield 1,2,3,4;end;end;$r=E.new.tally;$keys=$r.keys;$key=$keys[0];$base=Array;$kc=$key.class",useJson:json);c.Execute();var g=Globals(r);var key=Ref(g["$key"]!);Assert.Equal(8,Field(key,"nativeEmbedCapacity"));Assert.Equal(8,Field(key,"nativeCapacity"));Assert.Same(Ref(g["$base"]!),Ref(g["$kc"]!));Assert.Equal(4,key.GetType().GetProperty("Count")!.GetValue(key));
  // Old Hash Array keys use identity, so equal packed tuples remain two keys.
  var hash=Ref(g["$r"]!);Assert.Equal(2,hash.GetType().GetProperty("Count")!.GetValue(hash));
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
        Run("$r=Wrapper.new.tally;$base=Hash;$result_class=$r.class;$count=$r[3]");
        Assert.NotSame(source, Ref(globals["$r"]!));
        Assert.Same(Ref(globals["$base"]!), Ref(globals["$result_class"]!));
        Assert.Equal(2, Ref(globals["$r"]!).GetType().GetProperty("Count")!.GetValue(Ref(globals["$r"]!)));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(source));
        Assert.Equal(before, borrowed.Cast<object>().ToArray());
    }

 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
