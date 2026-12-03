using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayBsearchIndexTests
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
a=[1,2,3,4,5,6,7];puts a.bsearch_index{|v|puts v;v>=4},a.bsearch_index{|v|v>9}.nil?,a.bsearch_index{|v|v>=1}
puts a.bsearch_index{|v|4-v},a.bsearch_index{|v|v==4 ? 0.0 : (v<4 ? 1.5 : -1.5)},a.bsearch_index{|v|99999999999999999999999},a.bsearch_index{|v|-99999999999999999999999},[].bsearch_index{raise 'empty'}.nil?
puts [[1,2]].bsearch_index{|x,y|puts x,y;true}
""", "7954e9452a34d7d10416f299e262087de877352f66e367f8c7313237261b360d"),
("live", """
a=[1,2,3,4,5];puts a.bsearch_index{|v|puts v;a.clear;true}.nil?,a.length
a=[1,2,3,4,5];puts a.bsearch_index{|v|puts v;a.replace([8,9]);false}.nil?,a
 a=[1,2,3];puts a.bsearch_index{|v|puts v;a<<4;a<<5;false}.nil?,a.length
 a=[1,2,3];puts a.bsearch_index{|v|a[1]=19;0},a
 a=[1,2,3];puts a.bsearch_index{|v|a.clear;0}.nil?
 a=[1,2,3,4,5];n=0;puts a.bsearch_index{|v|n=n+1;puts v;n==1 ? true : 1},n
