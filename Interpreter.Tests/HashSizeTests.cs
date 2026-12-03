using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashSizeTests
{
    public static IEnumerable<object[]> OracleCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["counts", counts, "ded89f844b9f8b0309bc98c5d23d0bd5f771d5c27f64c390538385444e317018", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["arity", arity, "a9a4ebc910fdfd1122fd556d8c3e20528f42c6603cd4c2adf9bc7a837a5ce214", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["dispatch", dispatch, "cd45dca734d7e6a46f289b7e6af3779f4f83230a74dd3875ebc32db6e5bf78dc", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["bypass", bypass, "f0de85e405b797f8ecdfa8756ca95daebe17a667d8bcae2fedef4b690e326822", json, optimize];
    }

    [Theory]
    [MemberData(nameof(OracleCases))]
    public void MatchesPinnedNativeSizeQueries(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, Digest(output.ToString()));
    }

    private const string counts = """
        def counts(h)
          puts h.length,h.size,h.empty?
        end
        h={};counts(h)
        h[:a]=nil;counts(h)
        h[:a]=false;counts(h)
        h[:b]=h;counts(h)
        h['x']=1;h['x'.b]=2;counts(h)
        h[1]=3;h[9223372036854775808]=4;counts(h)
        20.times{|i|h[i]=i};counts(h)
        s="a\xFFb";s.slice!(-2);h={s=>7};counts(h)
        h['ab']=8;counts(h)
        h['ab'.b]=9;counts(h)
        def keywords(**kw);puts kw.length,kw.size,kw.empty?;end
        keywords;keywords(a:1,b:2)
        puts({a:1,a:2}.length)
        """ + "\n";

    private const string arity = """
        h={a:1}
        puts h.length{raise 'block'},h.size{break 99},h.empty?{raise 'block'}
        begin;h.length(1);rescue ArgumentError=>e;puts e.message;end
        begin;h.length(1,2);rescue ArgumentError=>e;puts e.message;end
        begin;h.size(1);rescue ArgumentError=>e;puts e.message;end
        begin;h.size(1,2);rescue ArgumentError=>e;puts e.message;end
        begin;h.empty?(1);rescue ArgumentError=>e;puts e.message;end
        begin;h.empty?(1,2);rescue ArgumentError=>e;puts e.message;end
        begin;h.length(k:1);rescue ArgumentError=>e;puts e.message;end
        begin;h.size(k:1);rescue ArgumentError=>e;puts e.message;end
        begin;h.empty?(k:1);rescue ArgumentError=>e;puts e.message;end
        puts h.length(**{}),h.size(**{}),h.empty?(**{})
        """ + "\n";

    private const string dispatch = """
        h={a:1}
        class << h
          def length;37;end
        end
        puts h.length,h.size,h.empty?
        class << h
          def size;41;end
        end
        puts h.length,h.size,h.empty?
        class Hash
          private :length
          def hidden_length;length;end
        end
        q={};puts q.hidden_length,q.size,q.empty?
        begin;q.length;rescue NoMethodError;puts 'private length';end
        module CountPrefix
          def size;super+3;end
          def empty?;!super;end
        end
        class Hash;prepend CountPrefix;end
        puts q.size,q.empty?
        """ + "\n";

    private const string bypass = """
        $fail=false
        class CountKey
          def hash;raise 'key hash' if $fail;17;end
          def eql?(o);raise 'key eql' if $fail;false;end
        end
        k=CountKey.new;h={k=>7};$fail=true
        class << h
          def [];raise 'get';end
          def default;raise 'default';end
          def default_proc;raise 'default_proc';end
          def each;raise 'each';end
          def keys;raise 'keys';end
          def values;raise 'values';end
          def to_a;raise 'to_a';end
          def to_hash;raise 'to_hash';end
        end
        class String
          def hash;raise 'string hash';end
          def eql?(other);raise 'string eql';end
        end
        puts h.length,h.size,h.empty?
        q={'abc'=>8};puts q.length,q.size,q.empty?
        class << q
          def length;raise 'length helper';end
          def size;raise 'size helper';end
        end
        puts q.empty?
        """ + "\n";
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedQueriesObserveLateDefinitionsAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("$h={a:1}");
        using var query = runtime.PrepareBytecode("begin;puts $h.length;rescue NoMethodError;puts 'private';end;begin;puts $h.size;rescue NoMethodError;puts 'private';end;begin;puts $h.empty?;rescue NoMethodError;puts 'private';end", useJson: json);
        query.Execute();
        Run("class Hash;def length;37;end;def size;41;end;def empty?;43;end;end");
        query.Execute();
        Run("class Hash;private :length;private :size;private :empty?;end");
        query.Execute();
        Run("class << $h;def length;37;end;def size;41;end;def empty?;43;end;end");
        query.Execute();
        Assert.Equal("1\n1\nfalse\n37\n41\n43\nprivate\nprivate\nprivate\n37\n41\n43\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CountsCapturedHashDuplicatesForLiveStringSubclass(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("class LiveCountKey < String;def marker;@marker;end;def mark;@marker=17;end;end;$class=LiveCountKey;$seed='abc'");
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var encoding = seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = seed.GetType().GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var key = constructor.Invoke([Reference(globals["$class"]!), encoding, Encoding.UTF8.GetBytes("abc")]);
        globals["$key"] = Wrap(key);
        Run("$key.mark;$h={$key=>1};puts $h.length,$h.size,$h.empty?;$key << '!';puts $h.length,$h.size,$h.empty?;$h[$key]=2;puts $h.length,$h.size,$h.empty?;$h['abc!']=3;puts $h.length,$h.size,$h.empty?,$key.marker");
        Assert.Equal("1\n1\nfalse\n1\n1\nfalse\n2\n2\nfalse\n2\n2\nfalse\n17\n", output.ToString());
        var entries = Entries(Reference(globals["$h"]!));
        Assert.Equal(2, entries.Length);
        Assert.All(entries, entry => Assert.Same(key, Reference(entry.GetType().GetField("Item1")!.GetValue(entry)!)));
        Assert.Equal(new[] { "1", "3" }, entries.Select(entry =>
        {
            var value = entry.GetType().GetField("Item2")!.GetValue(entry)!;
            return value.GetType().GetProperty("Integer")!.GetValue(value)!.ToString();
        }).ToArray());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void QueriesPreserveStorageMetadataAndUnobservedStringState(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("$key='abc';$h={$key=>7,b:nil};class << $h;def mark;@mark=17;end;def marker;@mark;end;end;$h.mark");
        var globals = Globals(runtime);
        var hash = Reference(globals["$h"]!);
        // Private frozen state was added for Enumerable tally/group_by. Queries
        // preserve it without implying a Ruby-visible freeze API.
        var frozen = hash.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Assert.False((bool)frozen.GetValue(hash)!);
        frozen.SetValue(hash, true);
        var entries = Entries(hash);
        var stored = Reference(entries[0].GetType().GetField("Item1")!.GetValue(entries[0])!);
        var range = stored.GetType().GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        range.SetValue(stored, Enum.Parse(range.FieldType, "Unknown"));
        var fields = Fields(hash).Concat(Fields(stored)).ToArray();
        var before = fields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray();
        Run("puts $h.length,$h.size,$h.empty?,$h.marker;begin;$h.size(9);rescue ArgumentError;end");
        Assert.Equal("2\n2\nfalse\n17\n", output.ToString());
        Assert.Equal(before, fields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray());
        var after = Entries(hash);
        Assert.Equal(entries, after);
        Assert.Equal("Unknown", range.GetValue(stored)!.ToString());
        Assert.True((bool)stored.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(stored)!);
        Assert.True((bool)frozen.GetValue(hash)!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NominalHashSubclassUsesItsOwnLogicalCount(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("class CountHash < Hash;def marker;@marker;end;def mark;@marker=19;end;end;$type=CountHash;$seed={}");
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var constructor = seed.GetType().GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(value => value.GetParameters().Length == 3);
        var callback = seed.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == constructor.GetParameters()[1].ParameterType).GetValue(seed);
        var hash = constructor.Invoke([Reference(globals["$type"]!), callback, false]);
        globals["$h"] = Wrap(hash);
        Run("$h.mark;puts $h.length,$h.size,$h.empty?;$h[:a]=7;puts $h.length,$h.size,$h.empty?,$h.marker,$h.class==CountHash");
        Assert.Equal("0\n0\ntrue\n1\n1\nfalse\n19\ntrue\n", output.ToString());
        Assert.Same(Reference(globals["$type"]!), ((RubyObject)hash).Class);
    }

    private static IEnumerable<(object Owner, FieldInfo Field)> Fields(object value)
    {
        for (var type = value.GetType(); type is not null; type = type.BaseType)
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                yield return (value, field);
    }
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
