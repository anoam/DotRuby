using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayCombinationTests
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
a=[1,1,2,3];[-1,0,1,2,4,5].each{|k|r=[];v=a.combination(k){|t|r<<t};puts k,r.length,v.equal?(a);r.each{|t|puts t.length,t}};a=[];puts(a.combination(0){|t|puts t.class,t.length}.equal?(a));puts [1,2].combination(1.9).size
""", "4f5a18d49f180d644476ba6b3790c0ed209235e42b0e4286bc1d4225c9aaba1d"),
("conversion-timing", """
class K
 def initialize;@n=0;end
 def to_int;@n=@n+1;puts @n;$a<<9;2;end
 private :to_int
end
$a=[1,2];k=K.new;e=$a.combination(k);puts $a.length;puts e.size,$a.length;puts e.size,$a.length;n=0;puts(e.each{|t|n=n+1}.equal?($a));puts n,$a.length
""", "1623a3f75b11ec83d78b89cb05f12e63008ba8a381d47508c0693b85eaeea931"),
("original-argument", """
class K
 def initialize;@k=1;end
 def set(k);@k=k;end
 def to_int;puts 'convert';@k;end
end
a=[1,2,3];k=K.new;e=a.combination(k);k.set(2);puts e.size;puts(e.each{|t|puts t}.equal?(a));k.set(0);puts e.size;e.each{|t|puts t.length};k.set(-1);puts e.size;k.set(4);puts e.size
""", "53a7c5abfe53a8e2c7fcc2adbecabb4ee38bae787ecd4b8a1dc400ab85cd9821"),
("size-before-convert", """
class K
 def initialize;@n=0;end
 def to_int;@n=@n+1;if @n==2;$a.clear;end;2;end
end
$a=[1,2,3,4];e=$a.combination(K.new);puts e.size,$a.length,e.size
class Z;def to_int;$b<<9;0;end;end
$b=[];e=$b.combination(Z.new);puts e.size,$b.length;e.each{|t|puts t.length};puts $b.length
""", "c5cbccccc1755ab63c602ed374efeb5ba1e2d0a862610ff09bb1658dff7e6e75"),
("mutation", """
a=[1,2];r=[];puts(a.combination(1){|t|r<<t;a<<3 if r.length==1}.equal?(a));r.each{|t|puts t};a=[1,2,3,4];r=[];a.combination(2){|t|r<<t;a.replace([9]) if r.length==1};r.each{|t|puts t};puts a;a=[[1],[2],[3]];old=nil;n=0;a.combination(2){|t|n=n+1;puts t.equal?(old),t[0][0],t[1][0],t.class;old=t;if n==1;a.clear;t[0][0]=7;t<<99;end};puts n,a.length
""", "15b08cf9ee365afb9ce7d641c9b454aa9702bdf3edafc2427b99baa37bcc6984"),
("controls", """
a=[1,2,3];puts(a.combination(2){|t|break 17});n=0;puts(a.combination(2){|t|n=n+1;next 9}.equal?(a));puts n;n=0;a.combination(0){|t|n=n+1;redo if n==1};puts n
def outer;[1,2].combination(1){|t|return 23};99;end;puts outer;puts(-> {[1,2].combination(2){|t|return 31};99}.call)
begin;a.combination(2){|t|a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts a.length,[7].combination(1).size
""", "85c3913500660ec69a0fe819b4400b77ff69096b3c157d2d9a72cd17b718b030"),
("errors", """
[nil,true,false,'s',{},:s].each{|v|begin;[].combination(v);rescue TypeError=>e;puts e.message;end};class C;def to_int;nil;end;private :to_int;end;begin;[].combination(C.new);rescue TypeError=>e;puts e.message;end
[[],[1,2]].each{|args|begin;[1].combination(*args);rescue ArgumentError=>e;puts e.message;end};begin;[].combination(9223372036854775808);rescue RangeError=>e;puts e.message;end;begin;[].combination(-9223372036854775809);rescue RangeError=>e;puts e.message;end
class Bad;def to_int;raise 'conversion';end;end;begin;[].combination(Bad.new){raise 'block'};rescue RuntimeError=>e;puts e.message;end;puts [].combination(0).size
""", "dc7f883582ba0da573e1d8bd6e1b064547fc7529c06f24c1f488fbbd39486b39"),
("enumerator-copy-dispatch", """
a=[1,2,3];e=a.combination(2);class << e;def seed;@tag=17;end;def tag;@tag;end;def marker;19;end;end;e.seed;c=e.each(4);puts e.each.equal?(e),c.equal?(e),c.class,c.size,e.size;class Enumerator;def tag;@tag;end;end;puts c.tag;begin;c.marker;rescue NoMethodError;puts 'dropped';end;begin;c.each{|t|puts t};rescue ArgumentError=>x;puts x.message;end
class Array;def combination(*args);puts args;yield [9];23;end;private :combination;end;puts(e.each{|t|puts t});puts e.size
""", "01e69a791920230c7f7fb653a52b7d4595bd23ab2a49ef270b1c86e87ed3abd1"),
("cardinality-recursion", """
a=[];100.times{|i|a<<i};puts a.combination(50).size;a<<100;puts a.combination(50).size;a=[1,2,3];n=0;a.combination(2){|t|n=n+1;puts(a.combination(2){|u|break 19})};puts n;a=[];a<<a;a.combination(1){|t|puts t[0].equal?(a)}
class Array;def each;raise 'each';end;def length;raise 'length';end;def [](i);raise 'index';end;end
puts [1,2,3].combination(2).size;[1,2].combination(2){|t|puts t}
""", "2075933c3268b9fb5e2ae9b79a44d7ab8c0195e20f7c64c0590fa57b9365218c")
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
                result=$a.combination(2)
                raise 'size' unless result.size==1
                n=0;old=nil
                result=result.each{|t|n=n+1;raise 'logical' unless t==[7,9];raise 'base' unless t.instance_of?(Array);raise 'metadata' if t.equal?($a);old=t;t<<19}
                raise 'return' unless result.equal?($a) && n==1
                n=0;$a.combination(1){|t|n=n+1;raise 'single' unless t.length==1 && t.instance_of?(Array);t<<99}
                raise 'count' unless n==2
                n=0;$a.combination(0){|t|n=n+1;raise 'empty' unless t.length==0 && t.instance_of?(Array);t<<99}
                raise 'zero' unless n==1
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                """, json);
            Assert.Same(backing, buffer.GetValue(source));
            Assert.Equal(slots, backing.Cast<object>().ToArray());
            foreach (var f in type.GetFields(Flags)) Assert.Equal(state[f.Name], f.GetValue(source));
        }
    }

 private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