""", "2c1ffbd50c4e8d10974377dde86c918bbcacd7e6226358f289d968d5baf4827f"),
("controls", """
a=[1,2,3];puts(a.bsearch_index{|v|break 17});puts a
puts a.bsearch_index{|v|next v>=2}
n=0;puts a.bsearch_index{|v|n=n+1;redo if n==1;true},n
def outer;[1,2,3].bsearch_index{|v|return 23};99;end;puts outer
puts(-> {[1,2,3].bsearch_index{|v|return 31};99}.call)
begin;a.bsearch_index{|v|a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts a.length,[7].bsearch_index{true}
""", "5087248bee3a8c932e5d25ea19ee176a478a3e6b72c4262f21961998d7fcfafa"),
("errors", """
[Object.new,'str',[],{},:sym].each{|x|begin;[1].bsearch_index{x};rescue TypeError=>e;puts e.message;end}
begin;[1].bsearch_index{0.0/0.0};rescue ArgumentError=>e;puts e.message;end
[0,1,2].each{|n|begin;[1].bsearch_index(1);rescue ArgumentError=>e;puts e.message;end}
begin;[1].bsearch_index(x:1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
puts [1].bsearch_index(**{}){true}
""", "407c156326596c01662d467011bab4edbcf9009bcb8222979eedc45dd3d9e8e4"),
("custom", """
class Choice<Numeric
 def initialize(v);@v=v;end
 def <=>(zero);puts zero;@v;end
 private :<=>
end
puts [7].bsearch_index{Choice.new(0.0)},[7].bsearch_index{Choice.new(-1.5)},[7].bsearch_index{Choice.new(1.5)}
class Sign
 def >(n);puts 'gt';false;end
 def <(n);puts 'lt';false;end
 private :>
 private :<
end
puts [7].bsearch_index{Choice.new(Sign.new)}
class Float;def >(n);puts 'override gt';false;end;def <(n);puts 'override lt';false;end;private :>;private :<;end
puts [7].bsearch_index{Choice.new(9.5)}
class PlainNumeric<Numeric;end
begin;[1].bsearch_index{PlainNumeric.new};rescue ArgumentError=>e;puts e.message;end
""", "417353876b51e4e9e60c0b3bb6266337dd8eb1a563e9bc15440d05955eb0ca60"),
("enumerator", """
a=[1,2,3];e=a.bsearch_index;puts e.class,e.size.nil?,e.each{|v|v>=2};a.replace([7,8]);puts e.each{true}
e=a.bsearch_index;class << a;def bsearch;puts 'current';yield 19;end;private :bsearch;end;puts e.each{|v|v+1},e.size.nil?
class Array;def each;raise 'each';end;def length;raise 'len';end;def [](n);raise 'index';end;end
puts [1,2,3].bsearch_index{|v|v>=2}
""", "1a92b608083e7396f516c348aaf0f36184513468ef3118638dedafd8b9db2098"),
("float-lookup", """
class N<Numeric;def <=>(n);0.0;end;end
class Numeric;def >(n);raise 'ancestor gt';end;def <(n);raise 'ancestor lt';end;end
puts [7].bsearch_index{N.new}
module FloatSign;def >(n);puts 'prepended gt';false;end;def <(n);puts 'prepended lt';false;end;private :>;private :<;end
class Float;prepend FloatSign;end
puts [7].bsearch_index{N.new}
""", "c12a74755dc4c0de3239bafd431a8b773de7cb0649d0bd97ca4048babd3f720a"),
("cmp-dispatch", """
module Cmp;def <=>(n);puts 'wrapper';super;end;end
class Integer;prepend Cmp;end;class Float;prepend Cmp;end
puts 1<=>2,1.5<=>1,[[1]]<=>[[2]]
class N<Numeric;def <=>(n);puts 'numeric';0;end;private :<=>;end
puts [7].bsearch_index{N.new}
class Float;def <=>(n);puts 'float override';0;end;private :<=>;end
puts [7].bsearch_index{1.5}
class Integer;def <=>(n);raise 'small integer bypass';end;end
puts [7].bsearch_index{0}
begin;1.5<=>1;rescue NoMethodError;puts 'private';end
""", "f027ebf20b6799a9adf58860b56562ab8d95c5142bb6213aa660b55ec6a7d74c"),
("index-survives-mutation", """
a=[10,20,30,40,50];puts a.bsearch_index{|v|puts v;a.clear;true},a.length
 a=[10,20,30];puts a.bsearch_index{|v|a.clear;0},a.length
 a=[10,20,30,40,50];n=0;puts a.bsearch_index{|v|n=n+1;puts v;n==1 ? true : 1},n
 a=[10,20,30];puts a.bsearch_index{|v|a.replace([7]);0};puts a.bsearch{|v|0}
 a=[10,20,30];puts a.bsearch_index{|v|puts v;a<<40;a<<50;false}.nil?,a.length
 a=[10,20,30,40,50];n=0;puts a.bsearch_index{|v|n=n+1;puts v;a.clear if n==1;false}.nil?,n
""", "2f221927d141c2fdc47a452f49b594dc296775ca3c0fe76f865da96c477b9502"),
("saved-own-name", """
a=[10,20,30];i=a.bsearch_index;b=a.bsearch
class << a
 def bsearch_index;puts 'new-index';yield 50;end
 def bsearch;puts 'new-value';yield 70;end
 private :bsearch_index
 private :bsearch
end
puts i.each{|v|v+1},b.each{|v|v+1},i.size.nil?,b.size.nil?
begin;a.bsearch_index{true};rescue NoMethodError;puts 'private';end
module IndexWrapper
 def bsearch_index;puts 'wrapper';super;end
end
class Array;prepend IndexWrapper;end
puts [10,20,30].bsearch_index{|v|v>=20}
class Array;def bsearch;raise 'bsearch forwarding';end;end
puts [10,20,30].bsearch_index{|v|v>=20}
""", "d15a94309c468fd22567416221f432eed3a55c3196527fb1e6cf9d551643e2f5")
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
                raise 'logical' unless $a.bsearch_index{true}==0 && $a.bsearch_index{0}==1 && $a.length==2
                raise 'nil' unless $a.bsearch_index{false}.nil?
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                raise 'enumerator' unless $a.bsearch_index.size.nil?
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
