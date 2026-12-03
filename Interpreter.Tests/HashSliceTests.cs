using System.Collections;
using System.Reflection;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashSliceTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["basic", basic, "4f3bb5aba31e06195f04fa2da1eeef288ed8723fae33ec2dddd681de676e5a9e", json, optimize, exits];
            yield return ["metadata", metadata, "1fbcc9d5ebffcb49e16a03e1a650812b911767df30ba51763326c0a0e222fa31", json, optimize, exits];
            yield return ["dispatch", dispatch, "fcd859360ac01ad724b7ba81ac86878e6bd6ef9922fa4b60b82e32221435fcfc", json, optimize, exits];
            yield return ["bypass", bypass, "d76b3dee46d20c1a02a706dcd1a17714abe5b2174055d5aa6c4a79db5abb25b0", json, optimize, exits];
            yield return ["strings", strings, "0a09cf7a69027af34094a5fdca51311f124f29041e57e4284be14501d63be957", json, optimize, exits];
            yield return ["phase", phase, "33c6663d027e59dce66bae5fa39fb521abfc8705de39002c4bd88026907622e2", json, optimize, exits];
            yield return ["callbacks_supported", callbacks_supported, "67b11f0862234455233c919c1f3ac6b5968fda21c93a4c1a3f5a8ea16cd8c9d7", json, optimize, exits];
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
h={a:1,b:nil,c:false,d:4};r=h.slice(:d,:missing,:a,:b,:c,:a);puts r.class,r.keys,r.values,h.keys,h.values,r.default,r.default_proc,r.compare_by_identity?
r[:a]=99;puts h[:a],r[:a],h.slice.class,h.slice(:absent).class
x=[];h={nil=>x,false=>7,2=>9};r=h.slice(false,nil,2,false);puts r.keys,r.values;r[nil]<<23;puts h[nil]
x=Object.new;y=Object.new;h={x=>1,y=>2};puts h.slice(y,x,Object.new).values
""";
    private const string metadata = """
class Child<Hash;def initialize;@mark=17;super(19);end;def marker;@mark;end;end
h=Child.new;h[:a]=7;class << h;def special;23;end;end;r=h.slice(:a);puts r.class,r.default,r.default_proc,r.compare_by_identity?,h.marker,h.default,h.special
h=Hash.new{|a,b|raise 'proc'};h[:a]=false;r=h.slice(:missing,:a);puts r.values,r.default,r.default_proc,r[:missing],h.default_proc.class
h={}.compare_by_identity;a='x';b='x';h[a]=1;h[b]=2;r=h.slice(b,a,'x',b);puts r.compare_by_identity?,r.length,r.values;r.keys[0]<<'!';puts a,b,h.keys
h.clear;puts h.slice(a).compare_by_identity?,h.slice.compare_by_identity?
def kw(**rest);rest.slice(:a);end;puts kw(a:17,b:19).values
""";
    private const string dispatch = """
h={a:1};puts h.slice{raise 'block'}.class,h.slice(:a){break 99}.values,h.slice(**{}).class,h.slice(a:1).length
module Wrap;def slice(*keys);puts 'wrap';super;end;end;class Child<Hash;prepend Wrap;end
h=Child.new;h[:a]=17;puts h.slice(:a).values
class Child;private :slice;def hidden;slice(:a);end;end;puts h.hidden.values;begin;h.slice(:a);rescue NoMethodError;puts 'private';end
class << h;def slice(*args);23;end;end;puts h.slice(:a,:b)
""";
    private const string bypass = """
h=Hash.new{|a,b|raise 'proc'};h['abc']=false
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
end
class Hash;def initialize;raise 'initialize';end;def []=(k,v);raise 'set';end;end
class String;def hash;raise 'hash';end;def eql?(v);raise 'base eql';end;end
r=h.slice('missing','abc','abc');puts r.keys,r.values,r.default_proc
""";
    private const string strings = """
a='abc';h={a=>[]};q='abc';r=h.slice(q);q<<'x';puts r.keys,h.keys,r['abc'].class;r['abc']<<17;puts h['abc']
a="a\xFFb";a.slice!(-2);h={a=>1,'ab'=>2,'ab'.b=>3};puts h.slice(a,'ab','ab'.b).keys,h.slice(a,'ab','ab'.b).values
h={};40.times{|i|h[i]=i};h.delete(0);puts h.slice(39,1,38,1,0).keys,h.slice(39,1,38,1,0).values
""";
    private const string phase = """
