using System.Security.Cryptography;
using System.Text;
using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashCanonicalStringKeyTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"428de41f8f5d813f1b2ea59d0778f85c688c52db870be76d4311a5e5095ddde4",json,optimize,exits];
   yield return ["encoding",encoding,"93731a18205e3d6a91b6c53e0dd8f0b91bd1a53eacfbfe7478f78af082d48ddc",json,optimize,exits];
   yield return ["metadata",metadata,"6cc3aa54bedfe0bc6c44b3b5c6f3508ec20726e3eab796f8c37e63f262d38a6d",json,optimize,exits];
   yield return ["paths",paths,"c38fffcc748802826e6740cf09fa9e942edb1b2b0e8581612b6d5225da8566c1",json,optimize,exits];
   yield return ["stale",stale,"d3211a6dc6edbf95a49e079364f5f2a5c259c0973e02f49cc72375d29f8c7b50",json,optimize,exits];
   yield return ["ownership",ownership,"cd3220daa3b863d4e7646ccde792cd0301a2cbf9d79481efd92e62de517be674",json,optimize,exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  Assert.False(string.IsNullOrEmpty(name));using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static void Run(RubyInterpreter runtime,string source,bool json){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 private const string basic="""
def same(a,b);h={}.compare_by_identity;h[a]=1;h.key?(b);end
a='m7-key';b='m7-key';h={a=>1};j={b=>2};x=h.keys[0];y=j.keys[0];puts same(x,y),same(a,x),same(b,y);a<<'!';b<<'?';puts x,y,h['m7-key'],j['m7-key'];h['m7-key']=3;puts same(x,h.keys[0]),h.length,h['m7-key']
"""+"\n";
 private const string encoding="""
def same(a,b);h={}.compare_by_identity;h[a]=1;h.key?(b);end
x={'plain'=>1}.keys[0];y={'plain'.b=>1}.keys[0];z={'plain'.b=>1}.keys[0];puts same(x,y),same(y,z),x.encoding.name,y.encoding.name
x={''=>1}.keys[0];y={''.b=>1}.keys[0];puts same(x,y),x.encoding.name,y.encoding.name
x={'é'=>1}.keys[0];y={'é'.b=>1}.keys[0];puts same(x,y),x.encoding.name,y.encoding.name
x={"\xFF"=>1}.keys[0];y={"\xFF"=>1}.keys[0];z={"\xFF".b=>1}.keys[0];puts same(x,y),same(x,z)
"""+"\n";
 private const string metadata="""
def same(a,b);h={}.compare_by_identity;h[a]=1;h.key?(b);end
class String;def mark;@mark=[];self;end;def mark_value;@mark;end;end
a='m7-ivar'.mark;b='m7-ivar'.mark;x={a=>1}.keys[0];y={b=>1}.keys[0];z={'m7-ivar'=>1}.keys[0];puts same(x,y),same(x,z),x.mark_value==nil,y.mark_value==nil,a.mark_value.class
s='m7-single';class<<s;def custom;17;end;end;x={s=>1}.keys[0];y={'m7-single'=>1}.keys[0];puts same(x,y),same(x,s);begin;x.custom;rescue NoMethodError;puts 'stripped';end;puts s.custom
"""+"\n";
 private const string paths="""
def same(a,b);h={}.compare_by_identity;h[a]=1;h.key?(b);end
canonical={'m7-path'=>1}.keys[0];a='m7-path';puts same(canonical,{a=>1}.keys[0]),same(canonical,{}.merge({a=>1}).keys[0]);puts same(canonical,{a:1}.transform_keys{|k|a}.keys[0]);h={a:1};h.transform_keys!{|k|a};puts same(canonical,h.keys[0]);puts same(canonical,{a=>1}.slice('m7-path').keys[0]);puts same(canonical,{a=>1}.invert.values[0]);puts same(canonical,{a: a}.invert.keys[0]);h={}.compare_by_identity;h[a]=1;puts same(a,h.keys[0]),same(canonical,h.keys[0]);puts same(canonical,h.to_h{|k,v|[k,v]}.keys[0])
"""+"\n";
 private const string stale="""
def same(a,b);h={}.compare_by_identity;h[a]=1;h.key?(b);end
s="m7-a\xFFb";s.slice!(-2);x={s=>1}.keys[0];y={'m7-ab'=>1}.keys[0];z={s=>2}.keys[0];puts same(x,y),same(x,z),x,y
s='m7-éb';s.slice!(-2);x={s=>1}.keys[0];y={'m7-b'=>1}.keys[0];z={s=>2}.keys[0];puts same(x,y),same(x,z),x,y
"""+"\n";
 private const string ownership="""
def same(a,b);h={}.compare_by_identity;h[a]=1;h.key?(b);end
a='m7-owned';a<<'-tail';b='m7-owned-tail';x={a=>1}.keys[0];y={b=>1}.keys[0];puts same(x,y);a<<'!';b.chomp!('tail');puts x,y,a,b
s='m7-alias';t=s.b;x={s=>1}.keys[0];y={t=>1}.keys[0];s<<'!';t<<'?';puts x,y,s,t,same(x,y)
"""+"\n";

 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>Property(value,"Reference");
 private static object Property(object value,string name)=>value.GetType().GetProperty(name,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(value)!;
 private static object? Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(value);
 private static object Key(RubyInterpreter runtime,string name)=>Reference(Property(((IEnumerable)Field(Reference(Globals(runtime)[name]!),"entries")!).Cast<object>().Single(e=>(bool)Property(e,"IsLive")),"Key"));
 private static void SetGlobal(RubyInterpreter runtime,string name,object value)
 {
  var globals=Globals(runtime);var sample=globals["$seed"]!;
  globals[name]=sample.GetType().GetMethod("op_Implicit",BindingFlags.Public|BindingFlags.Static,null,[typeof(RubyObject)],null)!.Invoke(null,[value]);
 }
 private static object NewString(RubyInterpreter runtime,byte[] bytes,object? nominal=null)
 {
  var seed=Reference(Globals(runtime)["$seed"]!);var encoding=Property(seed,"Encoding");
  return seed.GetType().GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(RubyClass),encoding.GetType(),typeof(byte[])],null)!.Invoke([nominal??((RubyObject)seed).Class,encoding,bytes]);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void FrozenSubclassIdentityAndUpdatesBypassCanonicalization(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);Run(runtime,"$seed='m7-host';class Child<String;end;$child=Child",json);
  var globals=Globals(runtime);var seed=Reference(globals["$seed"]!);var range=seed.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var frozen=seed.GetType().GetMethod("Snapshot",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(seed,[true,true])!;
  SetGlobal(runtime,"$frozen",frozen);SetGlobal(runtime,"$sub",NewString(runtime,Encoding.UTF8.GetBytes("m7-host"),Reference(globals["$child"]!)));
  Run(runtime,"$h={$frozen=>1};$j={'m7-host'=>1};$i={}.compare_by_identity;$i[$seed]=1;$s={$sub=>1}",json);
  Assert.Same(frozen,Key(runtime,"$h"));Assert.NotSame(frozen,Key(runtime,"$j"));Assert.Same(seed,Key(runtime,"$i"));Assert.Same(Reference(globals["$sub"]!),Key(runtime,"$s"));
  range.SetValue(frozen,Enum.Parse(range.FieldType,"Unknown"));Run(runtime,"$again={$frozen=>1}",json);Assert.Same(frozen,Key(runtime,"$again"));
  // Nonempty UTF-8 insertion hashes before the frozen bypass.
  Assert.Equal("SevenBit",range.GetValue(frozen)!.ToString());
  var key=Key(runtime,"$j");Run(runtime,"$j['m7-host'.b]=2",json);Assert.Same(key,Key(runtime,"$j"));
  var pool=Field(((RubyObject)seed).Class,"hashKeys")!;var before=((IDictionary)Field(pool,"buckets")!).Count;
  range.SetValue(seed,Enum.Parse(range.FieldType,"Unknown"));Run(runtime,"$i[$seed]=2",json);
  Assert.Equal("Unknown",range.GetValue(seed)!.ToString());Assert.Equal(before,((IDictionary)Field(pool,"buckets")!).Count);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void BorrowedKeysDetachAndEquivalentSecondInputDoesNotLoseOwnership(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);Run(runtime,"$seed='m7-borrowed'",json);byte[] first=Encoding.UTF8.GetBytes("m7-borrowed");byte[] second=Encoding.UTF8.GetBytes("m7-borrowed");
  var a=NewString(runtime,first);var b=NewString(runtime,second);SetGlobal(runtime,"$a",a);SetGlobal(runtime,"$b",b);
  Run(runtime,"$h={$a=>1};$j={$b=>2}",json);var x=Key(runtime,"$h");Assert.Same(x,Key(runtime,"$j"));Assert.NotSame(a,x);Assert.NotSame(b,x);Assert.True((bool)Property(x,"IsFrozen"));
  first[0]=88;second[0]=89;Run(runtime,"raise 'detachment' if $h['m7-borrowed']!=1;raise 'detachment' if $j['m7-borrowed']!=2",json);
  var snapshot=a.GetType().GetMethod("Snapshot",BindingFlags.Instance|BindingFlags.NonPublic)!;
  var plain=snapshot.Invoke(a,[true,true])!;Assert.NotSame(x,plain);Assert.NotSame(plain,snapshot.Invoke(a,[true,true]));
 }
 [Theory]
 [InlineData(false, false)]
 [InlineData(false, true)]
 [InlineData(true, false)]
 [InlineData(true, true)]
 public void BorrowedMetadataRootsRefreshWithoutChangingPriorKeysOrSlices(bool json, bool optimize)
 {
  using var output = new StringWriter { NewLine = "\n" };
  var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
  Run(runtime, "$seed='x'; class String; def mark; @mark = true; self; end; end", json);
  var external = new byte[800];
  Array.Fill(external, (byte)'x');
  SetGlobal(runtime, "$s", NewString(runtime, external));
  Run(runtime, """
      $key = {$s.mark => 1}.keys[0]
      $whole = $s.byteslice(0..-1)
      $tail = $s.byteslice(-616, 616)
      $copy = ''.replace($s)
      $live = $s.b
      """, json);
  external[^1] = (byte)'y';
  Run(runtime, """
      updated = {$s => 1}.keys[0]
      puts [$key.equal?(updated), updated.equal?({$s => 1}.keys[0]), updated.getbyte(-1)].inspect
      puts [$key.equal?({$whole.mark => 1}.keys[0]), $key.equal?({$copy.mark => 1}.keys[0])].inspect
      puts [$key.getbyte(-1), $whole.getbyte(-1), $tail.getbyte(-1), $live.getbyte(-1)].inspect
      $tail << '!'
      $whole.setbyte(-1, 97)
      puts [$key.getbyte(-1), $whole.getbyte(-1), $tail.getbyte(-2), $tail.getbyte(-1)].inspect
      """, json);
  Assert.Equal("[false, true, 121]\n[true, true]\n[120, 120, 120, 121]\n[120, 97, 120, 33]\n", output.ToString());
  Assert.Equal((byte)'y', external[^1]);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void PoolIsScopedToRuntimeAndDoesNotRootCanonicalStringsOrDeadBuckets(bool json)
 {
  var first=new RubyInterpreter(TextWriter.Null);var second=new RubyInterpreter(TextWriter.Null);
  Run(first,"$h={'m7-scope'=>1}",json);Run(second,"$h={'m7-scope'=>1}",json);Assert.NotSame(Key(first,"$h"),Key(second,"$h"));
  var runtime=new RubyInterpreter(TextWriter.Null);var weak=CreateUnrootedCanonical(runtime,json);
  for(var i=0;i<3;i++){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}
  Assert.False(weak.IsAlive);
  // Continued eligible use drains dead metadata; payload collection above
  // does not depend on cleanup running first.
  Run(runtime,"$seed='m7-after-gc';$h={$seed=>1};8.times{$j={'m7-after-gc'=>2}}",json);
  var pool=Field(((RubyObject)Reference(Globals(runtime)["$seed"]!)).Class,"hashKeys")!;
  var buckets=(IDictionary)Field(pool,"buckets")!;
  Assert.Single(buckets.Keys.Cast<object>());
  Assert.Single(((IEnumerable)buckets.Values.Cast<object>().Single()).Cast<object>());
  GC.KeepAlive(first);GC.KeepAlive(second);GC.KeepAlive(runtime);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void CanonicalHitPreservesFirstTargetCacheInsteadOfIncomingCache(bool json)
 {
  foreach(var binary in new[]{false,true})
  {
   var runtime=new RubyInterpreter(TextWriter.Null);Run(runtime,binary?"$seed='m7-cache'.b":"$seed=''",json);
   var seed=Reference(Globals(runtime)["$seed"]!);var range=seed.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
   var bytes=binary?Encoding.UTF8.GetBytes("m7-cache"):Array.Empty<byte>();var first=NewString(runtime,bytes);var second=NewString(runtime,bytes);
   range.SetValue(first,Enum.Parse(range.FieldType,"Unknown"));range.SetValue(second,Enum.Parse(range.FieldType,"SevenBit"));SetGlobal(runtime,"$a",first);SetGlobal(runtime,"$b",second);
   Run(runtime,"$h={$a=>1};$j={$b=>2}",json);var canonical=Key(runtime,"$h");Assert.Same(canonical,Key(runtime,"$j"));
   Assert.Equal("Unknown",range.GetValue(canonical)!.ToString());Assert.Equal("SevenBit",range.GetValue(second)!.ToString());
  }
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void LiveCanonicalAliasesSurviveLargePoolChurn(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$seed='m7-live-0';$keep=[];2048.times{|i|$keep<<{\"m7-live-#{i}\"=>i}}",json);
  var firstHash=Reference(((Array)Field(Reference(Globals(runtime)["$keep"]!),"buffer")!).GetValue(0)!);
  var original=Reference(Property(((IEnumerable)Field(firstHash,"entries")!).Cast<object>().Single(),"Key"));
  Run(runtime,"4096.times{|i|h={\"m7-churn-#{i}\"=>i}};$probe={'m7-live-0'=>17}",json);
  Assert.Same(original,Key(runtime,"$probe"));
  Run(runtime,"$identity={}.compare_by_identity;$keep.each{|h|$identity[h.keys[0]]=1};$all=true;2048.times{|i|k={\"m7-live-#{i}\"=>1}.keys[0];$all=false if !$identity.key?(k)};raise 'live aliases' if !$all",json);
  GC.KeepAlive(original);GC.KeepAlive(runtime);
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void ContinuedCanonicalHitsDrainCollectedChurnMetadata(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);Run(runtime,"$seed='m7-anchor';$anchor={$seed=>1}",json);
  var anchor=Key(runtime,"$anchor");var weak=CreateUnrootedChurn(runtime,json);
  for(var i=0;i<3;i++){GC.Collect();GC.WaitForPendingFinalizers();GC.Collect();}
  Assert.All(weak,item=>Assert.False(item.IsAlive));
  // Use only hits after collection: cleanup must make progress even when no
  // new canonical entry is allocated, without evicting the anchor.
  Run(runtime,"4096.times{$probe={'m7-anchor'=>2}}",json);
  Assert.Same(anchor,Key(runtime,"$probe"));
  var pool=Field(((RubyObject)anchor).Class,"hashKeys")!;var buckets=(IDictionary)Field(pool,"buckets")!;
  Assert.Single(buckets.Keys.Cast<object>());
  Run(runtime,"$recreated={'m7-dead-0'=>3};$again={'m7-dead-0'=>4}",json);
  Assert.Same(Key(runtime,"$recreated"),Key(runtime,"$again"));
  GC.KeepAlive(anchor);GC.KeepAlive(runtime);
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 private static WeakReference[] CreateUnrootedChurn(RubyInterpreter runtime,bool json)
 {
  Run(runtime,"$churn=[];1024.times{|i|$churn<<{\"m7-dead-#{i}\"=>i}}",json);
  var buffer=(Array)Field(Reference(Globals(runtime)["$churn"]!),"buffer")!;
  var result=new WeakReference[1024];
  for(var i=0;i<result.Length;i++)
  {
   var hash=Reference(buffer.GetValue(i)!);var entry=((IEnumerable)Field(hash,"entries")!).Cast<object>().Single();result[i]=new WeakReference(Reference(Property(entry,"Key")));
  }
  Run(runtime,"$churn=nil",json);return result;
 }
 [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
 private static WeakReference CreateUnrootedCanonical(RubyInterpreter runtime,bool json)
 {
  Run(runtime,"$h={'m7-collectable'=>1}",json);var weak=new WeakReference(Key(runtime,"$h"));Run(runtime,"$h=nil",json);return weak;
 }
}
