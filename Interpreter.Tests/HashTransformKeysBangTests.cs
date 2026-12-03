using System.Collections;
using System.Reflection;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashTransformKeysBangTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["basic", basic, "266846aa8c8189d4e7cb12001282d5456a473573132f74abea7c87d00bc2f895", json, optimize, exits];
            yield return ["conversion", conversion, "c7187c61ca7658fcb9020d62153c3527b68ff82dd1d76c85983a322ae9537bd7", json, optimize, exits];
            yield return ["mapping", mapping, "dc52eaeacd43e595bbdf1a2d89bccb964cfceb8159dcb1f41c74b05af97cd5ea", json, optimize, exits];
            yield return ["callbacks", callbacks, "829baa63a8f51f29cb22f7845496e6f504964c08ee95e07dae6e94b6bed7ddb9", json, optimize, exits];
            yield return ["control", control, "2ffa41ffa71f164cce0c0347958812b9ce6cc2947c0556c4752d75820e65d783", json, optimize, exits];
            yield return ["enumerator", enumerator, "d4eba4241b5617102b7415b0483445cb0aee45147ae54f3a20d4cb2f2936ca2d", json, optimize, exits];
            yield return ["metadata", metadata, "e7285aa70ac2dad90b361ba5176c79cd08103593cb2980a7422635702a3fe0be", json, optimize, exits];
            yield return ["dispatch", dispatch, "3807fb0b55fe5aff6f6796e8c3fb79e04965432b8e6f62e6684d8411dc3438de", json, optimize, exits];
            yield return ["bypass", bypass, "e65c907a1acf0bbb93f986de5c8ed28f5751828813e324d651b84f73b43084c9", json, optimize, exits];
            yield return ["strings", strings, "4c1068bb7e1b9b361466c8458178a9f067f888a8727d95628eb79d3add6761d9", json, optimize, exits];
            yield return ["collisions", collisions, "3a5cd3bee3e86ea8562f932082f194d873229eef3b296c1aa8f5f985700f2a03", json, optimize, exits];
            yield return ["outer", outer, "7890a5c1ffe8c344beadd04961f2931c4a505fd020d91814fb5a24667fcf1732", json, optimize, exits];
        }
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
    {
        Assert.NotEmpty(name);
        using var output=new StringWriter {NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,
            new RubyInterpreterOptions {OptimizeRootLambdaExits=exits});
        Run(runtime,source,json);
        Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer:IPlanOptimizer
    {
        public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;
    }
    private static void Run(RubyInterpreter runtime,string source,bool json)
    {using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
    private const string basic = """
h={a:1,b:nil,c:false,d:4};r=h.transform_keys!{|k|puts k;k==:a ? nil : k==:b ? false : :same};puts r.class,r.keys,r.values,h.keys,h.values,r.default,r.default_proc,r.compare_by_identity?
h={a:1,b:nil,c:false,d:4};puts h.transform_keys!({a:nil,b:false,c: :same,d: :same}){|k|raise 'hit'}.keys
puts h.transform_keys!({a: :new}).keys,h.transform_keys!({a: :new}){|k|puts 'miss',k;:other}.values
h={};40.times{|i|h[i]=i};h.delete(0);r=h.transform_keys!{|k|k==39 ? 1 : k};puts r.keys,r.values,h.length
x=Object.new;y=Object.new;h={x=>[],y=>[2]};r=h.transform_keys!({x=>y});puts r.length,r.values;r[y]<<7;puts h[y]
""";
    private const string conversion = """
class Map;def initialize(h);@h=h;end;def to_hash;puts 'convert';@h;end;private :to_hash;end
h={a:1,b:2};puts h.transform_keys!(Map.new({a: :z})).keys
puts({}.transform_keys!(Map.new({})).length)
[nil,false,true,1,[],Object.new].each do |x|;begin;{}.transform_keys!(x){raise 'block'};rescue TypeError=>e;puts e.message;end;end
[nil,false,true,1,[]].each do |x|;begin;{}.transform_keys!(Map.new(x)){raise 'block'};rescue TypeError=>e;puts e.message;end;end
class Changing;def to_hash;$h[:added]=17;{};end;private :to_hash;end
$h={};puts $h.transform_keys!(Changing.new).keys
begin;{}.transform_keys!(1,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
h={a:1};puts h.transform_keys!(a: :new).keys,h.transform_keys!(**{}).class
""";
    private const string mapping = """
h={a:1,b:2,c:nil,d:false};m=Hash.new{|a,b|raise 'default proc'};m[:a]=nil;m[:b]=false
class << m;def [](k);raise 'get';end;def default(k=nil);raise 'default';end;def to_hash;raise 'actual conversion';end;end
r=h.transform_keys!(m){|k|puts 'miss',k;:other};puts r.keys,r.values
h={'x'=>1,'y'=>2};a='x';m={}.compare_by_identity;m[a]=false;puts h.transform_keys!(m).keys
m={a: :first};h={a:1,b:2,c:3};r=h.transform_keys!(m){|k|m[:c]=:last;:middle};puts r.keys,r.values
""";
    private const string callbacks = """
h={a:1,b:2,c:3};r=h.transform_keys!{|k|puts k;if k==:a;h[:a]=17;h[:b]=19;h.delete(:c);end;k};puts r.keys,r.values,h.values
h={a:1,b:2};r=h.transform_keys!{|k|h.clear;k};puts r.keys,r.values,h.length;h[:after]=23;puts h.values
h={a:1,b:2};begin;h.transform_keys!{|k|h[:new]=17;k};rescue RuntimeError=>e;puts e.message;end;h[:after]=19;puts h.keys
h={a:1,b:2};begin;h.transform_keys!{|k|h.replace({z:1});k};rescue RuntimeError=>e;puts e.message;end;puts h.keys
h={a:1};begin;h.transform_keys!{|k|h.rehash;k};rescue RuntimeError=>e;puts e.message;end;h[:after]=7;puts h.keys
h={a:1,b:2};r=h.transform_keys!{|k|begin;h.transform_keys!{|x|h.delete(:b);x};ensure;puts k;end;k};puts r.keys,r.values;h[:after]=11;puts h.keys
""";
    private const string control = """
h={a:1,b:2};r=h.transform_keys!{|k|h[:a]=17;break 19 if k==:b;k};puts r,h.values;h[:after]=23;puts h.keys
h={a:1,b:2};begin;h.transform_keys!{|k|h[:a]=29;raise 'failure' if k==:b;k};rescue RuntimeError=>e;puts e.message;end;h[:after]=31;puts h.values
class C;def run(h);h.transform_keys!{|k|return 37 if k==:b;k};end;end
h={a:1,b:2};puts C.new.run(h);h[:after]=41;puts h.keys
f=->(h){h.transform_keys!{|k|return 43 if k==:b;k}};h={a:1,b:2};puts f.call(h);h[:after]=47;puts h.keys
h={a:1};i=0;r=h.transform_keys!{|k|i=i+1;redo if i==1;next nil};puts i,r.keys,r.values
h={[1,2]=>3};r=h.transform_keys!{|a,b,c|puts a,b,c;:done};puts r.values
""";
    private const string enumerator = """
h={a:1,b:2};e=h.transform_keys!;f=h.transform_keys!;puts e.class,e.size,e.each==e,e==f;h[:c]=3;puts e.size
r=e.each{|k|puts k;:same};puts r.keys,r.values,h.keys,e.size
x=e.each({a:nil});puts x.class,x.size;puts x.each{|k|false}.keys
y=e.each(1,2);begin;y.each{|k|k};rescue ArgumentError=>err;puts err.message;end
class << h
 def transform_keys!(x=17);puts 'late transform',x;yield :late;29;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :transform_keys!
end
puts e.size,e.each{|a,b|puts a,b;false},x.each{false}
""";
    private const string metadata = """
class Child<Hash;def initialize;@mark=17;super(19);end;def marker;@mark;end;end
h=Child.new;h[:a]=[];class << h;def special;23;end;end;r=h.transform_keys!{|k|k};puts r.class,r.default,r.default_proc==nil,r.compare_by_identity?,h.marker,h.default,h.special;r[:a]<<29;puts h[:a]
h=Hash.new{|a,b|raise 'proc'};h[:a]=false;r=h.transform_keys!({});puts r.values,r.default,r.default_proc==nil
h={}.compare_by_identity;a='x';b='x';h[a]=1;h[b]=2;r=h.transform_keys!({});puts r.compare_by_identity?,r.length,r.keys,r.values,h.length
def kw(**rest);rest.transform_keys!(a: :z);end;puts kw(a:17,b:19).keys
""";
    private const string dispatch = """
module Wrap;def transform_keys!(*args);puts 'wrap';super;end;end;class Child<Hash;prepend Wrap;end
h=Child.new;h[:a]=17;puts h.transform_keys!{|k|k}.values
class Child;private :transform_keys!;def hidden;transform_keys!({});end;end;puts h.hidden.values;begin;h.transform_keys!{};rescue NoMethodError;puts 'private';end
class << h;def transform_keys!(*args);23;end;end;puts h.transform_keys!
""";
    private const string bypass = """
h=Hash.new{|a,b|raise 'proc'};h['abc']=false;h[:keep]=17
class << h
 def each;raise 'each';end
 def each_pair;raise 'each_pair';end
 def keys;raise 'keys';end
 def values;raise 'values';end
 def [](k);raise 'get';end
 def default(k=nil);raise 'default';end
 def size;raise 'size';end
 def length;raise 'length';end
 def dup;raise 'dup';end
 def initialize_copy(x);raise 'copy';end
 def to_h;raise 'to_h';end
 def to_hash;raise 'to_hash';end
end
class Hash;def initialize;raise 'initialize';end;def []=(k,v);raise 'set';end;end
class String;def hash;raise 'hash';end;def eql?(v);raise 'base eql';end;end
r=h.transform_keys!({});puts r.fetch('abc'),r.fetch(:keep),r.default_proc==nil,h.transform_keys!.size
""";
    private const string strings = """
a='same';b='same';h={a:[],b:[2]};r=h.transform_keys!{|k|k==:a ? a : b};a<<'!';b<<'?';puts r.keys,r.values,a,b
a="a\xFFb";a.slice!(-2);h={a:1,b:2,c:3};r=h.transform_keys!{|k|k==:a ? a : k==:b ? 'ab' : 'ab'.b};puts r.keys,r.values
[false,true].each do |large|;h={};if large;9.times{|i|h[i]=i};h.clear;end;h[:x]=1;r=h.transform_keys!{|k|'abc'};q='abc';pair=r.assoc(q);q<<'!';puts pair[0].length;end
""";
    private const string collisions = """
h={a:1,b:2,c:3};puts h.transform_keys!({a: :b,b: :a}).keys,h.values
h={a:1,b:2,c:3};h.transform_keys!({a: :b,b: :c,c: :d});puts h.keys,h.values
h={a:1,b:2,c:3};h.transform_keys!({a: :x,b: :x,c: :x});puts h.keys,h.values
h={a:1,b:2,c:3};h.transform_keys!({});puts h.keys,h.values
h={a:1,b:2,c:3};h.transform_keys!(h);puts h.keys,h.values
h={a:1,b:2,c:3};h.transform_keys!{|k|h.clear if k==:a;h[:inserted]=17;k};puts h.keys,h.values
h={a:1,b:2,c:3};h.transform_keys!{|k|h.replace({z:19}) if k==:a;k};puts h.keys,h.values
h={a:1,b:2,c:3};h.transform_keys!{|k|h.rehash;k};puts h.keys,h.values
h={a:1,b:2};h.transform_keys!{|k|h.compare_by_identity;k};puts h.keys,h.values,h.compare_by_identity?
""";
    private const string outer = """
h={a:1,b:2};begin;h.each{|k,v|h.transform_keys!{|x|puts x;x}};rescue RuntimeError=>e;puts e.message;end;puts h.keys,h.values;h[:after]=17;puts h.keys
h={a:1,b:2};begin;h.each{|k,v|h.transform_keys!({a: :b,b: :a})};rescue RuntimeError=>e;puts e.message;end;puts h.keys,h.values
h={a:1,b:2};begin;h.each{|k,v|h.transform_keys!{|x|h.clear;x}};rescue RuntimeError=>e;puts e.message;end;puts h.keys,h.values;h[:after]=19;puts h.keys
h={a:1,b:2};h.transform_keys!{|k|h[:b]=29;k};puts h.keys,h.values
""";
    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static object Property(object value, string name) => value.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value)!;
    private static object? Field(object value, string name) => value.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value);
    private static void InstallKeys(RubyInterpreter runtime, bool json)
    {
        Run(runtime, "class Key<String;def hash;raise 'hash';end;end;$class=Key;$seed='abc'", json);
        var globals = Globals(runtime); var seed = Reference(globals["$seed"]!); var type = seed.GetType();
        var encoding = Property(seed, "Encoding");
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        foreach (var name in new[] { "a", "b", "c" })
        {
            var key = constructor.Invoke([Reference(globals["$class"]!), encoding, Encoding.UTF8.GetBytes(name)]);
            globals["$" + name] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public,
                null, [typeof(RubyObject)], null)!.Invoke(null, [key]);
        }
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void KeepsReceiverMetadataReferencesAndObservesStringsInNormalTracker(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        InstallKeys(runtime,json);
        var globals=Globals(runtime);
        var a=Reference(globals["$a"]!);
        var range=a.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
        foreach(var identity in new[]{false,true})
        foreach(var large in new[]{false,true})
        {
            Run(runtime,"class Child<Hash;def mark;@marker=[];end;end;$h=Child.new([]);$h.mark;$h[:old]=[];$old=$h[:old];class << $h;def marker;17;end;end",json);
            if(large)Run(runtime,"9.times{|i|$h[i]=i};9.times{|i|$h.delete(i)}",json);
            if(identity)Run(runtime,"$h.compare_by_identity",json);
            var h=Reference(globals["$h"]!);
            h.GetType().GetProperty("IsKeywordArguments")!.SetValue(h,true);
            var singleton=typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h);
            var ivars=typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h);
            var defaultValue=Reference(Property(h,"DefaultValue"));
            range.SetValue(a,Enum.Parse(range.FieldType,"Unknown"));
            Run(runtime,"$r=$h.transform_keys!{|k|$a}",json);
            Assert.Same(h,Reference(globals["$r"]!));
            Assert.Equal("Child",((RubyObject)h).Class.Name);
            Assert.Equal(identity,Property(h,"ComparesByIdentity"));
            Assert.True((bool)Property(h,"IsKeywordArguments"));
            Assert.Same(defaultValue,Reference(Property(h,"DefaultValue")));
            Assert.Same(singleton,typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
            Assert.Same(ivars,typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
            // Identity receiver insertion does not hash Strings. The private
            // normal tracker must nevertheless observe its current coderange.
            Assert.Equal("SevenBit",range.GetValue(a)!.ToString());
            var entry=((IEnumerable)Field(h,"entries")!).Cast<object>().Single();
            Assert.Same(a,Reference(Property(entry,"Key")));
            Assert.Same(Reference(globals["$old"]!),Reference(Property(entry,"Value")));
            Assert.Equal(0,Field(h,"checkedIterationDepth"));
            Assert.Equal(0,Field(h,"traversalDepth"));
            Assert.Null(Field(h,"checkedInsertionError"));
        }
        Run(runtime,"$h=Hash.new{|h,k|[]};$proc=$h.default_proc;$h[:a]=1;$h.transform_keys!{}",json);
        Assert.Same(Reference(globals["$proc"]!),Reference(Property(Reference(globals["$h"]!),"DefaultProc")));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void CapturesEveryValueBeforeMappingEqlAndReleasesCaptureGuard(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        InstallKeys(runtime,json);
        Run(runtime,"$h={$a=>[],b:[2]};$first=$h[$a];$second=$h[:b];$map={'a'=>:new};class << $a;def eql?(other);$h[:b]=[19];$h[:inserted]=[23];super;end;private :eql?;end;$r=$h.transform_keys!($map)",json);
        var globals=Globals(runtime);var h=Reference(globals["$h"]!);
        Run(runtime,"$actualfirst=$h[:new];$actualsecond=$h[:b]",json);
        Assert.Same(Reference(globals["$first"]!),Reference(globals["$actualfirst"]!));
        Assert.Same(Reference(globals["$second"]!),Reference(globals["$actualsecond"]!));
        Assert.Equal(0,Field(h,"checkedIterationDepth"));
        Assert.Equal(0,Field(h,"traversalDepth"));
        Assert.Null(Field(h,"checkedInsertionError"));
        Run(runtime,"$h[:after]=23",json);
    }
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedDispatchUsesCurrentVisibilityAndBody(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        Run(runtime,"$h={a:1}",json);
        using var prepared=runtime.PrepareBytecode("puts $h.transform_keys!({}).class",useJson:json);
        prepared.Execute();Run(runtime,"class Hash;def transform_keys!(*keys);23;end;end",json);prepared.Execute();
        Run(runtime,"class Hash;private :transform_keys!;end",json);
        Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Run(runtime,"class << $h;def transform_keys!(*keys);[];end;end",json);prepared.Execute();
        Assert.Equal("Hash\nInteger\nArray\n",output.ToString());
    }
}
