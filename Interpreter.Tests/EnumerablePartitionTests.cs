using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerablePartitionTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["keyword-yield-and-retained-buckets", """
def partition_argument(value = :missing, k: :missing)
  puts value.class, k
end

class PartitionSource
  include Enumerable

  def each
    $late_partition = ->(choice) { $keep_empty = choice; yield **{} }
    puts (yield **$keywords).nil?
    puts (yield :tuple, **$keywords).nil?
    puts (yield $positional_empty).nil?
  end
end

$child = [:child]
$keywords = { k: $child }
$positional_empty = {}
seen = []
result = PartitionSource.new.partition do |entry|
  if $in_retained_partition
    puts entry.class
    next $keep_empty
  end

  seen << entry
  if entry.class == Array
    partition_argument(entry[1])
    puts entry[1][:k].equal?($child)
    entry << :mutated
    false
  else
    partition_argument(entry)
    true
  end
end

accepted, rejected = result
puts accepted[0].equal?(seen[0]), accepted[0].equal?($keywords), accepted[0][:k].equal?($child)
puts accepted[1].equal?($positional_empty), rejected[0].equal?(seen[1]), rejected[0][2]
result[0] = []
result[1] = []
$in_retained_partition = true
puts $late_partition.call(0).nil?, $late_partition.call(nil).nil?
puts accepted.length, accepted[2].nil?, rejected.length, rejected[1].nil?, result[0].length, result[1].length
""", "52b580598bad15f9788ae821f29effa4deddc12ea0dd22241c7bd99dcdcf1268", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each;yield;yield nil;yield false;yield 0;yield 1,2;yield [3,4];91;end;end
i=0;r=E.new.partition{|x|i=i+1;puts x.class;i==1||i==4||i==5};puts r.class,r.length,r[0].length,r[1].length;puts r[0],r[1];r=E.new.partition{0};puts r[0].length,r[1].length;begin;E.new.partition(1){puts 'bad'};rescue ArgumentError=>e;puts e.message;end;begin;E.new.partition(1);rescue ArgumentError=>e;puts e.message;end;puts({1=>2,3=>4}.partition{|k,v|v==4});puts [5,6].partition{|x|x==6};class Empty;include Enumerable;def each;false;end;end;r=Empty.new.partition{raise 'bad'};puts r[0].equal?(r[1]),r[0].length,r[1].length;r[0]<<7;puts r[0]
""", "fcbfee027543456d13378b35f2d9f3d4a5ca18c9eeb6e8cc3402bcc0e5601599", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["packed-identity", """
class E;include Enumerable;def each;yield 1,2;yield [3,4];yield;end;end;i=0;r=E.new.partition{|x|i=i+1;if i==1;x<<9;$first=x;elsif i==2;x.clear;$second=x;else;puts x.nil?;end;i==1};puts r[0][0].equal?($first),r[1][0].equal?($second),r[1][1].nil?;puts r[0][0],r[1][0].length;class V;def to_ary;puts 'convert';[41,42];end;private :to_ary;end;class P;include Enumerable;def each;yield $value;end;end;$value=V.new;r=P.new.partition{|a,b|puts a,b;false};puts r[1][0].equal?($value)
""", "4563dcc98eea49bfb59e6d9b99c4204fa6013d3dc310ab4223d968602f01368b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end;class W<E;def partition;puts 'wrapper';super;end;end;puts W.new.partition{|x|true};class Missing;include Enumerable;def method_missing(n,*args);puts n,args.length;yield 7;if false;super;end;end;private :method_missing;end;puts Missing.new.partition{|x|true};a=[1,2];class <<a;def each;yield 99;end;end;puts a.partition{|x|true};class MissingEach;include Enumerable;end;begin;MissingEach.new.partition{true};rescue NoMethodError=>e;puts e.class;end
""", "12e2fc5fe23bb69076eed3b12948ea98c7ce3224e0eff9f22dc0a7bea0ef37c6", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;yield 2;ensure;puts 'each ensure';end;end;end
puts(E.new.partition{|x|begin;break 7;ensure;puts 'block ensure';end});def selected_return;E.new.partition{|x|return 11};17;end;puts selected_return;puts catch(:tag){E.new.partition{|x|throw :tag,19};23};puts E.new.partition{|x|next x==2};count=0;puts E.new.partition{|x|count=count+1;redo if count==1;true};puts count;begin;E.new.partition{|x|raise 'block'};rescue RuntimeError=>e;puts e.message;end;class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.partition{|x|true};class Bad;include Enumerable;def each;begin;yield 1;ensure;raise 'ensure';end;end;end;begin;Bad.new.partition{true};rescue RuntimeError=>e;puts e.message;end
""", "b23091c5e33424b293da24329ab55613a87fb101226a7bacb6a187d9035c392f", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["retained", """
class E;include Enumerable;def each;$late=->(x,y){yield x,y};puts(yield 1,2).nil?;99;end;end;i=0;r=E.new.partition{|x|i=i+1;puts x;x<<9;i==1};a=r[0];b=r[1];r[0]=[100];r[1]=[200];puts $late.call(3,4).nil?;puts a,b,r;puts $late.call(5,6).nil?;puts a,b,r;class B;include Enumerable;def each;$late=->(){yield 8};end;end;r=B.new.partition{|x|break 17};puts r.length;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;puts r[0].length,r[1].length
""", "15e74f9b16e2f8407d5cc07fd8e44f60e8e8b808a8fd3881ac04c0d2648dd5c4", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["reentry", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 1;end;end;r=E.new.partition{|x|if x==1;puts $late.call(2).nil?;true;else;false;end};puts r[0],r[1];class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;yield 3;end;end;end;puts N.new.partition{|x|raise 'first' if x==1;x==3};class A;include Enumerable;def each;@a=[1,2];@a.each{|x|yield x};end;def append;@a<<3;end;end;e=A.new;puts e.partition{|x|e.append if x==1;x==3}
""", "bdef43eeee1ed8a42c4e4a1f79d355c93ffcba6e8d14863478cad7f6b2e695fc", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["enumerators", """
class E;include Enumerable;def each;puts 'each';yield 5;end;def size;puts 'size';7;end;private :each;private :size;end;e=E.new;m=e.partition;puts 'created';puts m.class,m.each.equal?(m),m.size;copy=m.each(17);puts copy.size.nil?;class E;def each;puts 'current each';yield 9;end;private :each;def size;puts 'current size';false;end;private :size;end;puts m.size==false;puts m.each{|x|true};class E;def partition;puts 'current partition';yield 13;end;private :partition;end;puts m.each{|x|true};begin;copy.each{true};rescue ArgumentError=>e;puts e.message;end
""", "912da7d555bcf3df9557c68538433fd33d20e6d15381b023d09cc96143226e0b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager each';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.partition;$size=Object.new;puts m.size.equal?($size);class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?;class M;include Enumerable;def each;end;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.partition.size;class N;include Enumerable;def each;end;end;puts N.new.partition.size.nil?;class R;include Enumerable;def each;end;def size;raise 'size failure';end;private :size;end;r=R.new.partition;begin;r.size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["optional-errors", """
class E;include Enumerable;def each;begin;yield $value;ensure;puts 'each ensure';end;end;end;class V;def to_ary;puts 'convert';raise 'conversion failure';end;end;$value=V.new;begin;E.new.partition{|a,b|puts 'bad';true};rescue RuntimeError=>e;puts e.message;end;class V;def to_ary;false;end;end;begin;E.new.partition{|a,b|true};rescue TypeError=>e;puts e.message;end;class N;end;$value=N.new;puts E.new.partition{|a,b|puts a.equal?($value),b.nil?;true}[0].length
""", "5f7cf3d733eb9a6c23cb9d6a68b4fe96a88ff253b310b4695f01313e4b3f7190", json,optimize,exits];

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
 public void RetainedBucketsSurviveReplacedFrozenOuterAndCheckSelectedBucketAfterPredicate(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string source){using var code=r.PrepareBytecode(source,useJson:json);code.Execute();}
  Run("class E;include Enumerable;def each;$late=->(x){yield x};end;end;$calls=0;$answer=true;$r=E.new.partition{|x|$calls=$calls+1;$answer};$a=$r[0];$b=$r[1];$r[0]=[100];$r[1]=[200]");
  var g=Globals(r);void Freeze(string name){var v=Ref(g[name]!);v.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(v,true);}
  Freeze("$r");Run("puts $late.call(7).nil?,$a.length,$b.length,$calls");Freeze("$a");Run("$answer=false;puts $late.call(8).nil?,$a.length,$b.length,$calls;$answer=true;begin;$late.call(9);rescue FrozenError=>e;puts e.class;end;puts $a.length,$b.length,$calls");Freeze("$b");Run("$answer=false;begin;$late.call(10);rescue FrozenError=>e;puts e.class;end;puts $a.length,$b.length,$calls;puts $r");
  Assert.Equal("true\n1\n0\n1\ntrue\n1\n1\n2\nFrozenError\n1\n1\n3\nFrozenError\n1\n1\n4\n100\n200\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void NativePairAndIndependentBucketGrowthStayLive(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class E;include Enumerable;def each;i=0;while i<$n;yield true;i=i+1;end;i=0;while i<$m;yield false;i=i+1;end;$late=->(x){yield x};end;end");
  var g=Globals(r);int Capacity(int n){var c=3;while(c<n)c+=1+Math.Max(c/2,16);return c;}
  foreach(var n in new[]{0,1,3,4,19,20,36,37,78,79,129})
  {
   Run($"$n={n};$m={n+1};$r=E.new.partition{{|x|x}};$a=$r[0];$b=$r[1];$base=Array;$rc=$r.class;$ac=$a.class;$bc=$b.class");
   var outer=Ref(g["$r"]!);var a=Ref(g["$a"]!);var b=Ref(g["$b"]!);Assert.NotSame(a,b);
   foreach(var name in new[]{"$rc","$ac","$bc"})Assert.Same(Ref(g["$base"]!),Ref(g[name]!));
   Assert.Equal(3,Field(outer,"nativeEmbedCapacity"));Assert.Equal(3,Field(outer,"nativeCapacity"));Assert.Equal(2,outer.GetType().GetProperty("Count")!.GetValue(outer));
   foreach(var (v,count) in new[]{(a,n),(b,n+1)}){Assert.Equal(3,Field(v,"nativeEmbedCapacity"));Assert.Equal(Capacity(count),Field(v,"nativeCapacity"));Assert.Equal(count,v.GetType().GetProperty("Count")!.GetValue(v));}
   Run("$r.clear;$late.call(true);$late.call(false)");
   foreach(var (v,count) in new[]{(a,n+1),(b,n+2)}){Assert.Equal(Capacity(count),Field(v,"nativeCapacity"));Assert.Equal(count,v.GetType().GetProperty("Count")!.GetValue(v));}
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void PackedTupleHasNativeArgcStorageAndSameIdentity(bool json)
 {
  var r=new RubyInterpreter(TextWriter.Null);using var c=r.PrepareBytecode("class E;include Enumerable;def each;yield 1,2,3,4;end;end;$r=E.new.partition{|x|$tuple=x;x<<5;true};$entry=$r[0][0]",useJson:json);c.Execute();var g=Globals(r);var tuple=Ref(g["$tuple"]!);Assert.Same(tuple,Ref(g["$entry"]!));Assert.Equal(8,Field(tuple,"nativeEmbedCapacity"));Assert.Equal(8,Field(tuple,"nativeCapacity"));Assert.Equal(5,tuple.GetType().GetProperty("Count")!.GetValue(tuple));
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
        Run("$r=Wrapper.new.partition{|x|true};$base=Array;$result_class=$r.class;$bucket=$r[0];$bucket<<9");
        Assert.NotSame(source, Ref(globals["$r"]!));
        Assert.Same(Ref(globals["$base"]!), Ref(globals["$result_class"]!));
        Assert.Equal(3, type.GetProperty("Count")!.GetValue(Ref(globals["$bucket"]!)));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(source));
        Assert.Equal(before, borrowed.Cast<object>().ToArray());
    }

 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
