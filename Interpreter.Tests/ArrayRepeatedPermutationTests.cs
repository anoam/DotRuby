using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayRepeatedPermutationTests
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
a=[1,1,2,3];[-1,0,1,2,4,5].each{|k|r=[];v=a.repeated_permutation(k){|t|r<<t};puts k,r.length,v.equal?(a);r.each{|t|puts t.length,t}};a=[];puts(a.repeated_permutation(0){|t|puts t.class,t.length}.equal?(a));puts [1,2].repeated_permutation(1.9).size

""", "bdff971f283c7577958c299d831f96c4b4fe89a28320389653763af4f3ecaa92"),
("conversion-timing", """
class K
 def initialize;@n=0;end
 def to_int;@n=@n+1;puts @n;$a<<9;2;end
 private :to_int
end
$a=[1,2];k=K.new;e=$a.repeated_permutation(k);puts $a.length;puts e.size,$a.length;puts e.size,$a.length;n=0;puts(e.each{|t|n=n+1}.equal?($a));puts n,$a.length

""", "3dfc8a9fa6f6e696196d5daacb03dc2f37bd0c103731af5c9f12dd4fb1e3048b"),
("original-argument", """
class K
 def initialize;@k=1;end
 def set(k);@k=k;end
 def to_int;puts 'convert';@k;end
end
a=[1,2,3];k=K.new;e=a.repeated_permutation(k);k.set(2);puts e.size;puts(e.each{|t|puts t}.equal?(a));k.set(0);puts e.size;e.each{|t|puts t.length};k.set(-1);puts e.size;k.set(4);puts e.size

""", "4e38d0011a2b4b1b79ae39804cd066c66a89511d30cc4c11b261c6caf6b89dfe"),
("size-before-convert", """
class K
 def initialize;@n=0;end
 def to_int;@n=@n+1;if @n==2;$a.clear;end;2;end
end
$a=[1,2,3,4];e=$a.repeated_permutation(K.new);puts e.size,$a.length,e.size
class Z;def to_int;$b<<9;0;end;end
$b=[];e=$b.repeated_permutation(Z.new);puts e.size,$b.length;e.each{|t|puts t.length};puts $b.length

""", "7a1a330d4ceb234c76db0b4c7fb3cd45e0340e3b627ce2bd3db42e5ebe42a41a"),
("mutation", """
a=[1,2];r=[];puts(a.repeated_permutation(1){|t|r<<t;a<<3 if r.length==1}.equal?(a));r.each{|t|puts t};a=[1,2,3,4];r=[];a.repeated_permutation(2){|t|r<<t;a.replace([9]) if r.length==1};r.each{|t|puts t};puts a;a=[[1],[2],[3]];old=nil;n=0;a.repeated_permutation(2){|t|n=n+1;puts t.equal?(old),t[0][0],t[1][0],t.class;old=t;if n==1;a.clear;t[0][0]=7;t<<99;end};puts n,a.length

