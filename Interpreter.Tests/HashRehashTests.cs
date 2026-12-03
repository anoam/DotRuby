using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashRehashTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        {
            yield return ["multi-collapse", multi_collapse, "1ef4c2ae0c3b27b662d096544f38c6bc46dee79faa6c724fbebd2d42665bfc3c", true, json, optimize, exits];
            yield return ["basic", basic, "515f4e8582b876188e76842e31bd7d2208252311c8afecdc70c0d14ba173a0de", false, json, optimize, exits];
            yield return ["identity", identity, "ae72519da9533b7c1902460d0c6385f3bdab40e5b7301fa544db0f2c6a4b94f8", false, json, optimize, exits];
            yield return ["guards", guards, "576ca1c8f40d5ff5e2e5e2780bef73128a3012cc44e9424494efe9e743d64fe7", false, json, optimize, exits];
            yield return ["dispatch", dispatch, "c9bbc1e5d18ac2f4fefae1e15f29340417941d73538aa737b80a21413f7cef7a", false, json, optimize, exits];
            yield return ["encoding", encoding, "4601884d459df20fc1e121df76307caee5f87ea0d8d2a628fd7be3d1234a73d7", false, json, optimize, exits];
            yield return ["collapse", collapse, "2b0caff89bf35efa8ae98eb7920846d81db8241644525fa04c0fe530b6d92dc5", true, json, optimize, exits];
            yield return ["callbacks", callbacks, "99869ebfa15cd469da570a4d07bbb98fb847d33df2e0f4a6726d1c7b108b089b", true, json, optimize, exits];
            yield return ["failure", failure, "84769cf6d22db779c895e6aadca3e83381e8c98b5a96d36233f5c2144f476f66", true, json, optimize, exits];
            yield return ["mutation", mutation, "9346853a24eaaf82b3577a4aa39f62984b9258f28407f64bed36dbee335f7bb4", true, json, optimize, exits];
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
    public void RebuildPreservesReferencesMetadataPhaseAndObservesOnlyNormalStringCache(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        InstallKeys(runtime, json);
        var globals = Globals(runtime);
        var key = Reference(globals["$a"]!);
        var codeRange = key.GetType().GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var identityMode in new[] { false, true })
        foreach (var phase in new[] { false, true })
        foreach (var saved in new[] { "Unknown", "SevenBit", "Valid", "Broken" })
        {
            Run(runtime, "$h=Hash.new([]);$h[$a]=[];$default=$h.default;$value=$h[$a]", json);
            if (phase) Run(runtime, "9.times{|i|$h[i]=i};9.times{|i|$h.delete(i)}", json);
            if (identityMode) Run(runtime, "$h.compare_by_identity", json);
            var hash = Reference(globals["$h"]!);
            var entry = ((IEnumerable)Field(hash, "entries")!).Cast<object>().Single(e => (bool)Property(e, "IsLive"));
            var defaultValue = Property(hash, "DefaultValue");
            codeRange.SetValue(key, Enum.Parse(codeRange.FieldType, saved));
            Run(runtime, "$h.rehash;raise 'value' if $h[$a]!=$value;raise 'default' if $h.default!=$default", json);
            Assert.Equal(identityMode || saved != "Unknown" ? saved : "SevenBit", codeRange.GetValue(key)!.ToString());
            Assert.Same(entry, ((IEnumerable)Field(hash, "entries")!).Cast<object>().Single());
            Assert.Same(key, Reference(Property(entry, "Key")));
            Assert.Same(Reference(defaultValue), Reference(Property(hash, "DefaultValue")));
            Assert.Equal(identityMode || phase, Field(hash, "hasStAssociationLookup"));
            Assert.False((bool)Property(key, "IsFrozen"));
            Run(runtime, "$h.clear;$h.rehash", json);
            Assert.Equal(identityMode || phase, Field(hash, "hasStAssociationLookup"));
            Assert.Equal(0, Field(hash, "traversalDepth"));
            Assert.Equal(0, Field(hash, "checkedIterationDepth"));
        }
        Run(runtime, "def keywords(**rest);$h=rest;end;keywords(a:1)", json);
        var keywordHash = Reference(globals["$h"]!);
        var keywordFlag = Property(keywordHash, "IsKeywordArguments");
        Run(runtime, "$h.rehash", json);
        Assert.Equal(keywordFlag, Property(keywordHash, "IsKeywordArguments"));
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void OrdinaryFindKeepsLiveSurvivorAndNeverRevivesDeletedOriginal(bool json)
    {
        // Native freed-table and small-AR postcheck traces remain explicitly
        // bounded; this verifies the managed stable logical Entry contract.
        var runtime = new RubyInterpreter(TextWriter.Null);
        InstallKeys(runtime, json);
        Run(runtime, "$h={};$h[$a]=7;$q='a';class<<$q;def eql?(v);$h.rehash;true;end;private :eql?;end", json);
        var globals = Globals(runtime);
        var hash = Reference(globals["$h"]!);
        var original = ((IEnumerable)Field(hash, "entries")!).Cast<object>().Single();
        Run(runtime, "raise 'live find' if $h[$q]!=7", json);
        Assert.Same(original, ((IEnumerable)Field(hash, "entries")!).Cast<object>().Single());
        Run(runtime, "$h[$b]=19;$b.slice!(0);$b<<'a';$delete=true;class Key;def eql?(v);if $delete;$delete=false;$h.delete($a);end;super;end;private :eql?;end;raise 'dead find' if $h[$q]!=nil;raise 'rebuilt payload' if $h['a']!=19 || $h.length!=1", json);
        Assert.False((bool)Property(original, "IsLive"));
        Assert.Null(Reference(Property(original, "Key")));
        Assert.Null(Reference(Property(original, "Value")));
        Assert.NotSame(original, ((IEnumerable)Field(hash, "entries")!).Cast<object>().Single());
        Assert.Equal(0, Field(hash, "traversalDepth"));
        Assert.Equal(0, Field(hash, "checkedIterationDepth"));
    }
    [Theory][InlineData(false, false)][InlineData(false, true)][InlineData(true, false)][InlineData(true, true)]
    public void PreparedCallsObserveCurrentMethodAndPrivateVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={}", json);
        using var prepared = runtime.PrepareBytecode("puts $h.rehash.class", useJson: json);
        prepared.Execute();
        Run(runtime, "class Hash;def rehash;17;end;end", json);
        prepared.Execute();
        Run(runtime, "class Hash;private :rehash;end", json);
        Assert.Throws<RubyRaisedException>(() => prepared.Execute());
        Assert.Equal("Hash\nInteger\n", output.ToString());
    }
    private const string basic = """
h=Hash.new(17);puts h.rehash{raise 'block'}.class,h.default,h.empty?,h.compare_by_identity?;h[:a]=nil;h[:b]=false;h[7]=19;puts h.rehash.class,h.keys,h.values,h[:missing];h.rehash[:c]=23;puts h[:c];h.clear;puts h.rehash.class,h.empty?
h=Hash.new{|a,b|b};puts h.rehash.default_proc.class,h[:missing];class Child<Hash;def initialize;@v=[];super(29);end;def v;@v;end;end;h=Child.new;class<<h;def marker;31;end;end;h[:a]=[];h.rehash.v<<37;puts h.class,h.default,h.marker,h.v,h[:a].class
""" + "\n";
    private const string identity = """
a='abc';b='abc';h=Hash.new(17).compare_by_identity;h[a]=19;h[b]=23;a<<'x';puts h.rehash.class,h.compare_by_identity?,h.length,h[a],h[b],h['abc'],h.keys;h.clear;puts h.rehash.compare_by_identity?,h.default
class Key;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end;k=Key.new;h={}.compare_by_identity;h[k]=29;puts h.rehash[k],h.compare_by_identity?
a=1.25;b=1.25;c=9223372036854775808;d=9223372036854775808;h[a]=31;h[b]=37;h[c]=41;h[d]=43;h.rehash;puts h.length,h[a],h[b],h[c],h[d]
""" + "\n";
    private const string guards = """
[false,true].each do |identity|;[:each,:each_key,:each_value].each do |m|;h={a:1};h.compare_by_identity if identity;begin;if m==:each;h.each{|p|h.rehash};elsif m==:each_key;h.each_key{|p|h.rehash};else;h.each_value{|p|h.clear;h.rehash};end;rescue RuntimeError=>e;puts e.message;end;puts h.compare_by_identity?,h.length;h[:after]=7;puts h.rehash[:after];end;end
h={a:1};h.each do |p|;begin;h.rehash(1);rescue ArgumentError=>e;puts e.message;end;end;puts h.rehash{break 99}.class
""" + "\n";
    private const string dispatch = """
module Wrap;def rehash;puts 'wrap';super;end;end;class Child<Hash;prepend Wrap;end;h=Child.new;puts h.rehash.class;class Child;private :rehash;def hidden;rehash;end;end;puts h.hidden.class;begin;h.rehash;rescue NoMethodError;puts 'private';end
h={};begin;h.rehash(1,2);rescue ArgumentError=>e;puts e.message;end;puts h.rehash{raise 'block'}.class
""" + "\n";
    private const string encoding = """
h={};a="a\xFFb";a.slice!(-2);h[a]=7;puts h['ab'];h.rehash;puts h['ab'],h['ab'.b],h.keys[0].encoding.name
s="aéb";s.slice!(1);h={s=>11};h.rehash;puts h['ab'],h['ab'.b];class String;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end;h.rehash;puts h['ab']
""" + "\n";
    private const string collapse = """
[false,true].each do |large|;$h=Hash.new(17);if large;9.times{|i|$h[i]=i};$h.clear;end;$a.slice!(0,99);$a<<'a';$b.slice!(0,99);$b<<'b';$h[$a]=[7];$h[:middle]=false;$h[$b]=[19];$b.slice!(0);$b<<'a';puts $h.length,$h[$b].class;$h.rehash;puts $h.length,$h.keys,$h.values,$h.default;$h.keys[0]<<'x';puts $a,$b;puts $h[$a];$h.rehash;puts $h[$a].class;end
""" + "\n";
    private const string callbacks = """
$h=Hash.new(17);9.times{|i|$h[i]=i};$h.clear;$h[$a]=7;$h[:middle]=11;$h[$b]=19;$b.slice!(0);$b<<'a';$active=true
class Key;def eql?(v);if $active;puts self,v;begin;$h[:new]=23;rescue RuntimeError=>e;puts e.message;end;begin;$h.rehash;rescue RuntimeError=>e;puts e.message;end;$h.default=29;end;super;end;private :eql?;end
$h.rehash;$active=false;puts $h.keys,$h.values,$h.default,$h[:new]
""" + "\n";
    private const string failure = """
$h=Hash.new(17);9.times{|i|$h[i]=i};$h.clear;$h[$a]=7;$h[:middle]=11;$h[$b]=19;$h[$c]=23;$b.slice!(0);$b<<'a';$active=true
class Key;def eql?(v);if $active;$h[:middle]=31;$h.delete(:middle);$h.default=37;raise 'failure';end;super;end;private :eql?;end
begin;$h.rehash;rescue RuntimeError=>e;puts e.message;end;$active=false;puts $h.length,$h.keys,$h.values,$h.default,$h[$a],$h[$b];$h[:after]=41;puts $h[:after];$h.rehash;puts $h.length,$h.keys,$h.values
""" + "\n";
    private const string mutation = """
$h={};9.times{|i|$h[i]=i};$h.clear;$h[$a]=7;$h[$b]=19;$h[$c]=23;$b.slice!(0);$b<<'a';$active=true
class Key;def eql?(v);if $active;$h.delete($c);$h[$a]=31;$active=false;end;super;end;private :eql?;end
$h.rehash;puts $h.keys,$h.values,$h.length,$h[$a],$h[$c];$h[:after]=41;puts $h[:after]
""" + "\n";
    private const string multi_collapse = """
[false,true].each do |large|
 $h={};if large;9.times{|i|$h[i]=i};$h.clear;end
 $a.slice!(0,99);$a<<'a';$b.slice!(0,99);$b<<'b';$c.slice!(0,99);$c<<'c'
 $h[$a]=7;$h[:middle]=11;$h[$b]=19;$h[$c]=23;$b.slice!(0);$b<<'a';$c.slice!(0);$c<<'a'
 $h.rehash;puts $h.keys,$h.values,$h.length
 $h={};if large;9.times{|i|$h[i]=i};$h.clear;end
 $b.slice!(0);$b<<'b';$c.slice!(0);$c<<'c';$h[$a]=29;$h[$b]=31;$h[$c]=37;$c.slice!(0);$c<<'a'
 $h.rehash;puts $h.keys,$h.values,$h.length
end
""" + "\n";
}
