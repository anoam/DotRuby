using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashDeleteIfTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        {
            yield return ["basic", basic, "63028a88b7fc42fabdcaf5ac776623bf7c6584cf351746cc35d26d1417672f9c", json, optimize, exits];
            yield return ["binding", binding, "8154b3b85d7b70d51aee33aaec64016a1b6ccf26cf11a02925a3356f0f4248b2", json, optimize, exits];
            yield return ["control", control, "82a8806162ecf5724f20b31087c16fc5e505c604661213ccae6df24328a3b576", json, optimize, exits];
            yield return ["mutations", mutations, "ff02410ec73afe7ed95db9be386b66ece91e202613b9af2f16328a39eda927c9", json, optimize, exits];
            yield return ["guards", guards, "30eaa7994fdf52a374b11542077939d841fd482037bd7caefb6854ade2b517ae", json, optimize, exits];
            yield return ["enumerator", enumerator, "b5ae1fd2caece19369432605f59655abbd8b4a003a85af4a12b461272fc21b5b", json, optimize, exits];
            yield return ["dispatch", dispatch, "9dcd279f128bb04380efd8e0e0d9decf69b2210ad9728be3dde2bb92d5ea4d57", json, optimize, exits];
            yield return ["metadata", metadata, "efa291ad934b3315998988e16ff8f246dbe7e0c001e03a1d25e55214c4be5bdd", json, optimize, exits];
            yield return ["bypass", bypass, "2256a3a2ceaae9ff16d579cb9b670e704022f8f376dd53c92be590a60a32caf4", json, optimize, exits];
        }
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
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
    private const string basic = """
[{}, {a:nil}, {a:false,b:0,c:'',d:[],e:{}}, {nil=>7,false=>nil,a:false,b:9}].each do |h|
 r=h.delete_if{|k,v|puts k,v;v};puts r.class,h.keys,h.values
 r[:proof]=17;puts h.delete(:proof)
end
h={a:1,b:2,c:3};puts h.delete_if{|k,v|false}.keys,h.delete_if{|k,v|nil}.keys,h.delete_if{|k,v|0}.length
h={a:1};begin;h.delete_if(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.delete_if(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.delete_if(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.delete_if(**{}).class,h.keys
""";
    private const string binding = """
h={a:[1,2],b:false};h.delete_if{|one|puts one.class,one;false};h.delete_if{|a,b,c|puts a,b,c;false};h.delete_if{puts 'none';false}
h={a:1,b:2};r=h.delete_if{|k,v|next k==:a};puts r.keys
h={a:1};i=0;h.delete_if{|k,v|i=i+1;h[k]=9;redo if i==1;puts k,v;false};puts i,h.values
""";
    private const string control = """
h={a:1,b:2,c:3};r=h.delete_if{|k,v|break 17 if k==:b;true};puts r,h.keys;h[:after]=7;puts h.values
h={a:1,b:2,c:3};begin;h.delete_if{|k,v|begin;raise 'failure' if k==:b;true;ensure;puts k;end};rescue RuntimeError=>e;puts e.message;end;puts h.keys;h[:after]=9;puts h.length
class C;def run(h);h.delete_if{|k,v|begin;return 19 if k==:b;true;ensure;puts k;end};end;end
h={a:1,b:2,c:3};puts C.new.run(h),h.keys;h[:after]=11;puts h.length
r=->(h){h.delete_if{|k,v|return 23 if k==:b;true}};h={a:1,b:2};puts r.call(h),h.keys;h[:after]=13;puts h.length
""";
    private const string mutations = """
h={a:1,b:2,c:3,d:4};h.delete_if{|k,v|puts k,v;if k==:a;h[:b]=17;h.delete(:c);end;k==:d};puts h.keys,h.values
h={a:1,b:2};h.delete_if{|k,v|puts k,v;h.clear;true};puts h.length;h[:after]=7;puts h.keys
h={a:1,b:2,c:3};h.delete_if{|k,v|puts k,v;h.delete(k);true};puts h.length
h={a:1,b:2};h.delete_if{|k,v|h.replace(h);h[k]=19;false};puts h.keys,h.values
h={a:1,b:2,c:3};h.delete_if{|k,v|if k==:a;h.shift;end;true};puts h.length
h={a:1,b:2,c:3};h.delete_if{|k,v|if k==:a;h.delete_if{|x,y|x==:b};end;false};puts h.keys
""";
    private const string guards = """
h={a:1,b:2};begin;h.delete_if{|k,v|h[:new]=7};rescue RuntimeError=>e;puts e.message;end;puts h.keys;h[:after]=9;puts h.length
h={a:1};begin;h.delete_if{|k,v|h.replace({z:7})};rescue RuntimeError=>e;puts e.message;end;h[:after]=11;puts h.keys
h={a:1};h.delete_if{|k,v|begin;h.rehash;rescue RuntimeError=>e;puts e.message;end;begin;h.compare_by_identity;rescue RuntimeError=>e;puts e.message;end;false};puts h.keys
h={a:1,b:2};h.delete_if{|k,v|h.each_key{|x|break};begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end;false};h[:after]=13;puts h.keys
h={a:1,b:2};h.each{|pair|h.delete_if{|k,v|k==:b};begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end};h[:after]=17;puts h.keys
h={a:1};h.delete_if{|k,v|h.clear;begin;h.rehash;rescue RuntimeError=>e;puts e.message;end;begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end;false};h[:after]=19;puts h.keys
""";
    private const string enumerator = """
h={a:1,b:2};e=h.delete_if;puts e.class,e.size;h[:c]=3;puts e.size,e.each.class;r=e.each{|k,v|puts k,v;k==:b};r[:proof]=7;puts h.keys,e.size
f=e.each(9);puts f.class,f.size,e.size;begin;f.each{|k,v|true};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << h
 def delete_if(x=17);puts 'late',x;yield :key,23;29;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :delete_if
end
puts e.size,e.each{|k,v|puts k,v;false},f.each{|k,v|puts k,v;false}
""";
    private const string dispatch = """
module Wrap;def delete_if;puts 'prefix';super;end;end
class Child<Hash;prepend Wrap;end
h=Child.new;h[:a]=1;puts h.delete_if{|k,v|true}.class,h.length
class Child;private :delete_if;def hidden;delete_if{|k,v|false};end;end
puts h.hidden.class;begin;h.delete_if{};rescue NoMethodError;puts 'private';end
class << h;def delete_if;31;end;end;puts h.delete_if
""";
    private const string metadata = """
class Child<Hash;def initialize(d);@value=[];super(d);end;def value;@value;end;end
h=Child.new([]);h[:a]=1;h[:b]=2;class << h;def marker;17;end;end
r=h.delete_if{|k,v|k==:a};r.value<<19;r.default<<23;puts r.class,h.marker,h.value,h.default,h.keys
h=Hash.new{|owner,key|raise 'default called'};h[:a]=1;h.delete_if{|k,v|true};puts h.default_proc.class,h.length
h={}.compare_by_identity;a='a';b='a';h[a]=1;h[b]=2;h.delete_if{|k,v|v==1};puts h.compare_by_identity?,h.length,h[b],h[a]
h={};40.times{|i|h[i]=i};h.delete_if{|k,v|k!=39};puts h.keys,h.values;h.delete_if{true};puts h.length;h[:after]=7;puts h.keys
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
 def reject!;raise 'reject';end
end
class String;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end
h.delete_if{|k,v|puts k,v;v};h.each_key{|k|puts k};puts h.delete_if.size
""";
    [Theory][InlineData(false)][InlineData(true)]
    public void StableDeletionPreservesMetadataAndClearsPayloads(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "class Child<Hash;def initialize(d);@payload=[];super(d);end;end;$d=[];$v=[];$h=Child.new($d);40.times{|i|$h[i]=i};$h[:live]=$v;class << $h;def marker;17;end;end", json);
        var globals = Globals(runtime); var h = Reference(globals["$h"]!);
        var entries = (IList)Field(h, "entries")!; var old = entries.Cast<object>().ToArray();
        var singleton = Field(h, "singletonClass"); var ivars = Field(h, "instanceVariables");
        h.GetType().GetProperty("IsKeywordArguments")!.SetValue(h, true);
        var iterator = ((IEnumerable)Property(h, "Entries")).GetEnumerator(); Assert.True(iterator.MoveNext());
        Run(runtime, "$r=$h.delete_if{|k,v|k!=:live}", json);
        Assert.Same(h, Reference(globals["$r"]!)); Assert.Equal(1, Property(h, "Count")); Assert.Equal(41, entries.Count);
        foreach (var entry in old.Take(40))
        {
            Assert.False((bool)Property(entry, "IsLive"));
            Assert.True((bool)Property(Property(entry, "Key"), "IsUnset"));
            Assert.True((bool)Property(Property(entry, "Value"), "IsUnset"));
        }
        Assert.True(iterator.MoveNext()); Assert.False(iterator.MoveNext()); ((IDisposable)iterator).Dispose();
        Assert.Single(entries.Cast<object>()); Assert.Same(old[40], entries[0]);
        Assert.Same(singleton, Field(h, "singletonClass")); Assert.Same(ivars, Field(h, "instanceVariables"));
        Assert.True((bool)Property(h, "IsKeywordArguments")); Assert.Same(Reference(globals["$d"]!), Reference(Property(h, "DefaultValue")));
        Assert.Same(Reference(globals["$v"]!), Reference(Property(old[40], "Value")));
        Assert.True((bool)Field(h, "hasStAssociationLookup")!); Assert.Equal(0, Field(h, "traversalDepth"));
        Assert.Equal(0, Field(h, "checkedIterationDepth")); Assert.Null(Field(h, "checkedInsertionError"));
        Run(runtime, "$h.default_proc=->(a,b){raise 'default called'};$p=$h.default_proc;$h.delete_if{false}", json);
        Assert.Same(Reference(globals["$p"]!), Reference(Property(h, "DefaultProc")));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void CallbackSelfDeletionAndFindReentryNeverResurrectSlots(bool json)
    {
        // Native physical stale-slot/postlookup behavior is a bounded difference;
        // this host probe asserts managed stable-entry safety only.
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$h={'abc'=>7};$q='abc';class << $q;def eql?(v);$h.delete_if{|k,v|true};true;end;private :eql?;end;$result=$h[$q]", json);
        var globals = Globals(runtime); var h = Reference(globals["$h"]!);
        Assert.Equal(0, Property(h, "Count")); Assert.Empty((IEnumerable)Field(h, "entries")!);
        Run(runtime, "$h={'abc'=>7};$h[$q]=23;raise 'lost write' if $h.length!=1 || $h['abc']!=23", json);
        Run(runtime, "$h={a:1,b:2};$h.delete_if{|k,v|$h.delete(k);true};$h[:after]=29", json);
        h = Reference(globals["$h"]!); Assert.Equal(1, Property(h, "Count")); Assert.Equal(0, Field(h, "traversalDepth"));
        Assert.Equal(0, Field(h, "checkedIterationDepth")); Assert.Null(Field(h, "checkedInsertionError"));
    }
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedDispatchUsesCurrentVisibilityAndBody(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:1};$e=$h.delete_if", json);
        using var prepared = runtime.PrepareBytecode("puts $h.delete_if{|k,v|false}.class", useJson: json);
        prepared.Execute(); Run(runtime, "class Hash;def delete_if;23;end;end", json); prepared.Execute();
        Run(runtime, "class Hash;private :delete_if;end", json); Assert.Throws<RubyRaisedException>(() => prepared.Execute());
        Run(runtime, "puts $e.each{|k,v|false};class << $h;def delete_if;[];end;end", json); prepared.Execute();
        Assert.Equal("Hash\nInteger\n23\nArray\n", output.ToString());
    }
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => Property(value, "Reference");
    private static object Property(object value, string name) => value.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value)!;
    private static object? Field(object value, string name)
    {
        for (var type = value.GetType(); type is not null; type = type.BaseType)
        {
            var field = type.GetField(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field is not null) return field.GetValue(value);
        }
        throw new InvalidOperationException(name);
    }

}
