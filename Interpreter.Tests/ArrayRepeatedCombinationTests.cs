using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayRepeatedCombinationTests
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
a=[1,1,2,3];[-1,0,1,2,4,5].each{|k|r=[];v=a.repeated_combination(k){|t|r<<t};puts k,r.length,v.equal?(a);r.each{|t|puts t.length,t}};a=[];puts(a.repeated_combination(0){|t|puts t.class,t.length}.equal?(a));puts [1,2].repeated_combination(1.9).size
""", "0019dfb59946e2307cce23946c0336995d34fa719b702b9214e34a5cd324eb3b"),
("conversion-timing", """
class K
 def initialize;@n=0;end
 def to_int;@n=@n+1;puts @n;$a<<9;2;end
 private :to_int
end
$a=[1,2];k=K.new;e=$a.repeated_combination(k);puts $a.length;puts e.size,$a.length;puts e.size,$a.length;n=0;puts(e.each{|t|n=n+1}.equal?($a));puts n,$a.length
""", "c0f71c5dcd0204eda133c584d23c50587f89bfd033a23f25d96d3df8e63eb160"),
("original-argument", """
class K
 def initialize;@k=1;end
 def set(k);@k=k;end
 def to_int;puts 'convert';@k;end
end
a=[1,2,3];k=K.new;e=a.repeated_combination(k);k.set(2);puts e.size;puts(e.each{|t|puts t}.equal?(a));k.set(0);puts e.size;e.each{|t|puts t.length};k.set(-1);puts e.size;k.set(4);puts e.size
""", "2f0f57b236a5b5a4a2025a30b19850a93e76bb5834271f5cdbd9bf778bf2c2f9"),
("size-before-convert", """
class K
 def initialize;@n=0;end
 def to_int;@n=@n+1;if @n==2;$a.clear;end;2;end
