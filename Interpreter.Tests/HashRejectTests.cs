using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashRejectTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        {
            yield return ["basic", basic, "0e63304d1485e31cbd974af59027d03fd6e91203cd2a5c8b2bbd82bf0fb69b46", false, json, optimize, exits];
            yield return ["arity", arity, "4de36b9b8f7680eafee6cac99af3d1a9c1f3b3917343fea84f59542d603b5f0f", false, json, optimize, exits];
            yield return ["binding", binding, "c12b639616fa402786e17947e8d3299d8d1db6c6ffc9807d21ebd30a3949a8c4", false, json, optimize, exits];
            yield return ["control", control, "c7f10eb1e3bd8ff6bd84bc7d911bba410644170668e02101f7a9086ccef9a02b", false, json, optimize, exits];
            yield return ["copied", copied, "ab7f47a3859b5fb54f5aa2a1ee4767c51a1c03ba6039a59c282cb0e9a3fb114f", false, json, optimize, exits];
            yield return ["bangmutations", bangmutations, "02deabaf74b12f0c2640caebca5f09ae0fda1cc5ddc3ba8ad29dfe601d665941", false, json, optimize, exits];
            yield return ["guards", guards, "d21d12025110f0c1d240ad40881c9f25b5bf320299993d1edfcf3195c6fff30b", false, json, optimize, exits];
            yield return ["enumerator", enumerator, "0f5ac40dd523cea72545571ffa0a84d1d8a4685150d3a7679c69ce7c29f3702f", false, json, optimize, exits];
            yield return ["dispatch", dispatch, "e941bbf824558a5c09aff20d4cdd07067f3641a18a327fa9a8ae233946e2af85", false, json, optimize, exits];
            yield return ["bypass", bypass, "659c17ccfb5869cd2ecdf28b1108fc81c496f26026f6909ed18b7164b97c8538", false, json, optimize, exits];
            yield return ["phases", phases, "70789cd4caddb30603fef3e3057bc5b2e0e616ecbd55159fc523ada0588ac88b", false, json, optimize, exits];
            yield return ["retained", retained, "dbb18525a6749615fe9e8752af631544bc8c9ca8c27b679f61ac2e211b49682c", true, json, optimize, exits];
        }
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool retainedKeys, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        if (retainedKeys) InstallKeys(runtime, json);
        Run(runtime, source, json);
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
    private static void Run(RubyInterpreter runtime, string source, bool json)
    { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
    private const string retained = """
[false,true].each do |large|
 $a.slice!(0,99);$a<<'a';$b.slice!(0,99);$b<<'b'
 h={};if large;9.times{|i|h[i]=i};h.clear;end
 h[$a]=[7];h[$b]=[19];$b.slice!(0);$b<<'a'
 r=h.reject{|k,v|puts k,v;false};puts h.length,r.length,r[$b].class
 r.keys[0]<<'x';puts $a,r.keys,h.keys
 r.rehash;puts r.length,r.keys,r.values,h.length
end
""";
    private const string basic = """
[{}, {a:nil}, {a:false,b:0,c:'',d:[],e:{}}, {nil=>7,false=>nil,a:false,b:9}].each do |h|
 r=h.reject{|k,v|puts k,v;v};puts r.class,r.keys,r.values,h.keys
 r[:proof]=17;puts h.delete(:proof),r.delete(:proof)
 r=h.reject!{|k,v|v};puts r.class,h.keys,h.values
 puts h.reject!{false}.class
end
h={a:false,b:nil,c:true,d:0,e:Object.new};puts h.reject{|k,v|v}.keys;puts h.reject!{|k,v|v}.keys
""";
    private const string arity = """
h={a:1};begin;h.reject(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.reject!(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.reject(a:1);rescue ArgumentError=>e;puts e.message;end
begin;h.reject!(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.reject(**{}).class,h.reject!(**{}).class,h.keys
""";
    private const string binding = """
h={a:[1,2],b:false};h.reject{|one|puts one.class,one;false};h.reject!{|a,b,c|puts a,b,c;false};h.reject{puts 'none';false}
h={a:1,b:2};r=h.reject{|k,v|next k==:a};puts r.keys,h.keys
h={a:1};i=0;r=h.reject{|k,v|i=i+1;h[k]=9;redo if i==1;puts k,v;false};puts i,r.values,h.values
h={a:1};i=0;r=h.reject!{|k,v|i=i+1;h[k]=9;redo if i==1;puts k,v;false};puts i,r.class,h.values
""";
    private const string control = """
h={a:1,b:2,c:3};r=h.reject{|k,v|h[:effect]=17 if k==:a;break 19 if k==:b;true};puts r,h.keys
h={a:1,b:2,c:3};r=h.reject!{|k,v|break 17 if k==:b;true};puts r,h.keys;h[:after]=7;puts h.values
h={a:1,b:2};begin;h.reject{|k,v|begin;h[:effect]=23;raise 'failure' if k==:b;true;ensure;puts k;end};rescue RuntimeError=>e;puts e.message;end;puts h.keys
h={a:1,b:2};begin;h.reject!{|k,v|raise 'failure' if k==:b;true};rescue RuntimeError=>e;puts e.message;end;puts h.keys;h[:after]=9;puts h.length
class C;def run(h);h.reject{|k,v|return 19 if k==:b;true};end;def bang(h);h.reject!{|k,v|return 23 if k==:b;true};end;end
h={a:1,b:2};puts C.new.run(h),h.keys,C.new.bang(h),h.keys
r=->(h){h.reject{|k,v|return 29 if k==:b;true}};h={a:1,b:2};puts r.call(h),h.keys
r=->(h){h.reject!{|k,v|return 31 if k==:b;true}};puts r.call(h),h.keys
""";
    private const string copied = """
h={a:1,b:2,c:3};r=h.reject{|k,v|puts k,v;if k==:a;h[:b]=17;h.delete(:c);h[:new]=19;end;k==:b};puts r.keys,r.values,h.keys,h.values
h={a:1,b:2};r=h.reject{|k,v|puts k,v;h.clear;false};puts r.keys,r.values,h.length
h={a:1,b:2};r=h.reject{|k,v|puts k,v;h.replace({z:23});h.rehash;h.compare_by_identity;false};puts r.keys,r.values,r.compare_by_identity?,h.keys,h.compare_by_identity?
h={a:[],b:[]};r=h.reject{|k,v|v<<7;false};puts r.values,h.values
h={a:1,b:2};r=h.reject{|k,v|h.reject!{|x,y|true};false};puts r.keys,h.length
""";
    private const string bangmutations = """
h={a:1,b:2,c:3,d:4};r=h.reject!{|k,v|puts k,v;if k==:a;h[:b]=17;h.delete(:c);end;k==:d};puts r.class,h.keys,h.values
h={a:1,b:2};r=h.reject!{|k,v|h.clear;false};puts r.class,h.length
h={a:1,b:2};r=h.reject!{|k,v|h.delete(k);false};puts r.class,h.length
h={a:1};r=h.reject!{|k,v|h[k]=19;false};puts r.class,h.values
h={a:1};r=h.reject!{|k,v|h.delete(k);true};puts r.class,h.length
h={a:1,b:2};r=h.reject!{|k,v|h.replace(h);false};puts r.class,h.values
h={a:1,b:2,c:3};r=h.reject!{|k,v|h.reject!{|x,y|x==:b};false};puts r.class,h.keys
""";
    private const string guards = """
h={a:1};begin;h.reject!{|k,v|h[:new]=7};rescue RuntimeError=>e;puts e.message;end;h[:after]=9;puts h.keys
h={a:1};begin;h.reject!{|k,v|h.replace({z:7})};rescue RuntimeError=>e;puts e.message;end;h[:after]=11;puts h.keys
h={a:1};h.reject!{|k,v|begin;h.rehash;rescue RuntimeError=>e;puts e.message;end;begin;h.compare_by_identity;rescue RuntimeError=>e;puts e.message;end;false};puts h.keys
h={a:1,b:2};h.each{|pair|h.reject!{|k,v|k==:b};begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end};h[:after]=17;puts h.keys
h={a:1};h.each{|pair|r=h.reject{|k,v|begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end;false};puts r.keys};h[:after]=19;puts h.keys
""";
    private const string enumerator = """
h={a:1,b:2};e=h.reject;f=h.reject!;puts e.class,f.class,e.size,f.size;h[:c]=3;puts e.size,f.size,e.each.class,f.each.class
r=e.each{|k,v|puts k,v;k==:b};puts r.keys,h.keys,e.size
r=f.each{|k,v|k==:b};puts r.class,h.keys,f.size
x=e.each(9);y=f.each(11);puts x.class,y.class,x.size,y.size
begin;x.each{false};rescue ArgumentError=>err;puts err.message;end
begin;y.each{false};rescue ArgumentError=>err;puts err.message;end
class << h
 def reject(x=17);puts 'late reject',x;yield :key,23;29;end
 def reject!(x=19);puts 'late bang',x;yield :key,31;37;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :reject
 private :reject!
end
puts e.size,f.size,e.each{|k,v|puts k,v;false},f.each{|k,v|puts k,v;false},x.each{false},y.each{false}
""";
    private const string dispatch = """
module Wrap;def reject;puts 'prefix';super;end;def reject!;puts 'bang prefix';super;end;end
class Child<Hash;prepend Wrap;def marker;@marker;end;def mark;@marker=17;end;end
h=Child.new(19);h.mark;h[:a]=1;r=h.reject{false};puts r.class,r.default,r.default_proc,h.marker
puts h.reject!{false}.class;puts h.reject!{true}.class
class Child;private :reject;private :reject!;def hidden;puts reject{false}.class,reject!{false}.class;end;end
h.hidden;begin;h.reject{};rescue NoMethodError;puts 'private';end;begin;h.reject!{};rescue NoMethodError;puts 'private bang';end
class << h;def reject;23;end;def reject!;29;end;end;puts h.reject,h.reject!
h=Hash.new{|a,b|raise 'proc'};h[:a]=7;r=h.reject{false};puts r.default,r.default_proc,h.default_proc.class
h={}.compare_by_identity;a='a';b='a';h[a]=1;h[b]=2;r=h.reject{|k,v|v==1};puts r.compare_by_identity?,r.length,r[b],r[a],h.length
""";
    private const string bypass = """
h=Hash.new{|a,b|raise 'proc'};h['abc']=1;h[:live]=false
class << h
 def each;raise 'each';end
 def each_pair;raise 'each pair';end
 def keys;raise 'keys';end
 def values;raise 'values';end
 def [](k);raise 'get';end
 def default(k=nil);raise 'default';end
 def size;raise 'size';end
 def length;raise 'length';end
 def delete(k);raise 'delete';end
 def clear;raise 'clear';end
 def dup;raise 'dup';end
 def initialize_copy(x);raise 'copy';end
 def delete_if;raise 'delete_if';end
end
class String;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end
class Hash;def []=(k,v);raise 'set';end;end
r=h.reject{|k,v|puts k,v;v};puts r.keys,r.values
h.reject!{|k,v|puts k,v;v};h.each_key{|k|puts k};puts h.reject.size,h.reject!.size
""";
    private const string phases = """
[false,true].each do |large|
 h={};if large;9.times{|i|h[i]=i};h.clear;end
 h['abc']=17;h[:dead]=nil;r=h.reject{|k,v|v==nil};puts r.length,h.length
 q='abc';pair=r.assoc(q);q<<'x';puts pair[0].length,r['abc']
 h.clear;r=h.reject{false};r['abc']=19;q='abc';pair=r.assoc(q);q<<'x';puts pair[0].length
end
h={};40.times{|i|h[i]=i};r=h.reject{|k,v|k!=39};puts h.length,r.keys,r.values;puts h.reject!{|k,v|true}.class,h.length,h.reject!{true}.class
""";
    [Theory][InlineData(false,false,false)][InlineData(false,true,false)][InlineData(true,false,false)][InlineData(true,true,false)]
    [InlineData(false,false,true)][InlineData(false,true,true)][InlineData(true,false,true)][InlineData(true,true,true)]
    public void PreparedDispatchUsesCurrentVisibilityAndBody(bool json, bool optimize, bool bang)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var method = bang ? "reject!" : "reject";
        Run(runtime, "$h={a:1};$e=$h."+method, json);
        using var prepared = runtime.PrepareBytecode("puts $h."+method+"{|k,v|true}.class", useJson: json);
        prepared.Execute(); Run(runtime, "class Hash;def "+method+";23;end;end", json); prepared.Execute();
        Run(runtime, "class Hash;private :"+method+";end", json); Assert.Throws<RubyRaisedException>(() => prepared.Execute());
        Run(runtime, "puts $e.each{|k,v|false};class << $h;def "+method+";[];end;end", json); prepared.Execute();
        Assert.Equal("Hash\nInteger\n23\nArray\n", output.ToString());
    }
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
    public void FreshCopyPreservesOnlyPayloadModePhaseAndCapturedStringState(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        InstallKeys(runtime, json);
        var globals = Globals(runtime);
        Run(runtime,"class Child<Hash;def mark;@marker=[];end;end;$h=Child.new([]);$h.mark;$h[$a]=[];class << $h;def marker;17;end;end",json);
        var h = Reference(globals["$h"]!);
        var a = Reference(globals["$a"]!);
        var range = a.GetType().GetField("codeRange", BindingFlags.Instance|BindingFlags.NonPublic)!;
        foreach(var identity in new[]{false,true})
        foreach(var st in new[]{false,true})
        foreach(var saved in new[]{"Unknown","SevenBit","Valid","Broken"})
        {
            Run(runtime,"$h=Child.new([]);$h.mark;$h[$a]=[];class << $h;def marker;17;end;end",json);
            h=Reference(globals["$h"]!);
            if(st) Run(runtime,"9.times{|i|$h[i]=i};9.times{|i|$h.delete(i)}",json);
            if(identity) Run(runtime,"$h.compare_by_identity",json);
            h.GetType().GetProperty("IsKeywordArguments")!.SetValue(h,true);
            var original=((IEnumerable)Field(h,"entries")!).Cast<object>().Single(e=>(bool)Property(e,"IsLive"));
            var hash=Property(original,"StringHash");
            range.SetValue(a,Enum.Parse(range.FieldType,saved));
            Run(runtime,"$h.default_proc=->(a,b){raise 'default'};$r=$h.reject{|k,v|true}",json);
            // Truthy removal never performs AR post-yield equality checks.
            var removed=Reference(globals["$r"]!);
            Assert.Equal(0,Property(removed,"Count"));
            Assert.Equal(saved,range.GetValue(a)!.ToString());
            Run(runtime,"$r=$h.reject{false}",json);
            var r=Reference(globals["$r"]!);
            Assert.NotSame(h,r);
            Assert.Equal("Hash",((RubyObject)r).Class.Name);
            Assert.Null(typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(r));
            Assert.Null(typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(r));
            Assert.True((bool)Property(Property(r,"DefaultValue"),"IsUnset"));
            Assert.True((bool)Property(Property(r,"DefaultProc"),"IsUnset"));
            Assert.False((bool)Property(r,"IsKeywordArguments"));
            Assert.Equal(Field(h,"hasStAssociationLookup"),Field(r,"hasStAssociationLookup"));
            Assert.Equal(Property(h,"ComparesByIdentity"),Property(r,"ComparesByIdentity"));
            var copied=((IEnumerable)Field(r,"entries")!).Cast<object>().Single();
            Assert.NotSame(original,copied);
            Assert.Same(a,Reference(Property(copied,"Key")));
            Assert.Same(Reference(Property(original,"Value")),Reference(Property(copied,"Value")));
            Assert.Equal(hash,Property(copied,"StringHash"));
            Assert.Equal(saved,range.GetValue(a)!.ToString());
            Assert.Equal(0,Field(r,"checkedIterationDepth"));
            Assert.Equal(0,Field(r,"traversalDepth"));
        }
    }
}
