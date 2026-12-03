using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashInvertTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        foreach (var item in cases)
            yield return [item.Name, item.Source, item.Expected, item.Name == "retained", json, optimize, exits];
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool retained, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        if (retained) InstallKeys(runtime, json);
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
    private static readonly (string Name, string Source, string Expected)[] cases =
    [
        ("basic", basic, "c87f393c29f9d7ce46e261dd44b3a03b7864484eb66804dae4e272421d07877b"),
        ("metadata", metadata, "56fb7c6738b2093919511b5c5d0ccf7005e671bd8bbb21269b08b9d975bb82d3"),
        ("strings", strings, "3d6d4bc74f5daab213a02cc304b2b6de03f7e9fbcbcc5482fe425b245b634fba"),
        ("dispatch", dispatch, "3c91bd16fa36d20dfdb38379c69361618f62d53356ffe0db558da69237babb78"),
        ("bypass", bypass, "e8407d00ee8e17243170fb41a3a9db9b1b2facd4f86aab4f9475d2296fc10b57"),
        ("mutation", mutation, "ccdab51971e807471aafdcfe927c96d6ad7146c6c842de49e9fb30f398830158"),
        ("guards", guards, "ca947a1947a19ec79741dfaba13185dd2b274b5ca2dd7cf8f8b7f14c427ffb74"),
        ("failure", failure, "1ca354f687fcd1876bedf844df41a84123f0e2893b7e7e0a0ed68f4621e3d7da"),
        ("retained", retained, "72369e7b447f7dc77e7f34a5de95ede07af60e19ee1ef3f25f66547a7fca9438"),
    ];
    private const string basic = """
h={a:1,b:2,c:1,d:nil,e:false,f:nil,g:0};r=h.invert{raise 'ignored'};puts r.class,r.keys,r.values,h.keys,h.values,r.default,r.default_proc,r.compare_by_identity?
r[1]=17;puts h[:a],r[1],{}.invert.class
x=Object.new;y=Object.new;h={a:x,b:y,c:x};r=h.invert;puts r.length,r[x],r[y],r[Object.new]
h={a:'same',b:'same',c:'other'};puts h.invert.keys,h.invert.values
""";
    private const string metadata = """
module Wrap;def invert;puts 'wrap';super;end;end
class Child<Hash;prepend Wrap;def initialize;@mark=[];super(19);end;def marker;@mark;end;end
h=Child.new;h[:a]=7;h.marker<<17;class << h;def marker2;23;end;end
r=h.invert;puts r.class,r.default,r.default_proc,r.compare_by_identity?,h.default,h.marker,h.marker2
h=Hash.new{|a,b|raise 'proc'};h[:a]=false;r=h.invert;puts r.default,r.default_proc,r[:missing],h.default_proc.class
h={}.compare_by_identity;a='same';b='same';h[a]=a;h[b]=b;r=h.invert;puts r.class,r.compare_by_identity?,r.length,r.values
r.values[0]<<'!';puts a,b,r.keys
h.clear;puts h.invert.compare_by_identity?
def keywords(**rest);rest.invert;end;puts keywords(a:1).keys
""";
    private const string strings = """
a='abc';h={a:a,b:a};r=h.invert;a<<'x';puts r.keys,r.values,h.values,r['abc'],r[a]
a="a\xFFb";a.slice!(-2);h={a:a,b:'ab'};r=h.invert;puts r.length,r.keys,r.values,r['ab'],r['ab'.b]
a="aéb";a.slice!(1);r={a:a,b:'ab'}.invert;puts r.length,r.keys,r.values
class String;def hash;raise 'hash';end;def eql?(v);raise 'base eql';end;end
r={a:'same',b:'same'}.invert;puts r.length,r['same']
""";
    private const string dispatch = """
h={a:7};begin;h.invert(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.invert(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.invert(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.invert(**{}).class,h.invert{break 99}.class
module Wrap;def invert;puts 'wrap';super;end;end;class Child<Hash;prepend Wrap;end
h=Child.new;h[:a]=17;puts h.invert.keys;class Child;private :invert;def hidden;invert;end;end;puts h.hidden.keys
begin;h.invert;rescue NoMethodError;puts 'private';end
class << h;def invert;23;end;end;puts h.invert
""";
    private const string bypass = """
h=Hash.new{|a,b|raise 'default proc'};h[:a]='abc';h[:b]='abc'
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
 def to_a;raise 'to_a';end
 def to_hash;raise 'to_hash';end
end
class Hash
 def initialize;raise 'initialize';end
 def []=(k,v);raise 'set';end
end
class String;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end
r=h.invert;puts r.keys,r.values,r.default_proc
""";
    private const string mutation = """
$q='a';$h={a:'a',b:$q,c:'c'};6.times{|i|$h[i]=i}
class << $q
 def eql?(v);puts 'callback',self,v;$h[:b]='current';$h[:c]='future';$h.delete(0);super;end
 private :eql?
end
r=$h.invert;puts r.keys,r.values,$h.keys,$h.values
$q='a';$h={a:'a',b:$q,c:'c'};6.times{|i|$h[i]=i}
class << $q;def eql?(v);$h.delete(:b);$h.delete(:c);super;end;private :eql?;end
r=$h.invert;puts r.keys,r.values,$h.keys
$q='a';$h={a:'a',b:$q,c:'c'};6.times{|i|$h[i]=i}
class << $q;def eql?(v);$h.clear;super;end;private :eql?;end
r=$h.invert;puts r.keys,r.values,$h.length;$h[:after]=17;puts $h[:after]
""";
    private const string guards = """
$q='a';$h={a:'a',b:$q,c:'c'};6.times{|i|$h[i]=i}
class << $q
 def eql?(v)
  begin;$h[:new]=7;rescue RuntimeError=>e;puts e.message;end
  begin;$h.replace({z:9});rescue RuntimeError=>e;puts e.message;end
  begin;$h.rehash;rescue RuntimeError=>e;puts e.message;end
  begin;$h.compare_by_identity;rescue RuntimeError=>e;puts e.message;end
  $h.default=19;super
 end
 private :eql?
end
r=$h.invert;puts r.length,r['a'],$h.default;$h[:after]=23;puts $h[:after]
$active=true;class << $q;def eql?(v);if $active;$active=false;puts $h.invert.length;end;super;end;end
$h.each{|p|r=$h.invert;puts r.length if p[0]==:a};$h[:new]=29;puts $h[:new]
""";
    private const string failure = """
$q='a';$h=Hash.new(17);$h[:a]='a';$h[:b]=$q;$h[:c]='c';6.times{|i|$h[i]=i}
class << $q
 def eql?(v);$h[:c]='changed';$h.delete(0);$h.default=23;raise 'eql failure';end
 private :eql?
end
begin;$h.invert;rescue RuntimeError=>e;puts e.message;end
puts $h.keys,$h.values,$h.default;$h[:after]=29;puts $h[:after]
class << $q;def eql?(v);super;end;end;puts $h.invert.keys,$h.invert.values
""";
    private const string retained = """
$h={a:$a,b:$b,c:$c};$b.slice!(0);$b<<'a';r=$h.invert;puts r.length,r.keys,r.values
r.keys[0]<<'!';puts $a,$b,$c,r.values,$h.values
$h={}.compare_by_identity;$h[$a]=$a;$h[$b]=$b;$h[$c]=$c;r=$h.invert;puts r.compare_by_identity?,r.length,r.keys,r.values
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
    [Theory][InlineData(false, false)][InlineData(false, true)][InlineData(true, false)][InlineData(true, true)]
    public void PreparedCallsObserveCurrentMethodAndPrivateVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:7}", json);
        using var prepared = runtime.PrepareBytecode("puts $h.invert.class", useJson: json);
        prepared.Execute(); Run(runtime, "class Hash;def invert;17;end;end", json); prepared.Execute();
        Run(runtime, "class Hash;private :invert;end", json); Assert.Throws<RubyRaisedException>(() => prepared.Execute());
        Run(runtime, "class << $h;def invert;[];end;end", json); prepared.Execute();
        Assert.Equal("Hash\nInteger\nArray\n", output.ToString());
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void OutputPhaseUsesInitialLogicalSourceCountAndStartsNormalWithoutMetadata(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        foreach (var identity in new[] { false, true })
        foreach (var retainedSt in new[] { false, true })
        foreach (var size in new[] { 0, 1, 8, 9, 12 })
        foreach (var collapse in new[] { false, true })
        {
            Run(runtime, "class Child<Hash;def mark;@mark=[];end;end;$h=Child.new([]);$h.mark;class << $h;def marker;17;end;end", json);
            if (retainedSt) Run(runtime, "9.times{|i|$h[i]=i};$h.clear", json);
            if (identity) Run(runtime, "$h.compare_by_identity", json);
            Run(runtime, size+".times{|i|$h[i]="+(collapse ? "'same'" : "i")+"};$r=$h.invert", json);
            var globals = Globals(runtime); var source = Reference(globals["$h"]!); var result = Reference(globals["$r"]!);
            Assert.NotSame(source, result);
            Assert.Equal("Hash", ((RubyClass)Property(result, "Class")).Name);
            Assert.False((bool)Property(result, "ComparesByIdentity"));
            Assert.Equal(size > 8, Field(result, "hasStAssociationLookup"));
            Assert.Equal(retainedSt || identity || size > 8, Field(source, "hasStAssociationLookup"));
            Assert.Equal(collapse && size > 0 ? 1 : size, Property(result, "Count"));
            Assert.True((bool)Property(Property(result, "DefaultValue"), "IsUnset"));
            Assert.True((bool)Property(Property(result, "DefaultProc"), "IsUnset"));
            Assert.Null(typeof(RubyObject).GetField("instanceVariables", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(result));
            Assert.Null(PropertyOrNull(result, "SingletonClass"));
            Assert.False((bool)Property(result, "IsKeywordArguments"));
            Assert.Equal(0, Field(source, "checkedIterationDepth"));
            Assert.Equal(0, Field(source, "traversalDepth"));
        }
        Run(runtime, "def keywords(**rest);$h=rest;end;keywords(a:7)", json);
        PropertySetter(Reference(Globals(runtime)["$h"]!), "IsKeywordArguments", true);
        Run(runtime, "$r=$h.invert", json);
        Assert.True((bool)Property(Reference(Globals(runtime)["$h"]!), "IsKeywordArguments"));
        Assert.False((bool)Property(Reference(Globals(runtime)["$r"]!), "IsKeywordArguments"));
    }
    private static void PropertySetter(object value, string name, object replacement) => value.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.SetValue(value, replacement);
    private static object? PropertyOrNull(object value, string name) => value.GetType().GetProperty(name, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(value);
    private static object[] LiveEntries(object hash) => ((IEnumerable)Field(hash, "entries")!).Cast<object>().Where(e => (bool)Property(e, "IsLive")).ToArray();
    [Theory][InlineData(false)][InlineData(true)]
    public void ValuesUseCurrentStringHashSnapshotOwnershipAndExactOldKeyReferences(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null); InstallKeys(runtime, json);
        var globals = Globals(runtime); var seed = Reference(globals["$seed"]!); var stringType = seed.GetType();
        var constructor = stringType.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), Property(seed, "Encoding").GetType(), typeof(byte[])], null)!;
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public,
            null, [typeof(RubyObject)], null)!;
        var rangeField = stringType.GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        foreach (var kind in new[] { "mutable", "frozen", "subclass" })
        foreach (var identity in new[] { false, true })
        foreach (var saved in new[] { "Unknown", "SevenBit", "Valid", "Broken" })
        {
            var external = Encoding.UTF8.GetBytes("abc");
            var value = constructor.Invoke([kind == "subclass" ? Reference(globals["$class"]!) : Property(seed, "Class"), Property(seed, "Encoding"), external]);
            globals["$v"] = implicitValue.Invoke(null, [value]);
            Run(runtime, "class << $v;def mark;@mark=17;end;def hash;raise 'hash';end;end;$v.mark", json);
            stringType.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(value, kind == "frozen");
            rangeField.SetValue(value, Enum.Parse(rangeField.FieldType, saved));
            Run(runtime, "$h={};"+(identity ? "$h.compare_by_identity;" : "")+"$h[:a]=$v;$h[:b]=$v;$r=$h.invert", json);
            var source = Reference(globals["$h"]!); var result = Reference(globals["$r"]!);
            var entry = Assert.Single(LiveEntries(result)); var stored = Reference(Property(entry, "Key"));
            Assert.Equal(1, Property(result, "Count"));
            Assert.Same(Reference(Property(LiveEntries(source)[1], "Key")), Reference(Property(entry, "Value")));
            Assert.Equal(saved == "Unknown" ? "SevenBit" : saved, rangeField.GetValue(value)!.ToString());
            Assert.Equal(rangeField.GetValue(value), rangeField.GetValue(stored));
            Assert.NotNull(PropertyOrNull(value, "SingletonClass"));
            Assert.NotNull(Field(entry, "<StringHash>k__BackingField"));
            if (kind == "mutable")
            {
                Assert.NotSame(value, stored);
                Assert.True((bool)Property(stored, "IsFrozen"));
                Assert.Null(PropertyOrNull(stored, "SingletonClass"));
                Assert.Null(typeof(RubyObject).GetField("instanceVariables", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(stored));
                external[0] = (byte)'z';
                Assert.NotSame(Field(value, "backing"), Field(stored, "backing"));
                Assert.Equal((byte)'a', ((byte[])Property(Field(stored, "backing")!, "Bytes"))[0]);
            }
            else Assert.Same(value, stored);
            Assert.False((bool)Property(result, "ComparesByIdentity"));
            Assert.False((bool)Field(result, "hasStAssociationLookup")!);
        }
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void CallbackFailureRestoresAllIterationStateAndClearsDeletedPayload(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$q='a';$h={a:'a',b:$q,c:'future'};6.times{|i|$h[i]=i};class << $q;def eql?(v);$h.delete(:c);raise 'failure';end;private :eql?;end", json);
        var source = Reference(Globals(runtime)["$h"]!); var dead = LiveEntries(source)[2];
        Assert.Throws<RubyRaisedException>(() => Run(runtime, "$h.invert", json));
        Assert.False((bool)Property(dead, "IsLive"));
        Assert.True((bool)Property(Property(dead, "Key"), "IsUnset"));
        Assert.True((bool)Property(Property(dead, "Value"), "IsUnset"));
        Assert.Equal(0, Field(source, "checkedIterationDepth"));
        Assert.Equal(0, Field(source, "traversalDepth"));
        Assert.Null(Field(source, "checkedInsertionError"));
        Run(runtime, "$h[:after]=17;$h.rehash;class << $q;def eql?(v);super;end;end;$r=$h.invert", json);
        Assert.Equal(0, Field(source, "checkedIterationDepth"));
        Assert.Equal(0, Field(source, "traversalDepth"));
    }

}