end
$a=[1,2,3,4];e=$a.repeated_combination(K.new);puts e.size,$a.length,e.size
class Z;def to_int;$b<<9;0;end;end
$b=[];e=$b.repeated_combination(Z.new);puts e.size,$b.length;e.each{|t|puts t.length};puts $b.length
""", "63d92446ae08952f26dcd4169feba8d4d8b79ee804d01ee0e159f00885efea87"),
("mutation", """
a=[1,2];r=[];puts(a.repeated_combination(1){|t|r<<t;a<<3 if r.length==1}.equal?(a));r.each{|t|puts t};a=[1,2,3,4];r=[];a.repeated_combination(2){|t|r<<t;a.replace([9]) if r.length==1};r.each{|t|puts t};puts a;a=[[1],[2],[3]];old=nil;n=0;a.repeated_combination(2){|t|n=n+1;puts t.equal?(old),t[0][0],t[1][0],t.class;old=t;if n==1;a.clear;t[0][0]=7;t<<99;end};puts n,a.length
""", "62769b5c0382eef8f27a098b7a9c6bf1f2f4013699a9dbc253b1b0341cf09261"),
("controls", """
a=[1,2,3];puts(a.repeated_combination(2){|t|break 17});n=0;puts(a.repeated_combination(2){|t|n=n+1;next 9}.equal?(a));puts n;n=0;a.repeated_combination(0){|t|n=n+1;redo if n==1};puts n
def outer;[1,2].repeated_combination(1){|t|return 23};99;end;puts outer;puts(-> {[1,2].repeated_combination(2){|t|return 31};99}.call)
begin;a.repeated_combination(2){|t|a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts a.length,[7].repeated_combination(1).size
""", "dfafd19ec8695405a739733656d9dbde0f25fe389431b30121a04879c738372f"),
("errors", """
[nil,true,false,'s',{},:s].each{|v|begin;[].repeated_combination(v);rescue TypeError=>e;puts e.message;end};class C;def to_int;nil;end;private :to_int;end;begin;[].repeated_combination(C.new);rescue TypeError=>e;puts e.message;end
[[],[1,2]].each{|args|begin;[1].repeated_combination(*args);rescue ArgumentError=>e;puts e.message;end};begin;[].repeated_combination(9223372036854775808);rescue RangeError=>e;puts e.message;end;begin;[].repeated_combination(-9223372036854775809);rescue RangeError=>e;puts e.message;end
class Bad;def to_int;raise 'conversion';end;end;begin;[].repeated_combination(Bad.new){raise 'block'};rescue RuntimeError=>e;puts e.message;end;puts [].repeated_combination(0).size
""", "dc7f883582ba0da573e1d8bd6e1b064547fc7529c06f24c1f488fbbd39486b39"),
("enumerator-copy-dispatch", """
a=[1,2,3];e=a.repeated_combination(2);class << e;def seed;@tag=17;end;def tag;@tag;end;def marker;19;end;end;e.seed;c=e.each(4);puts e.each.equal?(e),c.equal?(e),c.class,c.size,e.size;class Enumerator;def tag;@tag;end;end;puts c.tag;begin;c.marker;rescue NoMethodError;puts 'dropped';end;begin;c.each{|t|puts t};rescue ArgumentError=>x;puts x.message;end
class Array;def repeated_combination(*args);puts args;yield [9];23;end;private :repeated_combination;end;puts(e.each{|t|puts t});puts e.size
""", "860774a62d7b88a3f57e0c76997d94c6d5f456dd993a70b71b97b721fae38caa"),
("cardinality-recursion", """
a=[];100.times{|i|a<<i};puts a.repeated_combination(50).size;a<<100;puts a.repeated_combination(50).size;a=[1,2,3];n=0;a.repeated_combination(2){|t|n=n+1;puts(a.repeated_combination(2){|u|break 19})};puts n;a=[];a<<a;a.repeated_combination(1){|t|puts t[0].equal?(a)}
class Array;def each;raise 'each';end;def length;raise 'length';end;def [](i);raise 'index';end;end
puts [1,2,3].repeated_combination(2).size;[1,2].repeated_combination(2){|t|puts t}
""", "c01ffe67664b163c6c47f83d31031dfedf42ef63641bd6c26e6747c5edde48af"),
("size-native-long-fixnum", """
max=9223372036854775807
[-9223372036854775808,-1,0,1,2,4611686018427387902,4611686018427387903,4611686018427387904,4611686018427387905,9223372036854775805,9223372036854775806,9223372036854775807].each{|k|[[],[1],[1,2],[1,2,3],[1,2,3,4]].each{|a|puts a.length,k,a.repeated_combination(k).size}}
[[],[1]].each{|a|puts(a.repeated_combination(-9223372036854775808){raise 'negative'}.equal?(a))};puts([].repeated_combination(9223372036854775807){raise 'empty'}.length)
""", "083e7cbc2c13e3a689798ea0f4bdbc8db12cd95eae316ea09aab4e7cc60a0fba")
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
                result=$a.repeated_combination(2)
                raise 'size' unless result.size==3
                n=0;old=nil
                result=result.each{|t|n=n+1;raise 'logical' unless t==[7,7] || t==[7,9] || t==[9,9];raise 'base' unless t.instance_of?(Array);raise 'metadata' if t.equal?($a);old=t;t<<19}
                raise 'return' unless result.equal?($a) && n==3
                n=0;$a.repeated_combination(1){|t|n=n+1;raise 'single' unless t.length==1 && t.instance_of?(Array);t<<99}
                raise 'count' unless n==2
                n=0;$a.repeated_combination(0){|t|n=n+1;raise 'empty' unless t.length==0 && t.instance_of?(Array);t<<99}
                raise 'zero' unless n==1
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                """, json);
            Assert.Same(backing, buffer.GetValue(source));
            Assert.Equal(slots, backing.Cast<object>().ToArray());
            foreach (var f in type.GetFields(Flags)) Assert.Equal(state[f.Name], f.GetValue(source));
        }
    }

 [Fact]
 public void ManagedTupleCapacityFollowsNativeEmptyNegativeZeroBranches()
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"a=[];raise 'empty' unless a.repeated_combination(9223372036854775807){raise 'yield'}.equal?(a);a=[1];raise 'negative' unless a.repeated_combination(-9223372036854775808){raise 'yield'}.equal?(a);n=0;a.repeated_combination(0){|t|n=n+1};raise 'zero' unless n==1;begin;a.repeated_combination(9223372036854775807){raise 'yield'};raise 'capacity';rescue ArgumentError=>e;raise 'message' unless e.message=='array size too big';end",false);
 }
 private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
