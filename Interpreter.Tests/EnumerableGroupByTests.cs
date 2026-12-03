using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableGroupByTests
{
 public static IEnumerable<object[]> Cases()
 {
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["keyword-yield-and-retained-buckets", """
def group_by_argument(value = :missing, k: :missing)
  puts value.class, k
end

class GroupBySource
  include Enumerable

  def each
    $late_group_by = -> { yield **{} }
    puts (yield **$keywords).nil?
    puts (yield :prefix, **$keywords).nil?
  end
end

$child = [:child]
$keywords = { k: $child }
seen = []
late = false
result = GroupBySource.new.group_by do |entry|
  if late
    puts :late_key, entry.nil?
    :late
  elsif entry.class == Array
    group_by_argument(entry[1])
    entry << :mutated
    seen << entry
    :tuple
  else
    group_by_argument(entry)
    seen << entry
    :one
  end
end

puts result[:one][0].equal?(seen[0]), result[:one][0].equal?($keywords), result[:one][0][:k].equal?($child)
puts result[:tuple][0].equal?(seen[1]), result[:tuple][0][2]
bucket = []
result.default_proc = ->(hash, key) { puts hash.equal?(result), key; bucket }
late = true
puts $late_group_by.call.nil?, bucket.length, bucket[0].nil?, result.length
result[:late] = false
puts $late_group_by.call.nil?, result[:late].class, result[:late] == [nil], bucket.length
""", "8007bd1aa97577904f41a3e20e60be540b23f8043580283653017eae4dd4fddd", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["enumerators", """
class E;include Enumerable;def each;puts 'each';yield 5;end;def size;puts 'size';7;end;private :each;private :size;end;e=E.new;m=e.group_by;puts 'created';puts m.class,m.each.equal?(m),m.size;copy=m.each(17);puts copy.size.nil?;class E;def each;puts 'current each';yield 9;end;private :each;def size;puts 'current size';false;end;private :size;end;puts m.size==false;puts m.each{|x|true}.values;class E;def group_by;puts 'current group_by';yield 13;end;private :group_by;end;puts m.each{|x|true};begin;copy.each{true};rescue ArgumentError=>e;puts e.message;end
""", "dc74c424f553123280e8f727b624bcea62a22dcdabbd229e69ddd667d0d0e0bf", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager each';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.group_by;$size=Object.new;puts m.size.equal?($size);class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?;class M;include Enumerable;def each;end;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.group_by.size;class N;include Enumerable;def each;end;end;puts N.new.group_by.size.nil?;class R;include Enumerable;def each;end;def size;raise 'size failure';end;private :size;end;r=R.new.group_by;begin;r.size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["optional-errors", """
class E;include Enumerable;def each;begin;yield $value;ensure;puts 'each ensure';end;end;end;class V;def to_ary;puts 'convert';raise 'conversion failure';end;end;$value=V.new;begin;E.new.group_by{|a,b|puts 'bad';true};rescue RuntimeError=>e;puts e.message;end;class V;def to_ary;false;end;end;begin;E.new.group_by{|a,b|true};rescue TypeError=>e;puts e.message;end;class N;end;$value=N.new;puts E.new.group_by{|a,b|puts a.equal?($value),b.nil?;true}[true].length
""", "5f7cf3d733eb9a6c23cb9d6a68b4fe96a88ff253b310b4695f01313e4b3f7190", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["basic", """
class E;include Enumerable;def each;yield;yield nil;yield false;yield 0;yield 1,2;yield [3,4];91;end;end
i=0;r=E.new.group_by{|x|i=i+1;puts x.class;i==1||i==4||i==5};puts r.class,r.length,r.keys,r[true],r[false];puts r.default.nil?,r.default_proc.nil?;begin;E.new.group_by(1){puts 'bad'};rescue ArgumentError=>e;puts e.message;end;begin;E.new.group_by(1);rescue ArgumentError=>e;puts e.message;end;h={1=>2,3=>4}.group_by{|k,v|v};puts h.keys,h[2],h[4];puts [5,6].group_by{|x|x==6}.values;class Empty;include Enumerable;def each;false;end;end;r=Empty.new.group_by{raise 'bad'};puts r.length;r[7]=8;puts r[7]
""", "df71e79285a248a1f504b70004f3044570e3a6fec0226fb1c873360a9c8d8741", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["packed-identity", """
class E;include Enumerable;def each;yield 1,2;yield [3,4];yield;end;end;i=0;r=E.new.group_by{|x|i=i+1;if i==1;x<<9;$first=x;elsif i==2;x.clear;$second=x;else;puts x.nil?;end;i==1};puts r[true][0].equal?($first),r[false][0].equal?($second),r[false][1].nil?;puts r[true][0],r[false][0].length;class V;def to_ary;puts 'convert';[41,42];end;private :to_ary;end;class P;include Enumerable;def each;yield $value;end;end;$value=V.new;r=P.new.group_by{|a,b|puts a,b;false};puts r[false][0].equal?($value)
""", "4563dcc98eea49bfb59e6d9b99c4204fa6013d3dc310ab4223d968602f01368b", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end;class W<E;def group_by;puts 'wrapper';super;end;end;puts W.new.group_by{|x|true}[true];class Missing;include Enumerable;def method_missing(n,*args);puts n,args.length;yield 7;if false;super;end;end;private :method_missing;end;puts Missing.new.group_by{|x|true}[true];a=[1,2];class <<a;def each;yield 99;end;end;puts a.group_by{|x|true}[true];class MissingEach;include Enumerable;end;begin;MissingEach.new.group_by{true};rescue NoMethodError=>e;puts e.class;end
""", "12e2fc5fe23bb69076eed3b12948ea98c7ce3224e0eff9f22dc0a7bea0ef37c6", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;yield 2;ensure;puts 'each ensure';end;end;end
puts(E.new.group_by{|x|begin;break 7;ensure;puts 'block ensure';end});def selected_return;E.new.group_by{|x|return 11};17;end;puts selected_return;puts catch(:tag){E.new.group_by{|x|throw :tag,19};23};puts E.new.group_by{|x|next x==2}.values;count=0;puts E.new.group_by{|x|count=count+1;redo if count==1;true}.values;puts count;begin;E.new.group_by{|x|raise 'block'};rescue RuntimeError=>e;puts e.message;end;class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.group_by{|x|true}[true];class Bad;include Enumerable;def each;begin;yield 1;ensure;raise 'ensure';end;end;end;begin;Bad.new.group_by{|x|true};rescue RuntimeError=>e;puts e.message;end
""", "96e3bc99cdce0f677de05843b13a58df0ca825475b93280305fc7019ae7a87ce", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["retained-defaults", """
class E;include Enumerable;def each;$late=->(x){yield x};puts(yield 1).nil?;99;end;end;i=0;r=E.new.group_by{|x|i=i+1;puts x;:k};a=r[:k];r[:k]=false;puts $late.call(2).nil?,a,r[:k];r.clear;d=[];r.default=d;puts $late.call(3).nil?,r.length,d;r.default_proc=->(h,k){puts h.equal?(r),k;[90]};puts $late.call(4).nil?,r.length;r.default_proc=->(h,k){h[k]=[100]};puts $late.call(5).nil?,r[:k];class <<r;def [](key);raise 'override read';end;def []=(key,value);raise 'override write';end;def default(key);puts 'current default',key;false;end;end;r.clear;puts $late.call(6).nil?;puts r.values,i
""", "b7cad18cfec016e463c089d8adfeca981de7b466a0c47f4607a3cabe8177f8b7", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["reentry", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 1;end;end;r=E.new.group_by{|x|if x==1;puts $late.call(2).nil?;end;:k};puts r[:k];class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;yield 3;end;end;end;puts N.new.group_by{|x|raise 'first' if x==1;x==3}.values;class A;include Enumerable;def each;@a=[1,2];@a.each{|x|yield x};end;def append;@a<<3;end;end;e=A.new;puts e.group_by{|x|e.append if x==1;x==3}.values
""", "a6e6dd5e9dfaaba70b8a0656d683170fcb75e7ad33479ee23ca360ea0d5fe105", json,optimize,exits];
  foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true})
   yield return ["string-keys", """
class E;include Enumerable;def each;$late=->(x){yield x};yield 1;end;end;$key='abc';r=E.new.group_by{|x|$key};saved=r.keys[0];puts saved.equal?($key),saved;$key.replace('def');puts r['abc'];puts $late.call(2).nil?;puts r.keys,r['def'];$key.replace('abc');puts $late.call(3).nil?;puts r['abc'],r.keys
""", "726b7548c46705dbf9bcef037ccea7527434036b7718d482e8da70c71c3e40bb", json,optimize,exits];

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
 public void FrozenCurrentBucketIsCheckedAfterKeyBlockAndNonArrayReplacementIsFresh(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class E;include Enumerable;def each;$late=->(x){yield x};end;end;$calls=0;$r=E.new.group_by{|x|$calls=$calls+1;:k};$r[:k]=[];$a=$r[:k]");
  var g=Globals(r);void Freeze(){var a=Ref(g["$a"]!);a.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true);}
  Freeze();Run("begin;$late.call(7);rescue FrozenError=>e;puts e.class;end;puts $calls,$a.length;$r[:k]=false;puts $late.call(8).nil?,$calls,$r[:k];$a=$r[:k];$r.clear;$r.default=$a");Freeze();Run("begin;$late.call(9);rescue FrozenError=>e;puts e.class;end;puts $calls,$r.length,$a");
  Assert.Equal("FrozenError\n1\n0\ntrue\n2\n8\nFrozenError\n3\n0\n8\n",output.ToString());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void RequestedOneBucketUsesCurrentPhysicalSlotAndLivePushGrowth(bool json,bool optimize)
 {
  var r=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);void Run(string s){using var c=r.PrepareBytecode(s,useJson:json);c.Execute();}
  Run("class E;include Enumerable;def each;i=0;while i<$n;yield i;i=i+1;end;$late=->(x){yield x};end;end");var g=Globals(r);int Capacity(int n){var c=3;while(c<n)c+=1+Math.Max(c/2,16);return c;}
  foreach(var n in new[]{1,3,4,19,20,36,37,78,79,129})
  {
   Run($"$n={n};$r=E.new.group_by{{|x|:k}};$a=$r[:k];$base=Array;$ac=$a.class;$hash=Hash;$rc=$r.class");var a=Ref(g["$a"]!);Assert.Same(Ref(g["$base"]!),Ref(g["$ac"]!));Assert.Same(Ref(g["$hash"]!),Ref(g["$rc"]!));Assert.Equal(3,Field(a,"nativeEmbedCapacity"));Assert.Equal(Capacity(n),Field(a,"nativeCapacity"));
   Run("$late.call(100)");Assert.Equal(Capacity(n+1),Field(a,"nativeCapacity"));Assert.Equal(n+1,a.GetType().GetProperty("Count")!.GetValue(a));
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void PackedTupleHasNativeArgcStorageAndSameIdentity(bool json)
 {
  var r=new RubyInterpreter(TextWriter.Null);using var c=r.PrepareBytecode("class E;include Enumerable;def each;yield 1,2,3,4;end;end;$r=E.new.group_by{|x|$tuple=x;x<<5;true};$entry=$r[true][0]",useJson:json);c.Execute();var g=Globals(r);var tuple=Ref(g["$tuple"]!);Assert.Same(tuple,Ref(g["$entry"]!));Assert.Equal(8,Field(tuple,"nativeEmbedCapacity"));Assert.Equal(8,Field(tuple,"nativeCapacity"));Assert.Equal(5,tuple.GetType().GetProperty("Count")!.GetValue(tuple));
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
        Run("$r=Wrapper.new.group_by{|x|true};$base=Hash;$result_class=$r.class;$bucket=$r[true];$bucket<<9");
        Assert.NotSame(source, Ref(globals["$r"]!));
        Assert.Same(Ref(globals["$base"]!), Ref(globals["$result_class"]!));
        Assert.Equal(3, type.GetProperty("Count")!.GetValue(Ref(globals["$bucket"]!)));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(source));
        Assert.Equal(before, borrowed.Cast<object>().ToArray());
    }

 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
