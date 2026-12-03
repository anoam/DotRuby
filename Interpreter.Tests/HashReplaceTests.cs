using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashReplaceTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        {
            yield return ["basic", basic, "fecc8b6d4e3fcc0a22253ea887439daa75bce73119056e23fd55ddc3afcca911", json, optimize, exits];
            yield return ["conversion", conversion, "4fda0dbc8b279fc326e8f2f1284a53d8c47df81a4c4d7d5dd914438b22964193", json, optimize, exits];
            yield return ["defaults", defaults, "5ce8693272413ab59a164ffb41d3b7e3e3f5beefde3166e02e8032d5724fba46", json, optimize, exits];
            yield return ["metadata_bypass", metadata_bypass, "24290a9496a6422c3b0541aa794a85e0a4d056293268df57532b07e4f56f0832", json, optimize, exits];
            yield return ["dispatch", dispatch, "5220b1072217893e74962e4f5268e16e8862d05df372dc9f5cc772cd851fc49b", json, optimize, exits];
            yield return ["conversion_mutation", conversion_mutation, "9d35a9ab39c586f554f7bf09229171ae952f882b68ef90f5c487cdea2de8094a", json, optimize, exits];
            yield return ["guard", guard, "b0029d832f0804160f340a9d3483acad10e3d0eac8356aa5d7d3424d9f63626b", json, optimize, exits];
            yield return ["phases", phases, "8449f0df10c2defd28943ae603ed29ac29ab41899050537b75017a8ef8038661", json, optimize, exits];
            yield return ["captured_hash", captured_hash, "fca0bf8e79bd2ce5626635ab54705ee183785895b5cc447cd944e93f84134e0a", json, optimize, exits];
        }
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        Run(runtime, source, json);
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    private const string basic = """
a=[];s={b:nil,a:false,c:a};h={old:7};r=h.replace(s){raise 'unused'};r[:proof]=17;puts h.keys,h.values,h.length,s.length;s[:c]<<23;puts h[:c];h[:c]<<29;puts s[:c];s.delete(:b);puts h.key?(:b);h.delete(:a);puts s.key?(:a)
h.replace({});puts h.empty?,h.default,h.default_proc
h={a:1};class << h;def to_hash;raise 'self conversion';end;end;puts h.replace(h).length
""";

    private const string conversion = """
class C
 def initialize(v);@v=v;end
 def to_hash;puts 'convert';@v;end
 private :to_hash
end
h=Hash.new(17);h[:old]=1;puts h.replace(C.new({new:23})).keys
for x in [nil,false,true,1,'x',:x,[],Object.new]
 begin;h.replace(x);rescue TypeError=>e;puts e.message;end
end
for x in [nil,false,1,'x']
 begin;h.replace(C.new(x));rescue TypeError=>e;puts e.message;end
end
puts h.keys,h.default
begin;h.replace;rescue ArgumentError=>e;puts e.message;end
begin;h.replace({},{});rescue ArgumentError=>e;puts e.message;end
puts h.replace(a:31).values
class H < Hash;def to_hash;raise 'typed conversion';end;end
s=H.new(37);s[:x]=41;puts h.replace(s).values,h.default
""";

    private const string defaults = """
d=[];s=Hash.new(d);s[:a]=nil;h=Hash.new {raise 'old proc'};h[:old]=1;h.replace(s);puts h.keys,h[:a],h[:x],h.default_proc;h.default<<7;puts d,s.default
s=Hash.new {|owner,key| owner[key]=[key]};h.replace(s);puts h.default,h.default_proc.class,h[:x],s.length,h.length;h.default_proc.call(s,:y);puts s.keys,h.keys
h.replace({});puts h.default,h.default_proc,h[:x]
s=Hash.new(false);h.replace(s);puts h.default,h[:x]
s=Hash.new;s.default=s;h.replace(s);h.default[:proof]=43;puts s[:proof],h.key?(:proof)
""";

    private const string metadata_bypass = """
class H < Hash
 def initialize(v);@v=v;super(17);end
 def value;@v;end
end
h=H.new([7]);s=H.new([23]);h[:old]=1;s[:a]=29
class << h;def marker;31;end;end
class << s
 def marker;37;end
 def to_hash;raise 'to_hash';end
 def default;raise 'default';end
 def default_proc;raise 'default_proc';end
 def each;raise 'each';end
 def keys;raise 'keys';end
 def values;raise 'values';end
 def to_a;raise 'to_a';end
 def length;raise 'length';end
 def [];raise 'get';end
end
class String;def hash;raise 'hash';end;def eql?(o);raise 'eql';end;end
puts h.replace(s).class,h.value,h.marker,h[:a],h.default
h.value<<41;puts s.value,h.value
""";

    private const string dispatch = """
module P
 def replace(v);puts 'prefix';super;end
end
class Hash;prepend P;end
h={a:1};puts h.replace({b:2}).keys
class Hash;private :replace;def hidden(v);replace(v);end;end
puts h.hidden({c:3}).keys
begin;h.replace({});rescue NoMethodError;puts 'private';end
class << h;def replace(v);53;end;end
puts h.replace({})
""";

    private const string conversion_mutation = """
class C
 def initialize(h,s,mode);@h=h;@s=s;@mode=mode;end
 def to_hash
  @h[:side]=71;@s[:during]=73
  if @mode==1;raise 'failure';end
  if @mode==2;return false;end
  if @mode==3;@h.replace({nested:79});end
  @s
 end
 private :to_hash
end
for mode in [0,1,2,3]
 h=Hash.new(17);h[:old]=67;s=Hash.new(19);s[:new]=69
 begin;h.replace(C.new(h,s,mode));rescue RuntimeError=>e;puts e.message;rescue TypeError=>e;puts e.message;end
 puts h.keys,h.values,h.default
end
class SelfProxy;def initialize(h);@h=h;end;def to_hash;@h;end;end
h=Hash.new(83);h[:a]=1;puts h.replace(SelfProxy.new(h)).length,h.default
""";

    private const string guard = """
class C;def to_hash;puts 'unexpected conversion';{};end;end
for source in [{},C.new,nil]
 h={a:1,b:2};q=Object.new
 class << q;def owner=(h);@h=h;end;def other=(s);@s=s;end;def ==(v);@h.replace(@s);false;end;end
 q.owner=h;q.other=source
 begin;h.assoc(q);rescue RuntimeError=>e;puts e.message;end
 puts h.length;h[:after]=7;puts h.length
end
h={a:1};q=Object.new
class << q;def owner=(h);@h=h;end;def ==(v);@h.replace(@h);true;end;end
q.owner=h;puts h.assoc(q),h.length
""";

    private const string phases = """
for grow_receiver in [false,true]
 for grow_source in [false,true]
  h={};s={};if grow_receiver;9.times{|i|h[i]=i};h.clear;end;if grow_source;9.times{|i|s[i]=i};s.clear;end
  s['abc']=17;h.replace(s);q='abc';pair=h.assoc(q);q<<'x';puts grow_receiver,grow_source,pair[0].length
 end
end
h={};9.times{|i|h[i]=i};h.clear;h.replace({});h['abc']=17;q='abc';pair=h.assoc(q);q<<'x';puts pair[0].length
""";

    private const string captured_hash = """
s={};key='abc';class << key;def eql?(v);raise 'copied eql';end;private :eql?;end
s[key]=17;key<<'x';h={old:1};h.replace(s);puts h.length,h.keys[0].length,h[key],h['abc'],s[key],h.default
""";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedReplaceUsesCurrentDefinitionAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={old:1};$s={new:2}", json);
        using var call = runtime.PrepareBytecode("puts $h.replace($s).keys", useJson: json);
        call.Execute();
        Run(runtime, "class Hash;def replace(v);v;end;end", json);
        call.Execute();
        Run(runtime, "class Hash;private :replace;end", json);
        Assert.Throws<RubyRaisedException>(() => call.Execute());
        Run(runtime, "class << $h;def replace(v);{singleton:3};end;end", json);
        call.Execute();
        Assert.Equal("new\nnew\nsingleton\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PayloadCopyRetainsReceiverMetadataAndCapturedHashesWithoutSharingEntries(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "class H < Hash;def initialize(v);@v=v;super;end;end;$d=[];$key='abc';$s=H.new($d);$s[$key]=[];$s[:dead]=1;$s.delete(:dead);$h=H.new(17);$h[:old]=[];class << $h;def marker;31;end;end", json);
        var globals = Globals(runtime);var source = Reference(globals["$s"]!);var hash = Reference(globals["$h"]!);
        var sourceEntries = (IList)Field(source, "entries");var sourceEntry = sourceEntries[0]!;
        var key = Reference(Property(sourceEntry, "Key"));var value = Reference(Property(sourceEntry, "Value"));
        var range = key.GetType().GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        range.SetValue(key, Enum.Parse(range.FieldType, "Broken"));
        var nominal = ((RubyObject)hash).Class;var singleton = Field(hash, "singletonClass");var ivars = Field(hash, "instanceVariables");
        hash.GetType().GetProperty("IsKeywordArguments")!.SetValue(hash, true);
        Run(runtime, "$h.replace($s)", json);
        var copied = ((IList)Field(hash, "entries"))[0]!;
        Assert.NotSame(sourceEntry, copied);Assert.Same(key, Reference(Property(copied, "Key")));Assert.Same(value, Reference(Property(copied, "Value")));
        Assert.Equal(Property(sourceEntry, "StringHash"), Property(copied, "StringHash"));Assert.Equal("Broken", range.GetValue(key)!.ToString());
        Assert.Same(nominal, ((RubyObject)hash).Class);Assert.Same(singleton, Field(hash, "singletonClass"));Assert.Same(ivars, Field(hash, "instanceVariables"));Assert.True((bool)Property(hash, "IsKeywordArguments"));
        Assert.Same(Reference(globals["$d"]!), Reference(Property(hash, "DefaultValue")));
        Run(runtime, "$h[:abc]=19;$h.clear;raise 'source' if $s.length!=1 || $s.default.length!=0", json);
        Assert.True((bool)Property(sourceEntry, "IsLive"));Assert.Same(key, Reference(Property(sourceEntry, "Key")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplacementReleasesOldPayloadsAndLeavesActiveStorageTraversalSafe(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$a=[];$h={a:$a,b:[]};$s={new:[]};$s.default_proc=->(a,b){b}", json);
        var hash = Reference(Globals(runtime)["$h"]!);var storage = (IList)Field(hash, "entries");var oldEntries = storage.Cast<object>().ToArray();
        var iterator = ((IEnumerable)Property(hash, "Entries")).GetEnumerator();Assert.True(iterator.MoveNext());var yielded = iterator.Current;
        Run(runtime, "$h.replace($s);$h[:after]=1", json);
        Assert.Equal(4, storage.Count);Assert.Equal(2, Property(hash, "Count"));
        foreach (var entry in oldEntries)
        {
            Assert.False((bool)Property(entry, "IsLive"));
            foreach (var name in new[] { "Key", "Value" })
                Assert.True((bool)Property(Property(entry, name), "IsUnset"));
        }
        Assert.Same(Reference(Globals(runtime)["$a"]!), Reference(yielded.GetType().GetField("Item2")!.GetValue(yielded)!));
        Assert.False(iterator.MoveNext());((IDisposable)iterator).Dispose();Assert.Equal(0, Field(hash, "traversalDepth"));
        Run(runtime, "$s.clear;raise 'shared storage' if $h.length!=2;raise 'proc' if $h[:missing]!=:missing", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReplaceDuringStringSearchCannotResurrectRemovedEntry(bool json)
    {
        // Native physical AR/ST stale pointers can return removed data. This
        // checks the retained managed logical safety bound rather than claiming
        // exact native callback traces.
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$h={'abc'=>17};$q='abc';class << $q;def eql?(v);$h.replace({new:23});true;end;private :eql?;end;$found=$h[$q]", json);
        Run(runtime, "raise 'resurrection' if $found!=nil || $h.length!=1 || $h[:new]!=23;$h[:after]=29", json);
        var hash = Reference(Globals(runtime)["$h"]!);Assert.Equal(0, Field(hash, "traversalDepth"));
        Run(runtime, "$h={'abc'=>17};class << $q;def eql?(v);$h.replace({new:31});raise 'after replace';end;private :eql?;end;begin;$h[$q];rescue RuntimeError;end;raise 'partial' if $h.length!=1 || $h[:new]!=31;$h[:after]=37", json);
        Assert.Equal(0, Field(Reference(Globals(runtime)["$h"]!), "traversalDepth"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OnlyArSourceIntoRetainedStReceiverRehashesMutableSubclassKeys(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "class S < String;def hash;raise 'hash override';end;end;$type=S;$seed='abc'", json);
        var globals = Globals(runtime);var seed = Reference(globals["$seed"]!);var encoding = Property(seed, "Encoding");
        var constructor = seed.GetType().GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        foreach (var receiverSt in new[] { false, true })
        foreach (var sourceSt in new[] { false, true })
        {
            var key = constructor.Invoke([Reference(globals["$type"]!), encoding, Encoding.UTF8.GetBytes("abc")]);
            globals["$key"] = typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!
                .GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [key]);
            Run(runtime, "$h={};$s={}", json);
            if (receiverSt) Run(runtime, "9.times{|i|$h[i]=i};$h.clear", json);
            if (sourceSt) Run(runtime, "9.times{|i|$s[i]=i};$s.clear", json);
            Run(runtime, "$s[$key]=17;$key << 'x'", json);
            var source = Reference(globals["$s"]!);var oldHash = Property(((IList)Field(source, "entries"))[0]!, "StringHash");
            var range = key.GetType().GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
            range.SetValue(key, Enum.Parse(range.FieldType, "Unknown"));
            Run(runtime, "$h.replace($s)", json);
            var copied = ((IList)Field(Reference(globals["$h"]!), "entries"))[0]!;
            Assert.Same(key, Reference(Property(copied, "Key")));
            Assert.Equal(oldHash, Property(((IList)Field(source, "entries"))[0]!, "StringHash"));
            if (receiverSt && !sourceSt)
            {
                Assert.NotEqual(oldHash, Property(copied, "StringHash"));
                Assert.NotEqual("Unknown", range.GetValue(key)!.ToString());
            }
            else
            {
                Assert.Equal(oldHash, Property(copied, "StringHash"));
                Assert.Equal("Unknown", range.GetValue(key)!.ToString());
            }
            Run(runtime, $"puts {(receiverSt ? "true" : "false")},{(sourceSt ? "true" : "false")},$h['abcx'],$h['abc'],$s['abcx'],$h.length", json);
        }
        // Native ar_to_st.rb uses String subclass allocation, supplied through
        // the host here because ordinary String-subclass.new remains bounded.
        Assert.Equal("a289d03ef2a9002f1b9cd208995b6aa2c4164bb59a0ed75ba03d4ba2bcb40d61",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    private static object Property(object target, string name) => target.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(target)!;
    private static object Field(object target, string name)
    {
        for (var type = target.GetType(); type is not null; type = type.BaseType)
            if (type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic) is { } field)
                return field.GetValue(target)!;
        throw new InvalidOperationException(name);
    }
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Run(RubyInterpreter runtime, string source, bool json)
    {
        using var script = runtime.PrepareBytecode(source, useJson: json);script.Execute();
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
