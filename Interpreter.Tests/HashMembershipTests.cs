using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashMembershipTests
{
    private static readonly string[] Methods = ["key?", "has_key?", "include?", "member?"];

    public static IEnumerable<object[]> OracleCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["basic", basic, "f2e2b92e1e746cc55cf0bfe53d5522127fdf4b41947f5ce51e9ebb59acde2e19", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["arity", arity, "15364f9f068f13f581e5fd767a9c4dd31f8035e219de9c305e0b8923c0f3581c", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["bypass", bypass, "eac715c9526d5776c0844501a9f4a1a1e3468b2948446b341a2b0fd3e4d3a5f1", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["dispatch", dispatch, "64eb492f9af40c01582943a95ca5e8a6df25ab868ba20170e23919e7340d62a2", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["partitions", partitions, "ffd8443d4ef59221ac59f03cbd8425775b1631a87b545ab58812f04301d51415", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["callbacks", callbacks, "b975b18e3766dc5874d4cee4d9a32f505541f6fb53e90cb257c167310abfea73", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["paths", paths, "7f16255d8b103ac3d76209af8ac0c24749a1b384b85dccce2e2275da530fedc9", json, optimize];
    }

    [Theory]
    [MemberData(nameof(OracleCases))]
    public void MatchesPinnedNativeMembership(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, source, json);
        Assert.Equal(expected, Digest(output.ToString()));
    }

    private const string basic = """
        def membership(h,q)
         puts h.key?(q),h.has_key?(q),h.include?(q),h.member?(q)
        end
        h={};membership(h,:missing)
        h={a:nil,b:false,c:7};membership(h,:a);membership(h,:b);membership(h,:c);membership(h,:missing)
        h[nil]=nil;h[false]=false;h[1]=7;h[9223372036854775808]=8
        membership(h,nil);membership(h,false);membership(h,1);membership(h,9223372036854775808);membership(h,2)
        k=Object.new;h[k]=false;membership(h,k);membership(h,Object.new)
        s='abc';h={s=>nil};s << '!';membership(h,'abc');membership(h,s)
        h['abc'.b]=false;puts h.length
        """ + "\n";

    private const string arity = """
        h={a:nil}
        puts h.key?(:a){raise 'block'},h.has_key?(:a){break 99},h.include?(:a){raise 'block'},h.member?(:a){break 99}
        begin;h.key?;rescue ArgumentError=>e;puts e.message;end
        begin;h.key?(:a,:b);rescue ArgumentError=>e;puts e.message;end
        begin;h.key?(**{});rescue ArgumentError=>e;puts e.message;end
        puts h.key?(a:nil)
        begin;h.has_key?;rescue ArgumentError=>e;puts e.message;end
        begin;h.has_key?(:a,:b);rescue ArgumentError=>e;puts e.message;end
        begin;h.has_key?(**{});rescue ArgumentError=>e;puts e.message;end
        puts h.has_key?(a:nil)
        begin;h.include?;rescue ArgumentError=>e;puts e.message;end
        begin;h.include?(:a,:b);rescue ArgumentError=>e;puts e.message;end
        begin;h.include?(**{});rescue ArgumentError=>e;puts e.message;end
        puts h.include?(a:nil)
        begin;h.member?;rescue ArgumentError=>e;puts e.message;end
        begin;h.member?(:a,:b);rescue ArgumentError=>e;puts e.message;end
        begin;h.member?(**{});rescue ArgumentError=>e;puts e.message;end
        puts h.member?(a:nil)
        """ + "\n";

    private const string bypass = """
        h={a:nil,'abc'=>false}
        class << h
         def [];raise 'get';end
         def default;raise 'default';end
         def default_proc;raise 'default_proc';end
         def each;raise 'each';end
         def keys;raise 'keys';end
         def values;raise 'values';end
         def length;raise 'length';end
         def size;raise 'size';end
         def empty?;raise 'empty';end
        end
        class String
         def hash;raise 'hash';end
         def eql?(other);raise 'base eql';end
         def ==(other);raise 'base equal';end
        end
        puts h.key?(:a),h.has_key?(:missing),h.include?('abc'),h.member?('abc'.b),h.key?('missing')
        class ConvertMembership
         def to_str;raise 'to_str';end
         def to_hash;raise 'to_hash';end
         def to_int;raise 'to_int';end
        end
        puts h.key?(ConvertMembership.new)
        """ + "\n";

    private const string dispatch = """
        h={a:nil}
        class << h;def key?(q);17;end;end
        puts h.key?(:a),h.has_key?(:a),h.include?(:a),h.member?(:a)
        class << h;def has_key?(q);19;end;end
        puts h.key?(:a),h.has_key?(:a),h.include?(:a),h.member?(:a)
        class Hash
         private :member?
         def hidden_member(q);member?(q);end
        end
        q={a:false};puts q.key?(:a),q.has_key?(:a),q.include?(:a),q.hidden_member(:a)
        begin;q.member?(:a);rescue NoMethodError;puts 'private';end
        module MemberPrefix
         def key?(q);!super;end
         def include?(q);!super;end
        end
        class Hash;prepend MemberPrefix;end
        puts q.key?(:a),q.has_key?(:a),q.include?(:a),q.hidden_member(:a)
        """ + "\n";

    private const string partitions = """
        def membership(h,q)
         puts h.key?(q),h.has_key?(q),h.include?(q),h.member?(q)
        end
        sources=['ab','ab'.b,'ab'.force_encoding('US-ASCII'),"a\xFFb","aéb",'a'.tr('^x','é'),'bb'.tr('a-e',"\u{D7FF}-\u{E002}"),"\xFF","\xFF".b,"\xFF".force_encoding('US-ASCII'),'',''.b]
        sources[3].slice!(-2);sources[4].slice!(1)
        queries=['ab','ab'.b,'ab'.force_encoding('US-ASCII'),"é","é".b,"\xED\xA0\x80\xED\xA0\x80","\xED\xA0\x80\xED\xA0\x80".b,"\xFF","\xFF".b,"\xFF".force_encoding('US-ASCII'),'',''.b]
        sources.each do |s|
         h={s=>nil};queries.each{|q|membership(h,q)};membership(h,s)
         many={};12.times{|i|many[i]=i};many[s]=false
         queries.each{|q|membership(many,q)};membership(many,s)
        end
        """ + "\n";

    private const string callbacks = """
        $h={'abc'=>nil};$q='abc';$calls=0;$inside=false
        class << $q
         def hash;raise 'hash';end
         def eql?(other)
          $calls+=1
          puts other=='abc'
          if !$inside
           $inside=true
           puts $h.member?($q)
           $h['abc']=false
           $h[:side]=9
          end
          7
         end
         private :eql?
        end
        puts $h.key?($q),$h.has_key?($q),$h.include?($q),$h.member?($q),$h['abc'],$h[:side],$calls
        class << $q;def eql?(other);nil;end;end
        puts $h.key?($q),$h.has_key?($q),$h.include?($q),$h.member?($q)
        class << $q
         def eql?(other);$h[:effect]=11;raise 'eql failure';end
        end
        begin;$h.key?($q);rescue RuntimeError=>e;puts e.message;end
        begin;$h.has_key?($q);rescue RuntimeError=>e;puts e.message;end
        begin;$h.include?($q);rescue RuntimeError=>e;puts e.message;end
        begin;$h.member?($q);rescue RuntimeError=>e;puts e.message;end
        puts $h[:effect],$h['abc']
        # Growth uses an already large table to avoid known native small-table invalidation.
        $h={};12.times{|i|$h[i]=i};$h['abc']=nil;$q='abc';$grew=false
        class << $q
         def eql?(other)
          if !$grew
           $grew=true;20.times{|i|$h[i]=i};$h['abc']=false
          end
          true
         end
        end
        puts $h.key?($q),$h.has_key?($q),$h.include?($q),$h.member?($q),$h[19]
        """ + "\n";

    private const string paths = """
        puts(({}[:a]==nil),({a:nil}[:a]==nil),({a:false}[:a]==false))
        puts(({} in {a:}),({a:nil} in {a:nil}),({a:false} in {a:false}),({a:nil} in {b:}))
        def keywords(a:17,**kw)
         puts a,kw.key?(:b),kw.has_key?(:b),kw.include?(:b),kw.member?(:b),kw[:b]
        end
        keywords;keywords(a:nil,b:false);keywords(**{b:nil})
        """ + "\n";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedMembershipObservesIndependentLateDefinitionsAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:nil}", json);
        using var query = runtime.PrepareBytecode("begin;puts $h.key?(:a);rescue NoMethodError;puts 'private';end;begin;puts $h.has_key?(:a);rescue NoMethodError;puts 'private';end;begin;puts $h.include?(:a);rescue NoMethodError;puts 'private';end;begin;puts $h.member?(:a);rescue NoMethodError;puts 'private';end", useJson: json);
        query.Execute();
        Run(runtime, "class Hash;def key?(q);37;end;def has_key?(q);38;end;def include?(q);39;end;def member?(q);40;end;end", json);
        query.Execute();
        Run(runtime, "class Hash;private :key?;private :has_key?;private :include?;private :member?;end", json);
        query.Execute();
        Run(runtime, "class << $h;def key?(q);47;end;def has_key?(q);48;end;def include?(q);49;end;def member?(q);50;end;end", json);
        query.Execute();
        Assert.Equal("2edd852af4f9e1f71001aca0602874d34725247ee34d4c6bc29757c2e6cfa5b8", Digest(output.ToString()));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EmptyLookupPreservesQueryAndSnapshotStateWhileNonemptyAndInsertionHash(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        // Raw byte construction includes borrowed storage and an unobserved range.
        Run(runtime, "$seed='abc';$h={};$stored='untouched';$populated={$stored=>nil};$owned='';$owned << 'abc';$snapshot=$owned.b;$owned.length", json);
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var encoding = seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = seed.GetType().GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var stored = Reference(Entries(Reference(globals["$populated"]!))[0].GetType().GetField("Item1")!.GetValue(Entries(Reference(globals["$populated"]!))[0])!);
        var range = seed.GetType().GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        range.SetValue(stored, Enum.Parse(range.FieldType, "Unknown"));
        var querySources = new[] { "'abc'", "'é'", "\"\\xFF\"", "''", "'abc'.b" };
        var expectedRanges = new[] { "SevenBit", "Valid", "Broken", "Unknown", "Unknown" };
        foreach (var frozen in new[] { false, true })
        for (var index = 0; index < querySources.Length; index++)
        {
            Run(runtime, "$temp=" + querySources[index], json);
            var temp = Reference(globals["$temp"]!);
            var tag = temp.GetType().GetProperty("Encoding")!.GetValue(temp)!;
            byte[] bytes = index switch { 0 or 4 => [97, 98, 99], 1 => [195, 169], 2 => [255], _ => [] };
            var query = constructor.Invoke([((RubyObject)seed).Class, tag, bytes]);
            query.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(query, frozen);
            globals["$q"] = Wrap(query);
            foreach (var method in Methods.Prepend("[]"))
            {
                range.SetValue(query, Enum.Parse(range.FieldType, "Unknown"));
                var fields = Fields(query).Concat(Fields(Reference(globals["$h"]!))).ToArray();
                var before = fields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray();
                var savedBytes = bytes.ToArray();
                Run(runtime, "$h." + method + "($q)", json);
                Assert.Equal(before, fields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray());
                Assert.Equal(savedBytes, bytes);
                Run(runtime, "$populated." + method + "($q)", json);
                Assert.Equal(expectedRanges[index], range.GetValue(query)!.ToString());
                Assert.Equal("Unknown", range.GetValue(stored)!.ToString());
            }
            // Insertion into an empty receiver must still observe the query before snapshotting.
            range.SetValue(query, Enum.Parse(range.FieldType, "Unknown"));
            Run(runtime, "$insert={};$insert[$q]=nil", json);
            Assert.Equal(expectedRanges[index], range.GetValue(query)!.ToString());
            var entry = Entries(Reference(globals["$insert"]!))[0];
            var key = Reference(entry.GetType().GetField("Item1")!.GetValue(entry)!);
            Assert.Equal(expectedRanges[index], range.GetValue(key)!.ToString());
            if (frozen) Assert.Same(query, key); else Assert.NotSame(query, key);
        }
        // Owned/shared backing, filled text/length and COW permission survive empty lookup.
        globals["$q"] = globals["$owned"];
        var owned = Reference(globals["$q"]!);
        range.SetValue(owned, Enum.Parse(range.FieldType, "Unknown"));
        var ownedFields = Fields(owned).ToArray();
        var ownedBefore = ownedFields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray();
        foreach (var method in Methods.Prepend("[]")) Run(runtime, "$h." + method + "($q)", json);
        Assert.Equal(ownedBefore, ownedFields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray());
        Run(runtime, "$owned << '!';puts $snapshot=='abc'.b", json);
        Assert.Equal("true\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RetainedStringSubclassUsesCurrentQueryHashAndCapturedInsertionHash(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "class MembershipKey < String;def marker;@marker;end;def mark;@marker=17;end;def hash;raise 'hash';end;end;$type=MembershipKey;$seed='abc'", json);
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var tag = seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = seed.GetType().GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tag.GetType(), typeof(byte[])], null)!;
        var key = constructor.Invoke([Reference(globals["$type"]!), tag, Encoding.UTF8.GetBytes("abc")]);
        globals["$key"] = Wrap(key);
        Run(runtime, """
            def membership(h,q)
             puts h.key?(q),h.has_key?(q),h.include?(q),h.member?(q)
            end
            $key.mark;$h={$key=>nil};membership($h,$key);membership($h,'abc')
            $key << '!';membership($h,$key);membership($h,'abc');membership($h,'abc!')
            $h[$key]=false;membership($h,$key);membership($h,'abc!');puts $h.length,$key.marker
            """, json);
        Assert.Equal("25d9cf79632690a792f3ec7592b969a7fdb7cd11f94ced27dbafee647d3ebfab", Digest(output.ToString()));
        Assert.All(Entries(Reference(globals["$h"]!)), entry => Assert.Same(key, Reference(entry.GetType().GetField("Item1")!.GetValue(entry)!)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PresenceKeepsKeywordMetadataSubclassAndUnsetMissingSentinel(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, "class MembershipHash < Hash;def mark;@mark=17;end;def marker;@mark;end;end;$type=MembershipHash;$seed={}", json);
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var constructor = seed.GetType().GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .Single(value => value.GetParameters().Length == 3);
        var callback = seed.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
            .Single(field => field.FieldType == constructor.GetParameters()[1].ParameterType).GetValue(seed);
        var hash = constructor.Invoke([Reference(globals["$type"]!), callback, true]);
        globals["$h"] = Wrap(hash);
        Run(runtime, "$h.mark;$h[:a]=nil;$h[:b]=false;$h['abc']=7", json);
        var entries = Entries(hash);
        var fields = Fields(hash).ToArray();
        var before = fields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray();
        foreach (var method in Methods) Run(runtime, "puts $h." + method + "(:a),$h." + method + "(:b),$h." + method + "(:missing)", json);
        Run(runtime, "puts $h.marker,$h.class==MembershipHash", json);
        Assert.Equal(string.Concat(Enumerable.Repeat("true\ntrue\nfalse\n", 4)) + "17\ntrue\n", output.ToString());
        Assert.Equal(before, fields.Select(pair => pair.Field.GetValue(pair.Owner)).ToArray());
        Assert.Equal(entries, Entries(hash));
        Assert.True((bool)hash.GetType().GetProperty("IsKeywordArguments")!.GetValue(hash)!);
        var symbol = ((IDictionary)typeof(RubyInterpreter).GetField("symbols", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!)["missing"]!;
        var missing = hash.GetType().GetMethod("Get")!.Invoke(hash, [Wrap(symbol)])!;
        Assert.True((bool)missing.GetType().GetProperty("IsUnset")!.GetValue(missing)!);
    }

    private static void Run(RubyInterpreter runtime, string source, bool json)
    {
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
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
