using System.Collections;
using System.Reflection;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashTransformValuesTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["basic", basic, "e7864f24789b4f6f519e517bdce10be471e60ca15754ef5c60a6ee084c04034a", json, optimize, exits];
            yield return ["arity", arity, "48eaadf1d60454f432be21753a8382b68ff4c36b2182fed75df03f35396d2a3e", json, optimize, exits];
            yield return ["binding", binding, "8b112a6cb5cfc971235771ea183ae6def38164cf3f91a16bed7d28752769e037", json, optimize, exits];
            yield return ["control", control, "9355a3686840edba24753940fee7030fc0424a92d667864089cc9e2c3f5ca52b", json, optimize, exits];
            yield return ["copied", copied, "1e4d90cc190e91291e1600a7d6b0fdd02e5fc32998ac7392a77ea262bda29b36", json, optimize, exits];
            yield return ["guards", guards, "f2811c133c5ebd924d6757044fa6e037a453205eafdd23e8cd093f5a810834f4", json, optimize, exits];
            yield return ["enumerator", enumerator, "f7933fa259ac525910eae9e567d508b22d08f04999c48a2fd91db1bc973f09b1", json, optimize, exits];
            yield return ["dispatch", dispatch, "0192c7ed8f568345aa9a08d286c702e10cdf2a6eb9c5af77f26dbf93e27d1f92", json, optimize, exits];
            yield return ["bypass", bypass, "44cd8dd2e6228afb0493d9a17b9a77a29fe877cd7a98bf68972f22c060649bea", json, optimize, exits];
            yield return ["phases", phases, "ecc3d78304055461cb17fa558c0d2dd7af515eddec6f44c4d8161b696a1c723d", json, optimize, exits];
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
[{}, {a:nil}, {a:false,b:0,c:'',d:[],e:{}}, {nil=>7,false=>nil,a:false,b:9}].each do |h|
 r=h.transform_values{|v|puts v.class;v};puts r.class,r.keys,r.values,h.keys
 r[:proof]=17;puts h.delete(:proof),r.delete(:proof)
end
h={a:1,b:2,c:3};r=h.transform_values{|v|v==1 ? nil : v==2 ? false : 0};puts r.keys,r.values,h.values
""";
    private const string arity = """
