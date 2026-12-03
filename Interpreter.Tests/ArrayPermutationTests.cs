using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayPermutationTests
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
a=[1,1,2,3];[-1,0,1,2,4,5].each{|k|r=[];v=a.permutation(k){|t|r<<t};puts k,r.length,v.equal?(a);r.each{|t|puts t.length,t}};a=[];puts(a.permutation(0){|t|puts t.class,t.length}.equal?(a));puts [1,2].permutation(1.9).size
""", "61f62ea70a3af4895f7d4c282e0256f019c68592844487277e04dc9fd2d833ac"),
("conversion-timing", """
class K
 def initialize;@n=0;end
 def to_int;@n=@n+1;puts @n;$a<<9;2;end
 private :to_int
end
$a=[1,2];k=K.new;e=$a.permutation(k);puts $a.length;puts e.size,$a.length;puts e.size,$a.length;n=0;puts(e.each{|t|n=n+1}.equal?($a));puts n,$a.length
""", "aed756ec4a54b7d39f8ceb3f44d0347b6d844cda4be9a00e542cb9bee51ecd2f"),
("original-argument", """
class K
 def initialize;@k=1;end
 def set(k);@k=k;end
 def to_int;puts 'convert';@k;end
end
a=[1,2,3];k=K.new;e=a.permutation(k);k.set(2);puts e.size;puts(e.each{|t|puts t}.equal?(a));k.set(0);puts e.size;e.each{|t|puts t.length};k.set(-1);puts e.size;k.set(4);puts e.size
""", "287ec724c2b2c92d344c329d15788ff6719df718050e0a66bb4c0b41d86db411"),
("size-before-convert", """
class K
 def initialize;@n=0;end
 def to_int;@n=@n+1;if @n==2;$a.clear;end;2;end
