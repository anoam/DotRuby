using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayProductTests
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
a=[1,2];b=[3,4];r=a.product(b,[5,6]);puts r.length,r[0],r[3],r[7],r.class,r.equal?(a),r[0].equal?(r[1]);puts a.product.length,a.product[0],a.product[1];puts [].product.length,a.product([]).length;puts(a.product(b){|x,y|puts x,y}.equal?(a));puts([].product{raise 'empty'}.class)
""", "84a415eee8e13053a89c996921b752e46a74186a948226e99a407b0e267f9c68"),
("conversions", """
class C
 def initialize(n,a);@n=n;@a=a;end
 def to_ary;puts @n;@a;end
 private :to_ary
end
a=[1,2];b=[3];class Later
 def to_ary;$a.replace([7]);$b<<4;[8];end
 private :to_ary
end
$a=a;$b=b;puts(a.product(C.new('first',b),Later.new){|t|puts t}.equal?(a));puts [].product(C.new('empty',[]),C.new('after',[])).length;puts [1].product(**{}).length
""", "df4df9da5c7e0b84c35e051dcabddbd2277c2bc2b01ce6a3fa7c31073c49ea26"),
("errors", """
[nil,true,false,7,'s',{},:s].each{|v|begin;[].product(v){raise 'block'};rescue TypeError=>e;puts e.message;end}
class C;def to_ary;nil;end;private :to_ary;end
begin;[].product(C.new);rescue TypeError=>e;puts e.message;end
class Bad;def to_ary;puts 'convert';raise 'conversion';end;end
begin;[].product([],Bad.new){raise 'yield'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end
begin;[1].product(x:1);rescue TypeError=>e;puts e.message;end
""", "1be0d27bb5b6a6a90746934771cee30063e716ef4e1e49bcfee3296cf80af2e2"),
("snapshots", """
a=[[1],[2]];b=[[3],[4]];n=0;old=nil;r=a.product(b){|t|n=n+1;puts t[0][0],t[1][0],t.equal?(old);old=t;if n==1;a.replace([[8]]);b.clear;t[0][0]=9;t[1][0]=7;t<<99;end};puts r.equal?(a),n,a,b.length
""", "13948c144a85f08cf8662e69edd8747407bcf1dacbe477f9262848aa453e37fb"),
("controls", """
a=[1,2];puts(a.product([3]){|t|break 17});n=0;puts(a.product{|t|n=n+1;next 9}.equal?(a));puts n;n=0;puts(a.product{|t|n=n+1;redo if n==1}.equal?(a));puts n
def outer;[1].product{|t|return 23};99;end;puts outer;puts(-> {[1].product{|t|return 31};99}.call)
begin;a.product{|t|a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts a.length,[7].product.length
""", "83e57bb3485d003216032fd340fdb610ac6be4b3a9bf083517ded5a40e3372f0"),
("recursion-bypass", """
a=[1,2];n=0;puts(a.product{|t|n=n+1;puts a.product([3]).length;puts(a.product{|u|break 19})}.equal?(a));puts n
class Array;def to_ary;raise 'override to_ary';end;def each;raise 'each';end;def length;raise 'length';end;def [](i);raise 'index';end;end
puts [1].product([2]);puts([1].product([2]){|t|puts t}.class)
""", "790ca281c919b762825b0b82770356270b0a7aedb732cb542ed3ebff8c8f0fbc"),
("cardinality", """
a=[0,1];args=[];32.times{args<<a};args<<[];puts a.product(*args).length;args=[];63.times{args<<a};args<<[];begin;a.product(*args);rescue RangeError=>e;puts e.message;end;puts(a.product(*args){raise 'empty'}.equal?(a));args=[];63.times{args<<a};puts(a.product(*args){|t|break t.length})
""", "bbc4e1c0f74277ff139927c4da9be39fe3839d356ec2c97cbee9e359435a776d"),
("dispatch-payload", """
a=[1,2];p=[3];r=a.product([p]);puts r[0][1].equal?(p),r[1][1].equal?(p);p<<4;puts r[0][1];a=[];a<<a;r=a.product;puts r[0][0].equal?(a)
module Wrap;def product(*args);puts 'wrapped';super;end;end
class Array;prepend Wrap;end
puts [1].product([2]);a=[3];class << a;def product;puts 'singleton';19;end;end;puts a.product
class Array;private :product;end
begin;[1].product;rescue NoMethodError;puts 'private';end
""", "3d16edcce616f9fc1207e12c3e807858d74082a631b925df8861e5cc40f79bff")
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
                r=$a.product([3,4])
                raise 'logical' unless r.length==4 && r[0]==[7,3] && r[3]==[9,4] && $a.length==2
                raise 'base' unless r.instance_of?(Array) && r[0].instance_of?(Array)
                raise 'tuple identity' if r[0].equal?(r[1]) || r.equal?($a)
                r<<17;r[0]<<19
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                n=0;result=$a.product([1]){|t|n=n+1;raise 'tuple class' unless t.instance_of?(Array);t<<99}
                raise 'block' unless result.equal?($a) && n==2
                """, json);
            Assert.Same(backing, buffer.GetValue(source));
            Assert.Equal(slots, backing.Cast<object>().ToArray());
            foreach (var f in type.GetFields(Flags)) Assert.Equal(state[f.Name], f.GetValue(source));
        }
    }

 [Fact]
 public void ManagedCapacityIsCheckedAfterNativeLengthScan()
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"a=[0,1];args=[];32.times{args<<a};begin;a.product(*args);raise 'missing capacity';rescue ArgumentError=>e;raise 'message' unless e.message=='array size too big';end",false);
 }
 private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