h={a:1};begin;h.transform_values(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.transform_values(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.transform_values(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.transform_values(**{}).class,h.transform_values(**{}){|v|v}.values
""";
    private const string binding = """
h={a:[1,2],b:false,c:nil};h.transform_values{|one|puts one.class,one;one};h.transform_values{|a,b,c|puts a,b,c;a};h.transform_values{puts 'none';nil}
h={a:1,b:2};r=h.transform_values{|v|next 17 if v==1;19};puts r.values
h={a:1};i=0;r=h.transform_values{|v|i=i+1;h[:a]=9;redo if i==1;puts v;23};puts i,r.values,h.values
""";
    private const string control = """
h={a:1,b:2,c:3};r=h.transform_values{|v|h[:effect]=17 if v==1;break 19 if v==2;v};puts r,h.keys
h={a:1,b:2};begin;h.transform_values{|v|begin;h[:effect]=23;raise 'failure' if v==2;v;ensure;puts v;end};rescue RuntimeError=>e;puts e.message;end;puts h.keys
class C;def run(h);h.transform_values{|v|return 29 if v==2;v};end;end
h={a:1,b:2};puts C.new.run(h),h.keys
r=->(h){h.transform_values{|v|return 31 if v==2;v}};puts r.call(h),h.keys
""";
    private const string copied = """
h={a:1,b:2,c:3};r=h.transform_values{|v|puts v;if v==1;h[:b]=17;h.delete(:c);h[:new]=19;end;v+10};puts r.keys,r.values,h.keys,h.values
h={a:1,b:2};r=h.transform_values{|v|puts v;h.clear;v};puts r.keys,r.values,h.length
h={a:1,b:2};r=h.transform_values{|v|puts v;h.replace({z:23});h.rehash;h.compare_by_identity;v};puts r.keys,r.values,r.compare_by_identity?,h.keys,h.compare_by_identity?
h={a:[],b:[]};r=h.transform_values{|v|v<<7;v};puts r.values,h.values
h={a:1,b:2};r=h.transform_values{|v|h.delete_if{|x,y|true};v};puts r.keys,h.length
h={a:1};r=h.transform_values{|v|q=h.transform_values{|x|x+1};puts q.values;v+2};puts r.values
""";
    private const string guards = """
h={a:1};h.each{|pair|r=h.transform_values{|v|begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end;begin;h.rehash;rescue RuntimeError=>e;puts e.message;end;v};puts r.values};h[:after]=19;puts h.keys
h={a:1,b:2};h.each{|pair|h.transform_values{|v|h.delete(:b);v}};h[:after]=7;puts h.keys
""";
    private const string enumerator = """
h={a:1,b:2};e=h.transform_values;f=h.transform_values;puts e.class,e.size,e.each==e,e==f;h[:c]=3;puts e.size
r=e.each{|v|puts v;v+10};puts r.keys,r.values,h.keys,e.size
x=e.each(9);puts x.class,x.size;begin;x.each{|v|v};rescue ArgumentError=>err;puts err.message;end
class << h
 def transform_values(x=17);puts 'late transform',x;yield 23;29;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :transform_values
end
puts e.size,e.each{|a,b|puts a,b;false},x.each{false}
""";
    private const string dispatch = """
module Wrap;def transform_values;puts 'prefix';super;end;end
class Child<Hash;prepend Wrap;def marker;@marker;end;def mark;@marker=17;end;end
h=Child.new(19);h.mark;h[:a]=1;r=h.transform_values{|v|v};puts r.class,r.default,r.default_proc,h.marker
class Child;private :transform_values;def hidden;puts transform_values{|v|v}.class;end;end
h.hidden;begin;h.transform_values{};rescue NoMethodError;puts 'private';end
class << h;def transform_values;23;end;end;puts h.transform_values
h=Hash.new{|a,b|raise 'proc'};h[:a]=7;r=h.transform_values{|v|v};puts r.default,r.default_proc,h.default_proc.class
h={}.compare_by_identity;a='a';b='a';h[a]=1;h[b]=2;r=h.transform_values{|v|v+10};puts r.compare_by_identity?,r.length,r[b],r[a],h.length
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
r=h.transform_values{|v|puts v;v};puts r.keys,r.values,h.transform_values.size
""";
    private const string phases = """
[false,true].each do |large|
 h={};if large;9.times{|i|h[i]=i};h.clear;end
 h['abc']=17;h[:dead]=nil;r=h.transform_values{|v|v};puts r.length,h.length
 q='abc';pair=r.assoc(q);q<<'x';puts pair[0].length,r['abc']
 h.clear;r=h.transform_values{|v|raise 'empty'};r['abc']=19;q='abc';pair=r.assoc(q);q<<'x';puts pair[0].length
end
h={};40.times{|i|h[i]=i};h.delete(0);r=h.transform_values{|v|v+1};puts h.length,r.keys,r.values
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
    public void FreshCopyRetainsKeysCachesModeAndPhaseWithoutObjectMetadata(bool json)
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
            Run(runtime,"$h.default_proc=->(a,b){raise 'default'};$r=$h.transform_values{|v|v}",json);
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
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedDispatchUsesCurrentVisibilityAndBody(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        Run(runtime,"$h={a:1};$e=$h.transform_values",json);
        using var prepared=runtime.PrepareBytecode("puts $h.transform_values{|v|v}.class",useJson:json);
        prepared.Execute();Run(runtime,"class Hash;def transform_values;23;end;end",json);prepared.Execute();
        Run(runtime,"class Hash;private :transform_values;end",json);
        Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Run(runtime,"puts $e.each{|v|v};class << $h;def transform_values;[];end;end",json);prepared.Execute();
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