end
$a=[1,2,3,4];e=$a.permutation(K.new);puts e.size,$a.length,e.size
class Z;def to_int;$b<<9;0;end;end
$b=[];e=$b.permutation(Z.new);puts e.size,$b.length;e.each{|t|puts t.length};puts $b.length
""", "18f508fc6622595686ebe2af8e86af60595e655ef4fb60e987ec27268b4e9bfe"),
("mutation", """
a=[1,2];r=[];puts(a.permutation(1){|t|r<<t;a<<3 if r.length==1}.equal?(a));r.each{|t|puts t};a=[1,2,3,4];r=[];a.permutation(2){|t|r<<t;a.replace([9]) if r.length==1};r.each{|t|puts t};puts a;a=[[1],[2],[3]];old=nil;n=0;a.permutation(2){|t|n=n+1;puts t.equal?(old),t[0][0],t[1][0],t.class;old=t;if n==1;a.clear;t[0][0]=7;t<<99;end};puts n,a.length
""", "16c861c7742399142057b3833041c6a5096aba68bf3c901a9e547551ef585db2"),
("controls", """
a=[1,2,3];puts(a.permutation(2){|t|break 17});n=0;puts(a.permutation(2){|t|n=n+1;next 9}.equal?(a));puts n;n=0;a.permutation(0){|t|n=n+1;redo if n==1};puts n
def outer;[1,2].permutation(1){|t|return 23};99;end;puts outer;puts(-> {[1,2].permutation(2){|t|return 31};99}.call)
begin;a.permutation(2){|t|a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts a.length,[7].permutation(1).size
""", "dfafd19ec8695405a739733656d9dbde0f25fe389431b30121a04879c738372f"),
("errors", """
[true,false,'s',{},:s].each{|v|e=[].permutation(v);puts e.class;begin;e.each{|t|raise 'yield'};rescue TypeError=>x;puts x.message;end;begin;e.size;rescue TypeError=>x;puts x.message;end}
class C;def to_int;nil;end;private :to_int;end;e=[].permutation(C.new);puts e.class;begin;e.each{|t|raise 'yield'};rescue TypeError=>x;puts x.message;end
[9223372036854775808,-9223372036854775809].each{|k|e=[].permutation(k);puts e.class;begin;e.each{|t|raise 'yield'};rescue RangeError=>x;puts x.message;end;begin;e.size;rescue RangeError=>x;puts x.message;end}
class Bad;def to_int;raise 'conversion';end;end;e=[].permutation(Bad.new);puts e.class;begin;e.each{|t|raise 'block'};rescue RuntimeError=>x;puts x.message;end;puts [].permutation(0).size
""", "dd6fa7d6e6b860bf16b377ed2967e883a60bddc4ddb4cdbcd0d59cb2561348b2"),
("enumerator-copy-dispatch", """
a=[1,2,3];e=a.permutation(2);class << e;def seed;@tag=17;end;def tag;@tag;end;def marker;19;end;end;e.seed;c=e.each(4);puts e.each.equal?(e),c.equal?(e),c.class,c.size,e.size;class Enumerator;def tag;@tag;end;end;puts c.tag;begin;c.marker;rescue NoMethodError;puts 'dropped';end;begin;c.each{|t|puts t};rescue ArgumentError=>x;puts x.message;end
class Array;def permutation(*args);puts args;yield [9];23;end;private :permutation;end;puts(e.each{|t|puts t});puts e.size
""", "4faa09b6dd764a1b7230f1055e530b25371fa5aa9b05779c3bfe6a15075b2203"),
("cardinality-recursion", """
a=[];100.times{|i|a<<i};puts a.permutation(50).size;a<<100;puts a.permutation(50).size;a=[1,2,3];n=0;a.permutation(2){|t|n=n+1;puts(a.permutation(2){|u|break 19})};puts n;a=[];a<<a;a.permutation(1){|t|puts t[0].equal?(a)}
class Array;def each;raise 'each';end;def length;raise 'length';end;def [](i);raise 'index';end;end
puts [1,2,3].permutation(2).size;[1,2].permutation(2){|t|puts t}
""", "ba5ee4c2263290022699acb0c81cf4bc2530e8d58797f884d9365c9142154554"),
("defaults-and-arity", """
a=[1,2,3];[[],[nil],[2],[1,2],[nil,2]].each{|args|e=a.permutation(*args);puts e.class;begin;puts e.size;rescue TypeError=>x;puts x.message;end;begin;n=0;puts(e.each{|t|n=n+1}.equal?(a));puts n;rescue ArgumentError=>x;puts x.message;end};puts [].permutation.size,[].permutation(nil){|t|puts t.length}.length
class C;def to_int;puts 'converted';1;end;end;e=a.permutation(C.new,9);puts 'made';puts e.size;begin;e.each{|t|puts t};rescue ArgumentError=>x;puts x.message;end;puts a.permutation(nil){|t|break 17}
""", "c3ffb753976a4cd44e5c1e3e16026eb2381c8d1c735cbc1d75a7012e707b94e9"),
("deferred-original-arguments", """
class K;def initialize;@k=2;end;def set(k);@k=k;end;def to_int;puts 'conversion';@k;end;end
a=[1,2,3];k=K.new;e=a.permutation(k,7,8);puts e.class;puts e.size;k.set(1);puts e.size;class Array;def permutation(*args);puts args.length,args[1],args[2];yield args[0];31;end;private :permutation;end;puts(e.each{|v|puts v.equal?(k)});puts e.size
""", "6b4f793d9f16c31ef5ebf8a0fcba7810ff4dcc80adf2bca29fa251ad7149bfc9")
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
                result=$a.permutation(2)
                raise 'size' unless result.size==2
                n=0;old=nil
                result=result.each{|t|n=n+1;raise 'logical' unless t==[7,9] || t==[9,7];raise 'base' unless t.instance_of?(Array);raise 'metadata' if t.equal?($a);old=t;t<<19}
                raise 'return' unless result.equal?($a) && n==2
                n=0;$a.permutation(1){|t|n=n+1;raise 'single' unless t.length==1 && t.instance_of?(Array);t<<99}
                raise 'count' unless n==2
                n=0;$a.permutation(0){|t|n=n+1;raise 'empty' unless t.length==0 && t.instance_of?(Array);t<<99}
                raise 'zero' unless n==1
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                """, json);
            Assert.Same(backing, buffer.GetValue(source));
            Assert.Equal(slots, backing.Cast<object>().ToArray());
            foreach (var f in type.GetFields(Flags)) Assert.Equal(state[f.Name], f.GetValue(source));
        }
    }

 [Fact]
 public void HugeOutOfRangeSizeAndIterationUseZeroBranchAfterConversion()
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"a=[1,2];e=a.permutation(9223372036854775807);raise 'size' unless e.size==0;raise 'return' unless e.each{raise 'yield'}.equal?(a);raise 'negative' unless a.permutation(-9223372036854775808).size==0;raise 'empty' unless [].permutation.size==1",false);
 }
 private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
