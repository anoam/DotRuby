using System.Collections;
using System.Reflection;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashTransformValuesBangTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["arity", arity, "48eaadf1d60454f432be21753a8382b68ff4c36b2182fed75df03f35396d2a3e", json, optimize, exits];
            yield return ["binding", binding, "f2e09eaaf86c7033eda096f352ea29b12f9c4814e3b2846a0a9d1972224a8385", json, optimize, exits];
            yield return ["enumerator", enumerator, "f7933fa259ac525910eae9e567d508b22d08f04999c48a2fd91db1bc973f09b1", json, optimize, exits];
            yield return ["dispatch", dispatch, "9a5d5389dd0de1ef65d8202be70fac87a617134ad52d66bfa5690ae97e60bbcf", json, optimize, exits];
            yield return ["bypass", bypass, "5fa109a75b229b830eff2f9db5d3ced8b5ae9b51800f1b9ce4ef2ba55efcf7e8", json, optimize, exits];
            yield return ["phases", phases, "ecc3d78304055461cb17fa558c0d2dd7af515eddec6f44c4d8161b696a1c723d", json, optimize, exits];
            yield return ["basic", basic, "1b2824253fbfe8d3510a6dbb2ff747de4e8d6fc402d5a833b638772e823ed174", json, optimize, exits];
            yield return ["live", live, "a3556f7f1be1f69414d4c001589a262d9b4b2187e5be585a44ba3cef8d8de89a", json, optimize, exits];
            yield return ["guards", guards, "448d5068af3ed37ef5e567dccbe35a46983c0838d06b44200a2580e880cbed2d", json, optimize, exits];
            yield return ["control", control, "cacfc51550ec0fedd1e0e7a25ed45f329732751645f3ca73655ec624417c0a6f", json, optimize, exits];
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
    private const string arity = """
h={a:1};begin;h.transform_values!(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.transform_values!(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.transform_values!(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.transform_values!(**{}).class,h.transform_values!(**{}){|v|v}.values
""";
    private const string binding = """
h={a:[1,2],b:false,c:nil};h.transform_values!{|one|puts one.class,one;one};h.transform_values!{|a,b,c|puts a,b,c;a};h.transform_values!{puts 'none';nil}
h={a:1,b:2};r=h.transform_values!{|v|next 17 if v==1;19};puts r.values
h={a:1};i=0;r=h.transform_values!{|v|i=i+1;h[:a]=9;redo if i==1;puts v;23};puts i,r.values,h.values
""";
    private const string enumerator = """
h={a:1,b:2};e=h.transform_values!;f=h.transform_values!;puts e.class,e.size,e.each==e,e==f;h[:c]=3;puts e.size
r=e.each{|v|puts v;v+10};puts r.keys,r.values,h.keys,e.size
x=e.each(9);puts x.class,x.size;begin;x.each{|v|v};rescue ArgumentError=>err;puts err.message;end
class << h
 def transform_values!(x=17);puts 'late transform',x;yield 23;29;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :transform_values!
end
puts e.size,e.each{|a,b|puts a,b;false},x.each{false}
""";
    private const string dispatch = """
module Wrap;def transform_values!;puts 'prefix';super;end;end
class Child<Hash;prepend Wrap;def marker;@marker;end;def mark;@marker=17;end;end
h=Child.new(19);h.mark;h[:a]=1;r=h.transform_values!{|v|v};puts r.class,r.default,r.default_proc,h.marker
class Child;private :transform_values!;def hidden;puts transform_values!{|v|v}.class;end;end
h.hidden;begin;h.transform_values!{};rescue NoMethodError;puts 'private';end
class << h;def transform_values!;23;end;end;puts h.transform_values!
h=Hash.new{|a,b|raise 'proc'};h[:a]=7;r=h.transform_values!{|v|v};puts r.default,r.default_proc.class,h.default_proc.class
h={}.compare_by_identity;a='a';b='a';h[a]=1;h[b]=2;r=h.transform_values!{|v|v+10};puts r.compare_by_identity?,r.length,r[b],r[a],h.length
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
 def to_h;raise 'to_h';end
end
class String;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end
class Hash;def []=(k,v);raise 'set';end;end
r=h.transform_values!{|v|puts v;v};puts r==h,h.transform_values!.size
""";
    private const string phases = """
[false,true].each do |large|
 h={};if large;9.times{|i|h[i]=i};h.clear;end
 h['abc']=17;h[:dead]=nil;r=h.transform_values!{|v|v};puts r.length,h.length
 q='abc';pair=r.assoc(q);q<<'x';puts pair[0].length,r['abc']
 h.clear;r=h.transform_values!{|v|raise 'empty'};r['abc']=19;q='abc';pair=r.assoc(q);q<<'x';puts pair[0].length
end
h={};40.times{|i|h[i]=i};h.delete(0);r=h.transform_values!{|v|v+1};puts h.length,r.keys,r.values
""";
    private const string basic = """
[{}, {a:nil}, {a:false,b:0,c:'',d:[],e:{}}, {nil=>7,false=>nil,a:false,b:9}].each do |h|
 r=h.transform_values!{|v|puts v.class;v};puts r.class,r.keys,r.values,h.keys
 r[:proof]=17;puts h.delete(:proof),r.delete(:proof)
end
h={a:1,b:2,c:3};r=h.transform_values!{|v|v==1 ? nil : v==2 ? false : 0};puts r.keys,r.values,h.values
""";
    private const string live = """
[false,true].each do |large|
 h={a:1,b:2,c:3};if large;9.times{|i|h[i]=i};9.times{|i|h.delete(i)};end
 r=h.transform_values!{|v|puts v;if v==1;h[:a]=99;h[:b]=17;h.delete(:c);end;v+10};puts r.values,h.keys,h.values
 h={a:1,b:2};r=h.transform_values!{|v|h.clear;v+10};puts r.length,h.length
 h={a:1,b:2};r=h.transform_values!{|v|h.replace(h);h.update({b:17}) if v==1;v+10};puts r.values
 h={a:1,b:2};r=h.transform_values!{|v|q=h.transform_values!{|x|x+1} if v==1;v+10};puts r.values
end
""";
    private const string guards = """
h={a:1,b:2};r=h.transform_values! do |v|
 begin;h[:new]=3;rescue RuntimeError=>e;puts e.message;end
 begin;h.update({new:4});rescue RuntimeError=>e;puts e.message;end
 begin;h.replace({z:9});rescue RuntimeError=>e;puts e.message;end
 begin;h.rehash;rescue RuntimeError=>e;puts e.message;end
 begin;h.compare_by_identity;rescue RuntimeError=>e;puts e.message;end
 h.replace(h);v+10
end
puts r.values;h[:after]=19;puts h.keys
h={a:1,b:2};h.each{|pair|h.transform_values!{|v|v+1}};h[:after]=7;puts h.values
""";
    private const string control = """
h={a:1,b:2,c:3};r=h.transform_values!{|v|break 19 if v==2;v+10};puts r,h.values;h[:after]=7;puts h.keys
h={a:1,b:2};begin;h.transform_values!{|v|begin;raise 'failure' if v==2;v+10;ensure;puts v;end};rescue RuntimeError=>e;puts e.message;end;puts h.values;h[:after]=7
class C;def run(h);h.transform_values!{|v|return 29 if v==2;v+10};end;end
h={a:1,b:2};puts C.new.run(h),h.values;h[:after]=7
r=->(h){h.transform_values!{|v|return 31 if v==2;v+10}};h={a:1,b:2};puts r.call(h),h.values;h[:after]=7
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
    public void InPlaceRetainsIdentityMetadataDefaultsKeysCachesModeAndPhase(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        InstallKeys(runtime,json);
        var globals=Globals(runtime);
        foreach(var identity in new[]{false,true})
        foreach(var st in new[]{false,true})
        foreach(var saved in new[]{"Unknown","SevenBit","Valid","Broken"})
        {
            Run(runtime,"class Child<Hash;def mark;@marker=[];end;end;$h=Child.new([]);$h.mark;$h[$a]=[];class << $h;def marker;17;end;end",json);
            if(st)Run(runtime,"9.times{|i|$h[i]=i};9.times{|i|$h.delete(i)}",json);
            if(identity)Run(runtime,"$h.compare_by_identity",json);
            Run(runtime,"$h.default_proc=->(a,b){raise 'default'}",json);
            var h=Reference(globals["$h"]!);
            var a=Reference(globals["$a"]!);
            var range=a.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
            h.GetType().GetProperty("IsKeywordArguments")!.SetValue(h,true);
            var entries=Field(h,"entries");
            var original=((IEnumerable)entries!).Cast<object>().Single(e=>(bool)Property(e,"IsLive"));
            var hash=Property(original,"StringHash");
            var key=Property(original,"Key");var value=Property(original,"Value");
            var scalar=Property(h,"DefaultValue");var proc=Property(h,"DefaultProc");
            var ivars=typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h);
            var singleton=typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h);
            var phase=Field(h,"hasStAssociationLookup");
            range.SetValue(a,Enum.Parse(range.FieldType,saved));
            Run(runtime,"$r=$h.transform_values!{|v|v}",json);
            Assert.Same(h,Reference(globals["$r"]!));
            Assert.Same(entries,Field(h,"entries"));
            Assert.Same(original,((IEnumerable)Field(h,"entries")!).Cast<object>().Single(e=>(bool)Property(e,"IsLive")));
            Assert.Equal(hash,Property(original,"StringHash"));Assert.Equal(key,Property(original,"Key"));Assert.Equal(value,Property(original,"Value"));
            Assert.Equal(scalar,Property(h,"DefaultValue"));Assert.Equal(proc,Property(h,"DefaultProc"));
            Assert.Same(ivars,typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
            Assert.Same(singleton,typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
            Assert.Equal(phase,Field(h,"hasStAssociationLookup"));Assert.Equal(identity,Property(h,"ComparesByIdentity"));
            Assert.True((bool)Property(h,"IsKeywordArguments"));Assert.Equal("Child",((RubyObject)h).Class.Name);
            Assert.Equal(saved,range.GetValue(a)!.ToString());Assert.Equal(0,Field(h,"checkedIterationDepth"));Assert.Equal(0,Field(h,"traversalDepth"));
        }
    }
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedDispatchUsesCurrentVisibilityAndBody(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        Run(runtime,"$h={a:1};$e=$h.transform_values!",json);
        using var prepared=runtime.PrepareBytecode("puts $h.transform_values!{|v|v}.class",useJson:json);
        prepared.Execute();Run(runtime,"class Hash;def transform_values!;23;end;end",json);prepared.Execute();
        Run(runtime,"class Hash;private :transform_values!;end",json);
        Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Run(runtime,"puts $e.each{|v|v};class << $h;def transform_values!;[];end;end",json);prepared.Execute();
        Assert.Equal("Hash\nInteger\n23\nArray\n",output.ToString());
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void PrivateTransformRestoresNestedGuardsAndNeverRevivesRemovedEntries(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        Run(runtime,"$h={a:1,b:2}",json);
        var h=Reference(Globals(runtime)["$h"]!);
        var method=h.GetType().GetMethod("TransformValues",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var clear=h.GetType().GetMethod("Clear",BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!;
        var failure=new InvalidOperationException("guard sentinel");
        Func<Exception> error=()=>failure;
        Delegate Transform(Func<object,object> callback)
        {
            var valueType=method.GetParameters()[0].ParameterType.GenericTypeArguments[0];
            var value=Expression.Parameter(valueType,"value");
            return Expression.Lambda(method.GetParameters()[0].ParameterType,
                Expression.Convert(Expression.Invoke(Expression.Constant(callback),Expression.Convert(value,typeof(object))),valueType),value).Compile();
        }
        var throws=Transform(value=>throw failure);
        var ex=Assert.Throws<TargetInvocationException>(()=>method.Invoke(h,[throws,error]));
        Assert.Same(failure,ex.InnerException);
        Assert.Equal(0,Field(h,"checkedIterationDepth"));
        Assert.Equal(0,Field(h,"traversalDepth"));
        Assert.Null(Field(h,"checkedInsertionError"));
        var nested=Transform(value=>
        {
            Assert.Equal(1,Field(h,"checkedIterationDepth"));
            try {method.Invoke(h,[throws,error]);} catch(TargetInvocationException inner) {Assert.Same(failure,inner.InnerException);}
            Assert.Equal(1,Field(h,"checkedIterationDepth"));
            Assert.Equal(error,Field(h,"checkedInsertionError"));
            clear.Invoke(h,null);
            return value;
        });
        method.Invoke(h,[nested,error]);
        Assert.Equal(0,Property(h,"Count"));
        Assert.Empty(((IEnumerable)Field(h,"entries")!).Cast<object>());
        Assert.Equal(0,Field(h,"checkedIterationDepth"));
        Assert.Equal(0,Field(h,"traversalDepth"));
        Assert.Null(Field(h,"checkedInsertionError"));
        Run(runtime,"$h[:after]=17;puts $h.length",json);
    }

}
