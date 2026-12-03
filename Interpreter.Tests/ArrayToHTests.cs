using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayToHTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        foreach (var item in cases)
            yield return [item.Name, item.Source, item.Expected, json, optimize, exits];
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        Run(runtime, source, json);
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    private static void Run(RubyInterpreter runtime, string source, bool json)
    { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }

    private static readonly (string Name, string Source, string Expected)[] cases =
    [
        ("basic", """
a=[[:a,1],[:b,2],[:a,3]];h=a.to_h;puts h.class,h.keys,h.values,h.default,h.default_proc,h.compare_by_identity?,h.equal?(a.to_h)
puts [].to_h.class
x=[];a=[[:x,x],[:y,x]];h=a.to_h;h[:x]<<7;puts x,h[:y].equal?(x)
x=Object.new;y=Object.new;h=[[x,1],[y,2],[x,3],[nil,4],[false,5],[true,6],[99999999999999999999,7]].to_h;puts h.length,h[x],h[y],h[nil],h[false],h[true],h[99999999999999999999]
a=[1,2,3];h=a.to_h{|v|[v,v+10]};puts h.keys,h.values
[[1,2],[3,4]].to_h{|one|puts one.class,one.length;one}
[[1,2]].to_h{|one,two,three|puts one,two,three;[one,two]}
""", "35d786e5dd29deec70ccb0c7cbe509319c44119c727634ecef6a93daeb7ff883"),
        ("conversion", """
class Pair;def initialize(x);@x=x;end;def to_ary;puts 'convert';@x;end;private :to_ary;end
puts [Pair.new([:x,17])].to_h.values
pair=[:x,19];class << pair;def to_ary;raise 'to_ary';end;def length;raise 'length';end;def size;raise 'size';end;def [](i);raise 'index';end;end
puts [pair].to_h.keys,[pair].to_h.values
[Object.new,nil,false,true,7,'str'].each{|x|begin;[[:ok,1],x].to_h;rescue TypeError=>e;puts e.message;end}
[nil,false,7,'str',{}].each{|x|begin;[[:ok,1],Pair.new(x)].to_h;rescue TypeError=>e;puts e.message;end}
[[],[1],[1,2,3]].each{|x|begin;[[:ok,1],Pair.new(x)].to_h;rescue ArgumentError=>e;puts e.message;end}
class Pair;def to_ary;raise 'convert failure';end;end
begin;[Pair.new(nil)].to_h;rescue RuntimeError=>e;puts e.message;end
begin;[1,2].to_h{|x|x};rescue TypeError=>e;puts e.message;end
""", "8d7910e21772d3ccbe01faba985c10f2b93a14c8c3228906a79c1a406854d320"),
        ("live", """
a=[1,2];h=a.to_h{|v|a<<3 if v==1;[v,v+10]};puts h.keys,h.values,a
$a=[1,2,3];h=$a.to_h{|v|$a.clear;[v,v]};puts h.keys,h.values,$a.length
$a=[1,2,3];h=$a.to_h{|v|$a.replace([8,9]) if v==1;[v,v]};puts h.keys,h.values,$a
class Pair
 def initialize(k);@k=k;end
 def to_ary
  $a[1]=Pair.new(7) if @k==1
  $a<<Pair.new(9) if @k==7
  [@k,@k+10]
 end
 private :to_ary
end
$a=[Pair.new(1),Pair.new(2)];h=$a.to_h;puts h.keys,h.values,$a.length
class Pair;def to_ary;$a.clear;[@k,@k];end;end
$a=[Pair.new(1),Pair.new(2)];puts $a.to_h.keys,$a.length
""", "8e83e279d318143edcfdb27c71a0f49561852e9bbc5bcb37c9afae2df7f18991"),
        ("controls", """
a=[1,2];puts(a.to_h{|v|break 17});puts a
h=a.to_h{|v|next [v,v+10]};puts h.keys,h.values
n=0;h=[1].to_h{|v|n=n+1;redo if n==1;[v,n]};puts h.values,n
$a=[1,2];def outer;$a.to_h{|v|$a.clear;return 23};end;puts outer,$a.length
$a=[1,2];begin;$a.to_h{|v|$a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts $a.length,[[1,2]].to_h[1]
puts(-> { [1,2].to_h{|v|return 31};99 }.call)
""", "be9d0d9b0fbaabf33b51b97e3b1232b7d8f24132f15c4af9fdd8c278a2561aad"),
        ("strings", """
key='abc';a=[[key,1],[key,2]];h=a.to_h;key<<'!';puts h.keys,h.values,h['abc'],h[key]
a='same';b='same';h=[[a,1],[b,2],['last',3]].to_h;puts h.keys,h.values,h.keys[0].equal?(a)
k="a\xFFb";k.slice!(-2);h=[[k,7],['ab'.b,9]].to_h;puts h.keys,h.values
class String;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end
puts [['same',1],['same',2]].to_h.values
""", "480ab962f505aa0114cdd046f7f047293ef239fcf504588e8e4e6096dc3f1a60"),
        ("eql_mutation", """
$q='same';$pair=nil;$a=[1,2,3,4,5,6,7,8,9]
class << $q;def eql?(v);puts 'eql';$pair[1]=999;$a[2]=17;$a<<19;super;end;private :eql?;end
h=$a.to_h{|v|$pair=[v==2 ? $q : (v==1 ? 'same' : v),v];$pair};puts h.keys,h.values,$a
class << $q;def eql?(v);puts 'clear';$a.clear;super;end;end
$a=[1,2,3,4,5,6,7,8,9];h=$a.to_h{|v|[v==2 ? $q : (v==1 ? 'same' : v),v]};puts h.keys,h.values,$a.length
class << $q;def eql?(v);$a.clear;raise 'eql failure';end;end
$a=[1,2,3,4,5,6,7,8,9];begin;$a.to_h{|v|[v==2 ? $q : (v==1 ? 'same' : v),v]};rescue RuntimeError=>e;puts e.message;end;puts $a.length,[[1,2]].to_h[1]
""", "a5fe97edc8b73312ffbe68ed5654b0be48c340d32560542f46b634b69728c78b"),
        ("bypass_dispatch", """
a=[[:a,7],[:b,11]]
class << a;def each;raise 'each';end;def to_a;raise 'to_a';end;def to_ary;raise 'to_ary';end;def [](x);raise 'index';end;def length;raise 'length';end;end
class Hash;def initialize;raise 'initialize';end;def []=(k,v);raise 'set';end;end
puts a.to_h.keys,a.to_h.values
module Wrapper;def to_h;puts 'wrapper';super;end;end
class Array;prepend Wrapper;end
puts a.to_h{|v|v}.values
begin;a.to_h(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;a.to_h(1,2);rescue ArgumentError=>e;puts e.message;end
begin;a.to_h(x:1);rescue ArgumentError=>e;puts e.message;end
puts a.to_h(**{}).keys
class Array;private :to_h;def hidden;to_h;end;end
puts a.hidden.values
begin;a.to_h;rescue NoMethodError;puts 'private';end
class << a;def to_h;23;end;end;puts a.to_h
""", "b3e762e6af1cc1606e2d0db7ed7a723395687870e74a89aaca6f8adcd473f72e"),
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
        Run(runtime, "$a=[[:x,7],[:y,9]];$a<<[:stale,99];$a.pop;class Child<Array;end;$child=Child", json);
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
                $h=$a.to_h;$second=$a.to_h
                raise 'result' unless $h.instance_of?(Hash) && !$h.equal?($second)
                raise 'logical' unless $h.keys==[:x,:y] && $h.values==[7,9] && $a.length==2
                raise 'defaults' unless $h.default.nil? && $h.default_proc.nil? && !$h.compare_by_identity?
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                begin;$h.marker;raise 'copied singleton';rescue NoMethodError;end
                $h[:x]=31;raise 'source write' unless $a[0][1]==7
                """, json);
            Assert.Same(backing, buffer.GetValue(source));
            Assert.Equal(slots, backing.Cast<object>().ToArray());
            foreach (var f in type.GetFields(Flags)) Assert.Equal(state[f.Name], f.GetValue(source));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedDispatchUsesCurrentMethodVisibilityAndSingleton(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$a=[[:x,7]]", json);
        using var prepared = runtime.PrepareBytecode("puts $a.to_h.class", useJson: json);
        prepared.Execute(); Run(runtime, "class Array;def to_h;17;end;end", json); prepared.Execute();
        Run(runtime, "class Array;private :to_h;end", json); Assert.Throws<RubyRaisedException>(() => prepared.Execute());
        Run(runtime, "class << $a;def to_h;[];end;end", json); prepared.Execute();
        Assert.Equal("Hash\nInteger\nArray\n", output.ToString());
    }

    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