[false,true].each do |large|
 h={'a'=>1};if large;9.times{|i|h[i]=i};9.times{|i|h.delete(i)};end
 r=h.slice('a','a','a','a','a','a','a','a','a');puts r.keys,r.values
 h.clear;r=h.slice('a','a','a','a','a','a','a','a','a');puts r.length,r.compare_by_identity?
end
h={'a'=>1};q='a';class << q;def eql?(v);puts 'eql';super;end;private :eql?;end
puts h.slice(q,q).keys
""";
    private const string callbacks_supported = """
$h={'a'=>1,'b'=>2,'c'=>3};$q='a'
class << $q;def eql?(x);puts 'lookup',self,x;$h['b']=17;$h['new']=23;super;end;private :eql?;end
r=$h.slice($q,'b','new',$q);puts r.keys,r.values,$h.values
$h={'a'=>1,'b'=>2};$q='a';class << $q;def eql?(x);$h['b']=19;raise 'failure';end;private :eql?;end
begin;$h.slice($q,'b');rescue RuntimeError=>e;puts e.message;end;puts $h.values;$h['after']=31;puts $h['after']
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
    public void ResultUsesQueryKeyAndFreshBaseMetadataWithArgumentSelectedPhase(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        InstallKeys(runtime,json);
        var globals=Globals(runtime);
        foreach(var identity in new[]{false,true})
        foreach(var sourceSt in new[]{false,true})
        foreach(var empty in new[]{false,true})
        foreach(var argc in new[]{0,1,9})
        {
            Run(runtime,"class Child<Hash;def mark;@marker=[];end;end;$h=Child.new([]);$h.mark;$h['a']=[];class << $h;def marker;17;end;end",json);
            if(sourceSt) Run(runtime,"9.times{|i|$h[i]=i};9.times{|i|$h.delete(i)}",json);
            if(identity) Run(runtime,"$h.compare_by_identity;$h[$a]=[]",json);
            if(empty) Run(runtime,"$h.clear",json);
            Run(runtime,"$h.default_proc=->(a,b){raise 'default'}",json);
            var h=Reference(globals["$h"]!);
            h.GetType().GetProperty("IsKeywordArguments")!.SetValue(h,true);
            var sourcePhase=Field(h,"hasStAssociationLookup");
            var args=string.Join(",",Enumerable.Repeat("$a",argc));
            Run(runtime,"$r=$h.slice("+args+")",json);
            var result=Reference(globals["$r"]!);
            Assert.NotSame(h,result);
            Assert.Equal("Hash",((RubyObject)result).Class.Name);
            Assert.Null(typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(result));
            Assert.Null(typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(result));
            Assert.False((bool)Property(result,"IsKeywordArguments"));
            Assert.Equal(identity,Property(result,"ComparesByIdentity"));
            Assert.Equal(identity || !empty && argc>8,Field(result,"hasStAssociationLookup"));
            Assert.Equal(sourcePhase,Field(h,"hasStAssociationLookup"));
            Assert.Equal(!empty && argc>0?1:0,Property(result,"Count"));
            Run(runtime,"$nil=nil",json);
            Assert.True((bool)Property(Property(result,"DefaultValue"),"IsUnset"));
            Assert.True((bool)Property(Property(result,"DefaultProc"),"IsUnset"));
            if(!empty && argc>0)
            {
                var entry=((IEnumerable)Field(result,"entries")!).Cast<object>().Single();
                Assert.Same(Reference(globals["$a"]!),Reference(Property(entry,"Key")));
                var sourceEntries=((IEnumerable)Field(h,"entries")!).Cast<object>()
                    .Where(e => (bool)Property(e,"IsLive"));
                var sourceEntry=identity?sourceEntries.Last():sourceEntries.Single();
                Assert.Same(Reference(Property(sourceEntry,"Value")),Reference(Property(entry,"Value")));
            }
        }
    }
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedDispatchUsesCurrentVisibilityAndBody(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        Run(runtime,"$h={a:1}",json);
        using var prepared=runtime.PrepareBytecode("puts $h.slice(:a).class",useJson:json);
        prepared.Execute();Run(runtime,"class Hash;def slice(*keys);23;end;end",json);prepared.Execute();
        Run(runtime,"class Hash;private :slice;end",json);
        Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Run(runtime,"class << $h;def slice(*keys);[];end;end",json);prepared.Execute();
        Assert.Equal("Hash\nInteger\nArray\n",output.ToString());
    }
}
