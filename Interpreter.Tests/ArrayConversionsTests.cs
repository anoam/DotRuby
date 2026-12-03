using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayConversionsTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Identity(bool json, bool optimize)
    {
        const string source = """
            [[],[nil,false,1],['x'],[1,2,3,4,5,6,7,8,9]].each do |a|
             puts a.to_a.equal?(a),a.to_ary.equal?(a)
             puts a.to_a {raise 'block'}.equal?(a),a.to_ary {raise 'block'}.equal?(a)
            end
            s='x';a=[s];puts a.to_a[0].equal?(s),a.to_ary[0].equal?(s)
            a=[];a<<a;puts a.to_a[0].equal?(a),a.to_ary[0].equal?(a)
            a=[1];class << a;def marker;@tag;end;def seed;@tag=7;end;end;a.seed
            puts a.to_a.equal?(a),a.to_ary.equal?(a),a.to_a.marker
            """;
        Check(source, "f175cde06710632790d063a73b8592ac30458d1d4608e48d1aae63304b84ea8c", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Arity(bool json, bool optimize)
    {
        const string source = """
            a=[1]
            [[1],[1,2],[nil]].each do |args|
             begin;a.to_a(*args);rescue ArgumentError=>e;puts e.class,e.message;end
             begin;a.to_ary(*args);rescue ArgumentError=>e;puts e.class,e.message;end
            end
            puts a.to_a(**{}).equal?(a),a.to_ary(**{}).equal?(a)
            begin;a.to_a(x:1);rescue ArgumentError=>e;puts e.class,e.message;end
            begin;a.to_ary(x:1);rescue ArgumentError=>e;puts e.class,e.message;end
            """;
        Check(source, "c14a70da35f6b5cbc8f380551a9e1493f149271e6b9164eadd17fa13b04ddf32", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Dispatch(bool json, bool optimize)
    {
        const string source = """
            module ConversionWrapper
             def to_a;puts 'a-wrapper';super;end
             def to_ary;puts 'ary-wrapper';super;end
            end
            class Array
             def each;raise 'each';end
             def [];raise 'aref';end
             def length;raise 'length';end
             prepend ConversionWrapper
            end
            a=[1];puts a.to_a.equal?(a),a.to_ary.equal?(a)
            class Array;private :to_a;private :to_ary;end
            begin;a.to_a;rescue NoMethodError;puts 'private-a';end
            begin;a.to_ary;rescue NoMethodError;puts 'private-ary';end
            class << a;def to_a;17;end;def to_ary;19;end;end
            puts a.to_a,a.to_ary
            """;
        Check(source, "18c1ee68c4bb115ec231fa6672f540afae33995121edc743872fc962429a7e52", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SubclassCopiesPayloadWithoutMetadataOrBorrowedWrites(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Flags)!.GetValue(runtime)!;
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class ConversionSource < Array;def tag;@tag;end;def seed;@tag=7;end;end;$sub=ConversionSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
        var seed = Reference(globals["$seed"]!); var type = seed.GetType();
        var buffer = type.GetField("buffer", Flags)!; var owns = type.GetField("ownsBuffer", Flags)!;
        var external = (Array)((Array)buffer.GetValue(seed)!).Clone(); var slots = external.Cast<object>().ToArray();
        var source = type.GetConstructors(Flags | BindingFlags.Public).Single().Invoke([Reference(globals["$sub"]!), external]);
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$a.seed;class << $a;def marker;19;end;end");
        type.GetProperty("IsFrozen", Flags)!.SetValue(source, true);
        var fields = typeof(RubyObject).GetFields(Flags); var metadata = fields.Select(f => f.GetValue(source)).ToArray();
        var key = Reference(globals["$key"]!); var cacheFields = key.GetType().GetFields(Flags); var cache = cacheFields.Select(f => f.GetValue(key)).ToArray();
        Run("$b=$a.to_a;$c=$a.to_a;$d=$a.to_ary");
        var copy = Reference(globals["$b"]!);
        Assert.NotSame(source, copy); Assert.Same(source, Reference(globals["$d"]!));
        Assert.NotSame(copy, Reference(globals["$c"]!)); Assert.False((bool)type.GetProperty("IsFrozen", Flags)!.GetValue(copy)!);
        Assert.False((bool)typeof(RubyObject).GetProperty("HasInstanceVariables", Flags)!.GetValue(copy)!);
        Assert.Null(typeof(RubyObject).GetProperty("SingletonClass", Flags)!.GetValue(copy));
        Assert.Same(external, buffer.GetValue(source)); Assert.False((bool)owns.GetValue(source)!);
        Assert.Equal(slots, external.Cast<object>().ToArray()); Assert.Equal(metadata, fields.Select(f => f.GetValue(source)).ToArray());
        Assert.Equal(cache, cacheFields.Select(f => f.GetValue(key)).ToArray());
        Run("""
            $b=$a.to_a;$c=$a.to_a
            puts $a.to_ary.equal?($a),$b.class,$b.equal?($a),$b.equal?($c)
            puts $b.length,$a.tag,$a.marker
            puts $b[0].equal?($key),$b[1].nil?,$b[2].equal?(false)
            $b[0]<<'!';puts $key
            $b[0]='other';$b<<9;puts $a[0].equal?($key),$a.length,$b.length
            begin;$b.marker;rescue NoMethodError;puts 'no-singleton';end
            """);
        Assert.Equal("f8ea087b55bcc512bb1524c2dd5f12082d44f20fe835d208d15ecab07a9af118", Digest(output.ToString()));
        Assert.Same(external, buffer.GetValue(source)); Assert.Equal(slots, external.Cast<object>().ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NominalFrozenAndSpareLogicalStorageRemainUntouched(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Flags)!.GetValue(runtime)!;
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[];$a.push(1,2,3,4,5,6,7,8);$a.pop(6);class << $a;def tag;17;end;end");
        var source = Reference(globals["$a"]!); var type = source.GetType();
        type.GetProperty("IsFrozen", Flags)!.SetValue(source, true);
        var buffer = type.GetField("buffer", Flags)!; var backing = (Array)buffer.GetValue(source)!; var slots = backing.Cast<object>().ToArray();
        Run("raise 'identity' unless $a.to_a.equal?($a) && $a.to_ary.equal?($a);raise 'logical' unless $a.to_a.length==2 && $a.to_ary[-1]==2 && $a.to_a.tag==17");
        Assert.Same(backing, buffer.GetValue(source)); Assert.Equal(slots, backing.Cast<object>().ToArray());
        Run("class ConversionSource < Array;end;$sub=ConversionSource;$seed=[1,2]");
        var copySource = type.GetConstructors(Flags | BindingFlags.Public).Single().Invoke([Reference(globals["$sub"]!), backing]);
        // Logical count deliberately differs from the supplied physical storage.
        type.GetProperty("Count")!.SetValue(copySource, 2);
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [copySource]);
        Run("$b=$a.to_a;raise 'logical subclass' unless $b.length==2 && $b[0]==1 && $b[1]==2 && $b[2].nil?; $b<<3;raise 'isolation' unless $a.length==2");
        Assert.Same(backing, buffer.GetValue(copySource)); Assert.Equal(slots, backing.Cast<object>().ToArray());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveCurrentMethods(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[1];$b=[2]");
        using var query = runtime.PrepareBytecode("puts $a.to_a.equal?($a),$b.to_ary.equal?($b)", useJson: json);
        query.Execute(); Assert.Equal("true\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def to_a;nil;end;def to_ary;nil;end;end");
        query.Execute(); Assert.Equal("false\nfalse\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def to_a;self;end;end;class Array;private :to_ary;end");
        Run("puts $a.to_a.equal?($a);begin;$b.to_ary;rescue NoMethodError;puts 'private';end");
        Assert.Equal("true\nprivate\n", output.ToString());
    }

    private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static string Digest(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static void Check(string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute();
        Assert.Equal(expected, Digest(output.ToString()));
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