""", "07421f927da6bd219260d44260f933d091cf05fbbe17f7c7d481e08af335df1c"),
("controls", """
a=[1,2,3];puts(a.repeated_permutation(2){|t|break 17});n=0;puts(a.repeated_permutation(2){|t|n=n+1;next 9}.equal?(a));puts n;n=0;a.repeated_permutation(0){|t|n=n+1;redo if n==1};puts n
def outer;[1,2].repeated_permutation(1){|t|return 23};99;end;puts outer;puts(-> {[1,2].repeated_permutation(2){|t|return 31};99}.call)
begin;a.repeated_permutation(2){|t|a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts a.length,[7].repeated_permutation(1).size

""", "9d9562906fa4d27d2fd5a11ed282a51cc0f868b88bacf2abfd313b41b8eb1278"),
("errors", """
[nil,true,false,'s',{},:s].each{|v|e=[].repeated_permutation(v);puts e.class;begin;e.each{|t|raise 'yield'};rescue TypeError=>x;puts x.message;end;begin;e.size;rescue TypeError=>x;puts x.message;end}
class C;def to_int;nil;end;private :to_int;end;e=[].repeated_permutation(C.new);puts e.class;begin;e.each{|t|raise 'yield'};rescue TypeError=>x;puts x.message;end
[9223372036854775808,-9223372036854775809].each{|k|e=[].repeated_permutation(k);puts e.class;begin;e.each{|t|raise 'yield'};rescue RangeError=>x;puts x.message;end;begin;e.size;rescue RangeError=>x;puts x.message;end}
class Bad;def to_int;raise 'conversion';end;end;e=[].repeated_permutation(Bad.new);puts e.class;begin;e.each{|t|raise 'block'};rescue RuntimeError=>x;puts x.message;end;puts [].repeated_permutation(0).size

""", "ca0035d30fb4be47b5c47aa705993ce9a5fdf62a4868a59d68d8fd643d5471ab"),
("enumerator-copy-dispatch", """
a=[1,2,3];e=a.repeated_permutation(2);class << e;def seed;@tag=17;end;def tag;@tag;end;def marker;19;end;end;e.seed;c=e.each(4);puts e.each.equal?(e),c.equal?(e),c.class,c.size,e.size;class Enumerator;def tag;@tag;end;end;puts c.tag;begin;c.marker;rescue NoMethodError;puts 'dropped';end;begin;c.each{|t|puts t};rescue ArgumentError=>x;puts x.message;end
class Array;def repeated_permutation(*args);puts args;yield [9];23;end;private :repeated_permutation;end;puts(e.each{|t|puts t});puts e.size

""", "320b647df768469b0cb279e0d46357d50b00c573ea702b5f6d2330c13a151f5d"),
("cardinality-recursion", """
a=[];100.times{|i|a<<i};puts a.repeated_permutation(50).size;a<<100;puts a.repeated_permutation(50).size;a=[1,2,3];n=0;a.repeated_permutation(2){|t|n=n+1;puts(a.repeated_permutation(2){|u|break 19})};puts n;a=[];a<<a;a.repeated_permutation(1){|t|puts t[0].equal?(a)}
class Array;def each;raise 'each';end;def length;raise 'length';end;def [](i);raise 'index';end;end
puts [1,2,3].repeated_permutation(2).size;[1,2].repeated_permutation(2){|t|puts t}

""", "646d6fe01af2a629b76e185374beccbf651f019c4ee239bb72c5da70397c93d3"),
("arity", """
class C;def to_int;puts 'conversion';2;end;end
a=[1,2];[[],[C.new,9]].each{|args|begin;e=a.repeated_permutation(*args);puts 'made';rescue ArgumentError=>x;puts x.message;end;begin;a.repeated_permutation(*args){|t|puts t};rescue ArgumentError=>x;puts x.message;end}

""", "ddff74114b5c64e95bcf85c0f07f12e610bc27f3d2d0061daa7b9a92136e4bcc"),
("power-hooks-portable-v2", """
class << Warning;def warn(message);puts 'warn',message.class;end;end
puts [1,2].repeated_permutation(9223372036854775807).size
class << Warning;def warn(message);raise 'power warning';end;end
begin;[1,2].repeated_permutation(9223372036854775807).size;rescue RuntimeError=>e;puts e.message;end

""", "cab6fe7379d218ee6ded915b2c83758aec7f22f223982d0a480225b69cdd4a1b"),
("native-power", """
[[],[1],[1,2],[1,2,3]].each{|a|[-9223372036854775808,-1,0,1,2,64,1000,9223372036854775807].each{|k|puts a.length,k,a.repeated_permutation(k).size}}

""", "c83ea090902b1ce74799bc74cebbe002eafee169ae16118f0dfb25ab6c9d9bd2"),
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
                result=$a.repeated_permutation(2)
                raise 'size' unless result.size==4
                n=0;old=nil
                result=result.each{|t|n=n+1;raise 'logical' unless t==[7,7] || t==[7,9] || t==[9,7] || t==[9,9];raise 'base' unless t.instance_of?(Array);raise 'metadata' if t.equal?($a);old=t;t<<19}
                raise 'return' unless result.equal?($a) && n==4
                n=0;$a.repeated_permutation(1){|t|n=n+1;raise 'single' unless t.length==1 && t.instance_of?(Array);t<<99}
                raise 'count' unless n==2
                n=0;$a.repeated_permutation(0){|t|n=n+1;raise 'empty' unless t.length==0 && t.instance_of?(Array);t<<99}
                raise 'zero' unless n==1
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                """, json);
            Assert.Same(backing, buffer.GetValue(source));
            Assert.Equal(slots, backing.Cast<object>().ToArray());
            foreach (var f in type.GetFields(Flags)) Assert.Equal(state[f.Name], f.GetValue(source));
        }
    }

 [Fact]
 public void CapacityIsCheckedAfterConversionAndBeforeEmptyGeneralTraversal()
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"""
   class K;def to_int;$events<<1;9223372036854775807;end;private :to_int;end
   [[],[1]].each{|a|$events=[];e=a.repeated_permutation(K.new);raise 'eager' unless $events.length==0
    begin;e.each{raise 'yield'};raise 'missing capacity';rescue ArgumentError=>x;raise 'native overflow' unless x.message=='malloc: possible integer overflow (9223372036854775807*8)';end
    raise 'convert' unless $events==[1]}
   begin;[].repeated_permutation(2147483648){raise 'yield'};raise 'missing capacity';rescue ArgumentError=>x;raise 'managed capacity' unless x.message=='array size too big';end
   a=[];raise 'negative' unless a.repeated_permutation(-9223372036854775808){raise 'yield'}.equal?(a)
   raise 'empty' unless a.repeated_permutation(2){raise 'yield'}.equal?(a)
   """,false);
 }
 [Fact]
 public void EveryPolicyRetainsItsAcceptedNumericValueAndAppendedCopyMapping()
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",Flags)!.GetValue(runtime)!;
  Run(runtime,"$enums=[[1].each,[1].bsearch,'a'.each_byte,'a'.each_char,[1].combination(1),[1].repeated_combination(1),[1].permutation(1),[1].repeated_permutation(1)]",false);
  string[] policies=["LiveCollection","Unsized","LiveStringBytes","LiveStringCharacters","ArrayCombination","ArrayRepeatedCombination","ArrayPermutation","ArrayRepeatedPermutation"];
  for(var i=0;i<policies.Length;i++)
  {
   Run(runtime,$"$e=$enums[{i}];$copy=$e.each(9);raise 'self' unless $e.each.equal?($e);raise 'nil' unless $copy.size.nil?",false);
   var e=Reference(globals["$e"]!);var c=Reference(globals["$copy"]!);var policy=e.GetType().GetProperty("SizePolicy",Flags)!;
   var original=policy.GetValue(e)!;Assert.Equal(policies[i],original.ToString());Assert.Equal(i,Convert.ToInt32(original));
   Assert.Equal(i<4?policies[i]:"Unsized",policy.GetValue(c)!.ToString());
  }
 }
 private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
