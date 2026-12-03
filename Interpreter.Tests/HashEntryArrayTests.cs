using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashEntryArrayTests
{
    public static IEnumerable<object[]> OracleCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["order", order, "ef3dfced4a54a7722ec145b848967d8840a9d5c37558369e08702d39f6721376", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["arity", arity, "85347e5bf8e12c0ab36f37effc0430f1b782711861db0dfce60de6bad4495476", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["bypass", bypass, "3410a7e27a7b05167974820fc4f3026daf23204259035f2e13262238e94d3551", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["dispatch", dispatch, "d3738598223dedfd99e5e9d5eec9ea5314c1d35462b7b0a5c1b9f2b514b14382", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["splat", splat, "36768a89e8faf166700f48bc8df99361609e43956dd7d2bffebde9439ea5033c", json, optimize];
    }

    [Theory]
    [MemberData(nameof(OracleCases))]
    public void MatchesPinnedNativeEntryArrays(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, Digest(output.ToString()));
    }

    private const string order = """
        h={};puts h.keys==[],h.values==[],h.to_a==[]
        h[:a]=nil;h[:b]=false;h[:a]=7;h['x']=8;h[1]=9
        puts h.keys==[:a,:b,'x',1],h.values==[7,false,8,9],h.to_a==[[:a,7],[:b,false],['x',8],[1,9]]
        s='mutable';h={s=>[1],b:[2]};s << '!'
        puts h.keys==['mutable',:b],h.values==[[1],[2]],h.to_a==[['mutable',[1]],[:b,[2]]]
        k=h.keys;v=h.values;a=h.to_a;b=h.to_a
        k[0]=:changed;v[0]=99;a[0][0]=:other;a[0][1]=44;a << [:extra,5]
        puts h.keys==['mutable',:b],h.values==[[1],[2]],b==[['mutable',[1]],[:b,[2]]]
        h[:b]=[8];puts b==[['mutable',[1]],[:b,[2]]],h.to_a==[['mutable',[1]],[:b,[8]]]
        b[0][1] << 6;puts h.values==[[1,6],[8]]
        """ + "\n";

    private const string arity = """
        h={a:1}
        puts h.keys{raise 'block'}==[:a],h.values{break 9}==[1],h.to_a{raise 'block'}==[[:a,1]]
        begin;h.keys(1);rescue ArgumentError=>e;puts e.message;end
        begin;h.values(1,2);rescue ArgumentError=>e;puts e.message;end
        begin;h.to_a(1);rescue ArgumentError=>e;puts e.message;end
        begin;h.keys(k:1);rescue ArgumentError=>e;puts e.message;end
        begin;h.values(k:1);rescue ArgumentError=>e;puts e.message;end
        begin;h.to_a(k:1);rescue ArgumentError=>e;puts e.message;end
        puts h.keys(**{})==[:a],h.values(**{})==[1],h.to_a(**{})==[[:a,1]]
        """ + "\n";

    private const string bypass = """
        $fail=false
        class EntryKey
         def hash;raise 'hash' if $fail;17;end
         def eql?(other);raise 'eql' if $fail;false;end
         def to_ary;raise 'to_ary';end
         def to_a;raise 'to_a';end
        end
        k=EntryKey.new;h={k=>7};$fail=true
        class << h
         def [];raise 'get';end
         def default;raise 'default';end
         def default_proc;raise 'default_proc';end
         def each;raise 'each';end
         def each_pair;raise 'each_pair';end
         def length;raise 'length';end
         def size;raise 'size';end
         def to_hash;raise 'to_hash';end
        end
        class String
         def hash;raise 'String hash';end
         def eql?(other);raise 'String eql';end
        end
        puts h.keys.length,h.values==[7],h.to_a.length
        q={'abc'=>9}
        class << q
         def keys;raise 'keys helper';end
         def values;raise 'values helper';end
        end
        puts q.to_a==[['abc',9]]
        r={a:3}
        class << r
         def to_a;raise 'to_a helper';end
        end
        puts r.keys==[:a],r.values==[3]
        """ + "\n";

    private const string dispatch = """
        h={a:1}
        class << h
         def keys;[:custom];end
        end
        puts h.keys==[:custom],h.values==[1],h.to_a==[[:a,1]]
        class Hash
         private :values
         def hidden_values;values;end
        end
        q={b:2};puts q.keys==[:b],q.hidden_values==[2],q.to_a==[[:b,2]]
        begin;q.values;rescue NoMethodError;puts 'private values';end
        module EntryPrefix
         def keys;super << :prefix;end
         def to_a;super << [:prefix,3];end
        end
        class Hash;prepend EntryPrefix;end
        puts q.keys==[:b,:prefix],q.to_a==[[:b,2],[:prefix,3]]
        """ + "\n";

    private const string splat = """
        h={a:1,b:2}
        puts [*h]==[[:a,1],[:b,2]]
        def entry_arguments(*args);puts args==[[:a,1],[:b,2]];end
        entry_arguments(*h)
        class << h;def to_a;[7,8];end;end
        puts [*h]==[7,8]
        """ + "\n";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedArraysObserveLateDefinitionsAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("$h={a:1}");
        using var query = runtime.PrepareBytecode("begin;puts $h.keys==[:a];rescue NoMethodError;puts 'private';end;begin;puts $h.values==[1];rescue NoMethodError;puts 'private';end;begin;puts $h.to_a==[[:a,1]];rescue NoMethodError;puts 'private';end", useJson: json);
        query.Execute();
        Run("class Hash;def keys;[37];end;def values;[41];end;def to_a;[43];end;end");
        query.Execute();
        Run("class Hash;private :keys;private :values;private :to_a;end");
        query.Execute();
        Run("class << $h;def keys;[37];end;def values;[41];end;def to_a;[43];end;end");
        query.Execute();
        Assert.Equal("true\ntrue\ntrue\nfalse\nfalse\nfalse\nprivate\nprivate\nprivate\nfalse\nfalse\nfalse\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArraysAreFreshShallowBaseContainersAndLeaveHashAndKeysUnchanged(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("$key='abc';$value=[];$h={$key=>$value,b:nil};class << $h;def mark;@mark=17;end;end;$h.mark;$h[:self]=$h;$h[:array]=[$h]");
        var globals = Globals(runtime);
        var hash = Reference(globals["$h"]!);
        var entries = Entries(hash);
        var stored = Reference(Item(entries[0], "Item1"));
        var range = stored.GetType().GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        range.SetValue(stored, Enum.Parse(range.FieldType, "Unknown"));
        var fields = Fields(hash).Concat(Fields(stored)).ToArray();
        var before = fields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray();
        Run("$keys=$h.keys;$values=$h.values;$pairs=$h.to_a;$pairs2=$h.to_a;$empty={};$e1=$empty.keys;$e2=$empty.keys;$e3=$empty.values;$e4=$empty.values;$e5=$empty.to_a;$e6=$empty.to_a");
        var keys = Elements(Reference(globals["$keys"]!));
        var values = Elements(Reference(globals["$values"]!));
        var pairs = Elements(Reference(globals["$pairs"]!));
        var pairs2 = Elements(Reference(globals["$pairs2"]!));
        for (var i = 0; i < entries.Length; i++)
        {
            Assert.Equal(Item(entries[i], "Item1"), keys[i]);
            Assert.Equal(Item(entries[i], "Item2"), values[i]);
            var pair = Reference(pairs[i]);
            Assert.Equal(new[] { keys[i], values[i] }, Elements(pair));
            Assert.NotSame(pair, Reference(pairs2[i]));
            Assert.Same(((RubyObject)Reference(globals["$value"]!)).Class, ((RubyObject)pair).Class);
            for (var j = 0; j < i; j++) Assert.NotSame(pair, Reference(pairs[j]));
        }
        foreach (var name in new[] { "$keys", "$values", "$pairs", "$pairs2" })
            Assert.Same(((RubyObject)Reference(globals["$value"]!)).Class, ((RubyObject)Reference(globals[name]!)).Class);
        Assert.NotSame(Reference(globals["$pairs"]!), Reference(globals["$pairs2"]!));
        Assert.NotSame(Reference(globals["$e1"]!), Reference(globals["$e2"]!));
        Assert.NotSame(Reference(globals["$e3"]!), Reference(globals["$e4"]!));
        Assert.NotSame(Reference(globals["$e5"]!), Reference(globals["$e6"]!));
        Assert.Equal(before, fields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray());
        Assert.Equal(entries, Entries(hash));
        Assert.Equal("Unknown", range.GetValue(stored)!.ToString());
        Assert.True((bool)stored.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(stored)!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeywordFlagAndFrozenKeyReferencesSurviveReaders(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("def capture(**kw);$kw=kw;end;capture(a:nil);$seed='key';$h={$seed=>[]};$key=$h.keys[0]");
        var globals = Globals(runtime);
        var key = Reference(globals["$key"]!);
        globals["$frozen"] = Wrap(key);
        Run("$other={$frozen=>[]};$keys=$other.keys;$pairs=$other.to_a");
        Assert.Same(key, Reference(Elements(Reference(globals["$keys"]!))[0]));
        Assert.Same(key, Reference(Elements(Reference(Elements(Reference(globals["$pairs"]!))[0]))[0]));
        var keyword = Reference(globals["$kw"]!);
        var flag = keyword.GetType().GetProperty("IsKeywordArguments")!;
        flag.SetValue(keyword, true);
        var before = Fields(keyword).Select(pair => pair.Field.GetValue(pair.Owner)).ToArray();
        Run("$kw.keys;$kw.values;$kw.to_a");
        Assert.True((bool)flag.GetValue(keyword)!);
        Assert.Equal(before, Fields(keyword).Select(pair => pair.Field.GetValue(pair.Owner)).ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RetainedStringSubclassDuplicatesAndNominalHashSubclassKeepExactReferences(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("class EntryString < String;end;class EntryHash < Hash;end;$ktype=EntryString;$htype=EntryHash;$seed='abc';$hash={};$value=[]");
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var encoding = seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
        var key = seed.GetType().GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!.Invoke([Reference(globals["$ktype"]!), encoding, Encoding.UTF8.GetBytes("abc")]);
        var hashSeed = Reference(globals["$hash"]!);
        var constructor = hashSeed.GetType().GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(value => value.GetParameters().Length == 3);
        var callback = hashSeed.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == constructor.GetParameters()[1].ParameterType).GetValue(hashSeed);
        var hash = constructor.Invoke([Reference(globals["$htype"]!), callback, false]);
        globals["$key"] = Wrap(key); globals["$h"] = Wrap(hash);
        Run("$h[$key]=$value;$key << '!';$h[$key]=$h;$keys=$h.keys;$values=$h.values;$pairs=$h.to_a");
        var keys = Elements(Reference(globals["$keys"]!));
        Assert.Equal(2, keys.Length);
        Assert.All(keys, value => Assert.Same(key, Reference(value)));
        var values = Elements(Reference(globals["$values"]!));
        Assert.Same(Reference(globals["$value"]!), Reference(values[0]));
        Assert.Same(hash, Reference(values[1]));
        foreach (var pair in Elements(Reference(globals["$pairs"]!)))
            Assert.Same(key, Reference(Elements(Reference(pair))[0]));
        Assert.Same(Reference(globals["$htype"]!), ((RubyObject)hash).Class);
        Assert.Same(((RubyObject)Reference(globals["$value"]!)).Class, ((RubyObject)Reference(globals["$pairs"]!)).Class);

        // Native AR-table to_a postchecks call eql? on these equal-hash keys;
        // native ST-table does not. Managed readers deliberately project logical
        // entries without reproducing that physical table-layout side effect.
        var second = seed.GetType().GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!.Invoke([Reference(globals["$ktype"]!), encoding, Encoding.UTF8.GetBytes("abc!")]);
        globals["$second"] = Wrap(second);
        Run("$armed=false;$calls=0;class EntryString;def eql?(other);if $armed;$calls=$calls+1;raise 'entry comparison';end;false;end;end;$trap={$key=>1,$second=>2};$armed=true");
        var trap = Reference(globals["$trap"]!);
        var trapEntries = Entries(trap);
        var before = Fields(trap).Select(pair => pair.Field.GetValue(pair.Owner)).ToArray();
        Run("$trap_keys=$trap.keys;$trap_values=$trap.values;$trap_pairs=$trap.to_a");
        Assert.Equal("0", globals["$calls"]!.GetType().GetProperty("Integer")!.GetValue(globals["$calls"])!.ToString());
        Assert.Equal(2, Elements(Reference(globals["$trap_pairs"]!)).Length);
        Assert.Same(key, Reference(Elements(Reference(globals["$trap_keys"]!))[0]));
        Assert.Same(second, Reference(Elements(Reference(globals["$trap_keys"]!))[1]));
        Assert.Equal(trapEntries, Entries(trap));
        Assert.Equal(before, Fields(trap).Select(pair => pair.Field.GetValue(pair.Owner)).ToArray());
    }

    private static IEnumerable<(object Owner, FieldInfo Field)> Fields(object value)
    {
        for (var type = value.GetType(); type is not null; type = type.BaseType)
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                yield return (value, field);
    }
    private static object[] Elements(object array) => ((IEnumerable)array.GetType().GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(array)!)
        .Cast<object>().Take((int)array.GetType().GetProperty("Count")!.GetValue(array)!).ToArray();
    private static object Item(object entry, string name) => entry.GetType().GetField(name)!.GetValue(entry)!;
    private static object[] Entries(object hash) => ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().ToArray();
    private static object Wrap(object value) => typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!
        .GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [value])!;
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
