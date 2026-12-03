using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayCycleTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  foreach(var c in cases) yield return [c.Name,c.Source,c.Expected,json,optimize,exits];
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  Assert.NotEmpty(name);
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static void Run(RubyInterpreter runtime,string source,bool json)
 {using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private static readonly (string Name,string Source,string Expected)[] cases=[
("basic", """
a=[1,1,2];[-2,0,1,2,3,1.9].each{|k|r=[];v=a.cycle(k){|x|r<<x};puts k,r,v.nil?};puts [].cycle.size,[].cycle(nil).size,[1].cycle.size,[1].cycle(nil).size;puts([1,2].cycle{|x|break x+9});puts([3].cycle(nil){|x|break x})

""", "6090382d6d65db106f9bbf4073e78a503fdf5fb9ab6acf58d4e3fdb887b47a6c"),
("arity", """
class K;def to_int;puts 'conversion';2;end;end;[[],[1]].each{|a|begin;a.cycle(K.new,9);rescue ArgumentError=>e;puts e.message;end;begin;a.cycle(K.new,9){puts 'yield'};rescue ArgumentError=>e;puts e.message;end}

""", "a32344741c515eb74a37ae1548109c0f49d9a670b5a6d46ad8d3986b603bd8f9"),
("size-phases", """
class K;def initialize;@n=0;end;def to_int;@n=@n+1;puts @n;$a<<9;2;end;private :to_int;end;$a=[1,2];k=K.new;e=$a.cycle(k);puts $a.length,e.size,$a.length,e.size,$a.length;n=0;puts(e.each{|x|n=n+1}.nil?);puts n,$a.length
class Clear;def to_int;$a.clear;3;end;end;$a=[1,2];e=$a.cycle(Clear.new);puts e.size,$a.length,e.size
class Add;def to_int;puts 'convert';$a<<7;2;end;end;$a=[];e=$a.cycle(Add.new);puts e.size,$a.length;e.each{|x|puts x};puts $a.length

""", "d69f697d3344aec1a4b850bc4c5dd3c430952792bd23b540b6a64c047fc1f5a8"),
("errors", """
[true,false,'s',{},:s].each{|k|[[],[1]].each{|a|e=a.cycle(k);puts e.class;begin;puts e.size;rescue TypeError=>x;puts x.message;end;begin;e.each{raise 'yield'};rescue TypeError=>x;puts x.message;end}};class Bad;def to_int;nil;end;private :to_int;end;begin;[].cycle(Bad.new){};rescue TypeError=>e;puts e.message;end
[9223372036854775808,-9223372036854775809].each{|k|e=[].cycle(k);puts e.size;begin;e.each{};rescue RangeError=>x;puts x.message;end;begin;puts [1].cycle(k).size;rescue RangeError=>x;puts x.message;end};class Fail;def to_int;raise 'conversion';end;end;e=[].cycle(Fail.new);puts e.size;begin;e.each{raise 'block'};rescue RuntimeError=>x;puts x.message;end

""", "7a89b49cf41ea34884446784c4e785faec2bca919abc189acbe6487dd4a14073"),
("size-narrowing", """
[[],[1],[1,2],[1,2,3]].each{|a|[-9223372036854775808,-1,0,1,2,4611686018427387903,4611686018427387904,4611686018427387905,9223372036854775807].each{|k|puts a.length,k,a.cycle(k).size}}

""", "61a4f7509b78532e0b804478181cbd25c7228562e6eee397b190ba00295ad1d6"),
("live-mutation", """
a=[1,2];r=[];puts(a.cycle(2){|x|r<<x;a<<3 if r.length==1}.nil?);puts r;a=[1,2,3,4];r=[];a.cycle(3){|x|r<<x;a.replace([9]) if r.length==1};puts r;a=[1,2,3];r=[];a.cycle(4){|x|r<<x;a.clear};puts r,a.length;a=[1,2,3];n=0;a.cycle(3){|x|n=n+1;puts x;a[1]=7 if n==1;a.pop if n==2};puts n

""", "306cc6880fcf1ffc5ae59e03efdc406e9e41a2322e2627c2776e726d953586c2"),
("controls", """
a=[1,2,3];puts(a.cycle(2){|x|break 17});n=0;puts(a.cycle(2){|x|n=n+1;next 9}.nil?);puts n;n=0;a.cycle(1){|x|n=n+1;redo if n==1};puts n
def outer;[1,2].cycle{|x|return 23};99;end;puts outer;puts(-> {[1,2].cycle(nil){|x|return 31};99}.call)
begin;a.cycle(2){|x|a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts a.length,[7].cycle(1).size

""", "2e6a6e13997fefe1c07cdecd34acc2303cf5f07414be2ef2eba18a86d302103f"),
("original-argument", """
class K;def initialize;@k=1;end;def set(k);@k=k;end;def to_int;puts 'convert';@k;end;end;a=[1,2];k=K.new;e=a.cycle(k);k.set(2);puts e.size;e.each{|x|puts x};k.set(0);puts e.size;e.each{raise 'yield'};k.set(-1);puts e.size

""", "014dced5958c8aca4afd58c38660e57b85a3f2f51e8be42bacb80e9f4e9e5278"),
("enumerator-copy-dispatch", """
a=[1,2];e=a.cycle;class << e;def seed;@tag=17;end;def marker;19;end;end;e.seed;c=e.each(2);puts e.each.equal?(e),c.equal?(e),c.class,c.size,e.size;class Enumerator;def tag;@tag;end;end;puts c.tag;begin;c.marker;rescue NoMethodError;puts 'dropped';end;puts(c.each{|x|puts x}.nil?);d=a.cycle(2).each(3);puts d.size;begin;d.each{};rescue ArgumentError=>x;puts x.message;end;class Array;def cycle(*args);puts args;yield 9;23;end;private :cycle;end;puts(e.each{|x|puts x});puts e.size

""", "1e21fea53f1d99cbdddfd34ba002e10fdadeb8d10a5fcd2b62c63fbc771bce09"),
("recursion-overrides", """
a=[1,2];a.cycle(2){|x|puts x;puts(a.cycle(3){|y|break y+7})};a=[];a<<a;a.cycle(2){|x|puts x.equal?(a)};class Array;def each;raise 'each';end;def length;raise 'length';end;def [](i);raise 'index';end;end;puts [1,2].cycle(3).size;puts([1,2].cycle(2){|x|puts x}.nil?)

""", "140f64ff62d1531164dccf8888af530d7756533eb12873b9132ba9dee010fec9"),
];
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadOnlyNominalSubclassFrozenAndBorrowedLogicalStorage(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Flags)!.GetValue(runtime)!;
        Run(runtime, "$a=[7,9];$a<<99;$a.pop;class Child<Array;end;$child=Child", json);
        var original = Reference(globals["$a"]!); var type = original.GetType();
        var buffer = type.GetField("buffer", Flags)!;
        var backing = (Array)buffer.GetValue(original)!;
        var slots = backing.Cast<object>().ToArray();
        foreach (var subclass in new[] { false, true })
        foreach (var frozen in new[] { false, true })
        foreach (var borrowed in new[] { false, true })
        {
            var source = type.GetConstructors(Flags | BindingFlags.Public).Single().Invoke([
                subclass ? Reference(globals["$child"]!) : type.GetProperty("Class")!.GetValue(original), backing]);
            type.GetField("ownsBuffer", Flags)!.SetValue(source, !borrowed);
            type.GetProperty("Count")!.SetValue(source, 2);
            globals["$a"] = globals["$a"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
            Run(runtime, "class << $a;def tag;@tag;end;def seed;@tag=17;end;def marker;19;end;end;$a.seed", json);
            type.GetProperty("IsFrozen", Flags)!.SetValue(source, frozen);
            var state = type.GetFields(Flags).ToDictionary(f => f.Name, f => f.GetValue(source));
            Run(runtime, """
                result=$a.cycle(2)
                raise 'size' unless result.size==4
                n=0
                result=result.each{|x|n=n+1;raise 'logical' unless x==7 || x==9}
                raise 'return' unless result.nil? && n==4
                raise 'zero' unless $a.cycle(0){raise 'yield'}.nil?
                raise 'infinite' unless $a.cycle{|x|break x}==7
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                """, json);
            Assert.Same(backing, buffer.GetValue(source));
            Assert.Equal(slots, backing.Cast<object>().ToArray());
            foreach (var f in type.GetFields(Flags)) Assert.Equal(state[f.Name], f.GetValue(source));
        }
    }
 [Fact]
 public void EveryPolicyRetainsItsAcceptedNumericValueAndAppendedCopyMapping()
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",Flags)!.GetValue(runtime)!;
  Run(runtime,"$enums=[[1].each,[1].bsearch,'a'.each_byte,'a'.each_char,[1].combination(1),[1].repeated_combination(1),[1].permutation(1),[1].repeated_permutation(1),[1].cycle,[1].cycle(2)]",false);
  string[] policies=["LiveCollection","Unsized","LiveStringBytes","LiveStringCharacters","ArrayCombination","ArrayRepeatedCombination","ArrayPermutation","ArrayRepeatedPermutation","ArrayCycle","ArrayCycle"];
  for(var i=0;i<policies.Length;i++)
  {
   Run(runtime,$"$e=$enums[{i}];$copy=$e.each(9);raise 'self' unless $e.each.equal?($e);raise 'nil' unless $copy.size.nil?",false);
   var e=Reference(globals["$e"]!);var c=Reference(globals["$copy"]!);var policy=e.GetType().GetProperty("SizePolicy",Flags)!;
   var original=policy.GetValue(e)!;Assert.Equal(policies[i],original.ToString());Assert.Equal(i==9?8:i,Convert.ToInt32(original));
   Assert.Equal(i<4?policies[i]:"Unsized",policy.GetValue(c)!.ToString());
  }
 }
 private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
