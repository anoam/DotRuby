using System.Collections;
using System.Reflection;
using System.Linq.Expressions;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashExceptTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["basic", basic, "ed5e77e958059394f3d8f45ec8d162ed06223c6e9f036c3bdf2c175d4f261c18", json, optimize, exits];
            yield return ["metadata", metadata, "9848ce84aa06b3bdf9fc1b5aa48c58924389098b87452a7b2cdc3c137d5cf469", json, optimize, exits];
            yield return ["dispatch", dispatch, "c53b4b24ac08de024fc051abb39e29dff47843cf1d93c597049bdceb5992931f", json, optimize, exits];
            yield return ["bypass", bypass, "2ed29d25ed15cc19d1bd2fbd259727f7567038db559ef197ebb6ce7377a7a067", json, optimize, exits];
            yield return ["strings", strings, "2ddf4c5db0908303d36ccacae79531db378f5b190dcd0029b76d17ec4726f63c", json, optimize, exits];
            yield return ["timing", timing, "51d93f2677e833017c0237c8ee46672e707697cee2fa6439b4957a6cb86ef874", json, optimize, exits];
            yield return ["callbacks", callbacks, "83141abd5a7105e06b20b81c38cd2d25eba1465c31a2cf5b4e09365b91505ea2", json, optimize, exits];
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
h={a:1,b:nil,c:false,d:4};r=h.except(:d,:missing,:a,:d);puts r.class,r.keys,r.values,h.keys,h.values,r.default,r.default_proc,r.compare_by_identity?
r[:b]=99;puts h[:b],r[:b],h.except.class,h.except(:absent).values
x=[];h={nil=>x,false=>7,2=>9};r=h.except(false,2,false);puts r.keys,r.values;r[nil]<<23;puts h[nil]
x=Object.new;y=Object.new;h={x=>1,y=>2};puts h.except(y,Object.new).values
h={};40.times{|i|h[i]=i};h.delete(0);puts h.except(39,1,38,1,0).keys,h.length
""";
    private const string metadata = """
class Child<Hash;def initialize;@mark=17;super(19);end;def marker;@mark;end;end
h=Child.new;h[:a]=7;class << h;def special;23;end;end;r=h.except;puts r.class,r.default,r.default_proc,r.compare_by_identity?,h.marker,h.default,h.special
h=Hash.new{|a,b|raise 'proc'};h[:a]=false;r=h.except(:missing);puts r.values,r.default,r.default_proc,r[:missing],h.default_proc.class
h={}.compare_by_identity;a='x';b='x';h[a]=1;h[b]=2;r=h.except('x',b,b);puts r.compare_by_identity?,r.length,r.values;r.keys[0]<<'!';puts a,b,h.keys
h.clear;puts h.except(a).compare_by_identity?,h.except.compare_by_identity?
def kw(**rest);rest.except(:a);end;puts kw(a:17,b:19).values
""";
    private const string dispatch = """
h={a:1};puts h.except{raise 'block'}.class,h.except(:a){break 99}.values,h.except(**{}).class,h.except(a:1).length
module Wrap;def except(*keys);puts 'wrap';super;end;end;class Child<Hash;prepend Wrap;end
h=Child.new;h[:a]=17;puts h.except(:missing).values
class Child;private :except;def hidden;except(:missing);end;end;puts h.hidden.values;begin;h.except(:a);rescue NoMethodError;puts 'private';end
class << h;def except(*args);23;end;end;puts h.except(:a,:b)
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
 def delete(k);raise 'delete';end
end
class Hash;def initialize;raise 'initialize';end;def []=(k,v);raise 'set';end;def delete(k);raise 'base delete';end;end
class String;def hash;raise 'hash';end;def eql?(v);raise 'base eql';end;end
r=h.except('missing','abc','abc');puts r.keys,r.values,r.default_proc
""";
    private const string strings = """
a='abc';h={a=>[]};q='miss';r=h.except(q);q<<'x';puts r.keys,h.keys;r['abc']<<17;puts h['abc']
a="a\xFFb";a.slice!(-2);h={a=>1,'ab'=>2,'ab'.b=>3};puts h.except('ab').keys,h.except('ab').values,h.except(a).values
""";
    private const string timing = """
[false,true].each do |large|
 h={'a'=>1};if large;9.times{|i|h[i]=i};9.times{|i|h.delete(i)};end
 q='a';class << q;def eql?(v);puts 'eql';super;end;private :eql?;end
 r=h.except(q,q,q);puts r.length,h.length
 h.clear;r=h.except(q,q);puts r.length
end
""";
    private const string callbacks = """
[0,1,2,3].each do |mode|
 $h={'a'=>[],'b'=>[2],'c'=>[3]};$q='a';$mode=mode
 class << $q
  def eql?(x)
   puts 'lookup',self,x
   if $mode==0;$h.clear
   elsif $mode==1;$h.replace({'z'=>[19]})
   elsif $mode==2;$h['b']=[17];$h['new']=[23]
   else;$h['b']<<29;$h.rehash
   end
   super
  end
  private :eql?
 end
 r=$h.except($q,'b','new',$q);puts r.keys,r.values,$h.keys,$h.values
end
$h={'a'=>1,'b'=>2};$q='a';class << $q;def eql?(x);$h['b']=19;raise 'failure';end;private :eql?;end
begin;$h.except($q,'b');rescue RuntimeError=>e;puts e.message;end;puts $h.values;$h['after']=31;puts $h['after']
h={'a'=>1,'b'=>2};h.each{|k,v|r=h.except(k);puts r.length};puts h.length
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
            Run(runtime,"$h.default_proc=->(a,b){raise 'default'};$r=$h.except",json);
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
    [Theory][InlineData(false)][InlineData(true)]
    public void EmptyQueriesObserveHashCacheUnlessIdentity(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        InstallKeys(runtime,json);
        var globals=Globals(runtime);var a=Reference(globals["$a"]!);
        var range=a.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
        foreach(var identity in new[]{false,true})
        foreach(var retainedSt in new[]{false,true})
        {
            Run(runtime,"$h={}",json);
            if(retainedSt)Run(runtime,"9.times{|i|$h[i]=i};$h.clear",json);
            if(identity)Run(runtime,"$h.compare_by_identity",json);
            range.SetValue(a,Enum.Parse(range.FieldType,"Unknown"));
            Run(runtime,"$r=$h.except",json);
            Assert.Equal("Unknown",range.GetValue(a)!.ToString());
            Run(runtime,"$r=$h.except($a,$a)",json);
            Assert.Equal(identity?"Unknown":"SevenBit",range.GetValue(a)!.ToString());
            var r=Reference(globals["$r"]!);
            Assert.Equal(0,Property(r,"Count"));
            Assert.Equal(0,Field(r,"checkedIterationDepth"));
            Assert.Equal(0,Field(r,"traversalDepth"));
        }
    }
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedDispatchUsesCurrentVisibilityAndBody(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        Run(runtime,"$h={a:1}",json);
        using var prepared=runtime.PrepareBytecode("puts $h.except(:a).class",useJson:json);
        prepared.Execute();Run(runtime,"class Hash;def except(*keys);23;end;end",json);prepared.Execute();
        Run(runtime,"class Hash;private :except;end",json);
        Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Run(runtime,"class << $h;def except(*keys);[];end;end",json);prepared.Execute();
        Assert.Equal("Hash\nInteger\nArray\n",output.ToString());
    }
}
