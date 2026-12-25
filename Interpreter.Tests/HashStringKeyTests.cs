using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashStringKeyTests
{
    public static IEnumerable<object[]> OracleCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["strings", strings, "70ee25d721a988956ae26b7b93a32db180f81c1b0fc72d72af47a361a1db4446", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["callbacks", callbacks, "ce0ac4090b06131e1e32e3660902bc99215e38a7bcc607d77a23af049b8e8839", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["partitions", partitions, "e0a7ebe1ef305b8d8ecd2a645fa9491df4361bfbde582e1a96d462b000cb9326", json, optimize];
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
            yield return ["eql-api", eql_api, "a59bb7ddd872bc55be900013e12645af8a5b07182e259306ded46abc4f67ef0b", json, optimize];
    }

    [Theory]
    [MemberData(nameof(OracleCases))]
    public void MatchesPinnedNativeStringLookup(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, Digest(output.ToString()));
    }

    private const string strings = """
        def checks(s, clean)
          h={s=>7}
          puts h[s],h[clean],h[clean.b],h[s.b],s==clean,s.valid_encoding?,s.ascii_only?
          h[clean]=9
          puts h[s],h[clean],h[clean.b]
        end
        s="a\xFFb";s.slice!(-2);checks(s,'ab')
        s="aéb";s.slice!(1);checks(s,'ab')
        s="\u007F";s.tr!("\u007F","\u0080");checks(s,"\xC2\x80")
        s="b";s.tr!("a-c","\uD7FF-\uE000");checks(s,"\xED\xA0\x80")
        class String
          def hash;raise 'hash called';end
          def eql?(other);puts 'base eql';false;end
        end
        h={'abc'=>1};puts h['abc'],h['abc'.b]
        q='abc';class << q
          def eql?(other);puts 'query eql';7;end
          private :eql?
        end
        puts h[q]
        k='abc';class << k
          def eql?(other);raise 'stored eql called';end
        end
        h={k=>2};puts h['abc']
        """ + "\n";

    private const string callbacks = """
        $h={'abc'=>7};$q='abc';$calls=0
        class << $q
          def hash;raise 'hash';end
          def eql?(other)
            $calls += 1
            $h[:side]=9
            $h['abc']=8
            other == 'abc'
          end
          private :eql?
        end
        puts $h[$q],$h[:side],$calls
        puts $h.[]=($q,11),$h['abc'],$calls
        class << $q
          def eql?(other);$calls += 1;nil;end
        end
        puts $h[$q],$calls
        class << $q
          def eql?(other);raise 'eql failure';end
        end
        begin;puts $h[$q];rescue RuntimeError => e;puts e.message;end
        puts $h['abc']
        # Hash is captured before the callback mutates the query and before copying.
        $h={'abc'=>12};$q='abc'
        class << $q
          def eql?(other);self << '!';false;end
        end
        $h[$q]=13
        puts $q,$h['abc'],$h['abc!'],$h[$q]
        # Nested lookup/update uses a separate bound and leaves the outer entry live.
        $h={'abc'=>21};$q='abc';$inside=false
        class << $q
          def eql?(other)
            if !$inside
              $inside=true
              puts $h[$q]
              $h[$q]=22
            end
            true
          end
        end
        puts $h[$q],$h['abc']
        # Default String eql? blocks Object and included module definitions.
        class Object;def eql?(other);raise 'object eql';end;end
        module AfterString;def eql?(other);raise 'included eql';end;end
        class String;include AfterString;end
        q='abc';class << q;def marker;1;end;end
        puts({'abc'=>31}[q])
        module BeforeString
          def eql?(other);puts 'prepend eql';super;end
        end
        class String;prepend BeforeString;end
        puts({'abc'=>32}[q])
        # Growth in an already large native table while comparing a String.
        $h={};12.times{|i|$h[i]=i};$h['abc']=41;$q='abc';$grew=false
        class << $q
          def eql?(other)
            if !$grew
              $grew=true
              20.times{|i|$h[i]=i}
              $h['abc']=42
            end
            true
          end
        end
        puts $h[$q],$h[19],$h['abc']
        """ + "\n";

    private const string partitions = """
        sources=['ab','ab'.b,'ab'.force_encoding('US-ASCII'),"a\xFFb","aéb",'a'.tr('^x','é'),'bb'.tr('a-e',"\u{D7FF}-\u{E002}"),"\xFF","\xFF".b,"\xFF".force_encoding('US-ASCII'),'',''.b]
        sources[3].slice!(-2);sources[4].slice!(1)
        queries=['ab','ab'.b,'ab'.force_encoding('US-ASCII'),"é","é".b,"\xED\xA0\x80\xED\xA0\x80","\xED\xA0\x80\xED\xA0\x80".b,"\xFF","\xFF".b,"\xFF".force_encoding('US-ASCII'),'',''.b]
        sources.each do |s|
          h={s=>7}
          queries.each{|q|puts h[q]}
          puts h[s],h[s.b],s.valid_encoding?,s.ascii_only?
          many={};12.times{|i|many[i]=i};many[s]=8
          queries.each{|q|puts many[q]}
          puts many[s],many[s.b]
        end
        """ + "\n";

    private const string eql_api = """
        class Convertible;def to_str;raise 'conversion';end;end
        puts 'a'.eql?('a'), 'a'.eql?('a'.b), 'é'.eql?('é'.b), 'a'.eql?(Convertible.new), 'a'.eql?(nil)
        begin;'a'.eql?;rescue ArgumentError=>e;puts e.message;end
        begin;'a'.eql?('a','b');rescue ArgumentError=>e;puts e.message;end
        q='a';class << q
          def eql?(other);puts 'single eql';super;end
        end
        puts q.eql?('a'),({'a'=>7}[q])
        puts 'a'.eql?('a'){raise 'block'}
        class String;private :eql?;end
        begin;'a'.eql?('a');rescue NoMethodError;puts 'private';end
        puts({'a'=>8}[q])
        """ + "\n";

    private const string subclass_body = """
        $h={$key=>7};puts $h[$key],$h['abc'];puts $h[$query]
        $key << '!';puts $h[$key],$h['abc'],$h['abc!']
        $h[$key]=9;puts $h[$key],$h['abc!']
        $h['abc!']=11;puts $h[$key],$h['abc!'],$key.marker
        $q='abc!';class << $q
          def eql?(other);puts 'base query eql';super;end
        end
        puts $h[$q]
        """ + "\n";

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RetainsNominalSubclassAndItsMetadataWithCapturedInsertionHash(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("""
            class LiveKey < String
              def eql?(other);puts 'sub eql';super;end
              private :eql?
              def hash;raise 'hash';end
              def marker;@marker;end
              def mark;@marker=17;end
            end
            $class=LiveKey;$seed='abc'
            """);
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var key = constructor.Invoke([Reference(globals["$class"]!), encoding, Encoding.UTF8.GetBytes("abc")]);
        globals["$key"] = Wrap(key);
        globals["$query"] = Wrap(constructor.Invoke([Reference(globals["$class"]!), encoding, Encoding.UTF8.GetBytes("abc")]));
        Run("$key.mark");
        Run(subclass_body);
        Assert.Equal("5f829e84f1bd1836323156e2fee625d25a3e4cc9e8e9af4aeba695451a32fb79", Digest(output.ToString()));
        var entries = Entries(Reference(globals["$h"]!));
        Assert.Equal(2, entries.Length);
        Assert.All(entries, entry => Assert.Same(key, Reference(entry.GetType().GetField("Item1")!.GetValue(entry)!)));
        Assert.False((bool)type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(key)!);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExactBaseStringOwnershipSeparatesBorrowedStorageAndPreservesOwnedSharing(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("$seed='abc'");
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        byte[] external = [97, 98, 99];
        var key = constructor.Invoke([((RubyObject)seed).Class, encoding, external]);
        globals["$key"] = Wrap(key);
        Run("$hash={$key=>7}");
        var stored = StoredKey(globals, "$hash");
        Assert.NotSame(key, stored);
        Assert.NotSame(external, Buffer(stored));
        external[0] = 88;
        Run("puts $hash['abc'],$hash['Xbc']");
        Assert.Equal("7\n\n", output.ToString());
        Assert.True((bool)type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(stored)!);
        output.GetStringBuilder().Clear();
        Run("$key='';$key << 'abc';class << $key;def marker;17;end;end;$key.length;$key.valid_encoding?");
        key = Reference(globals["$key"]!);
        var sourceBuffer = Buffer(key);
        sourceBuffer.AsSpan(3).Fill(255);
        Run("$before=$key.b;$hash={$key=>8};$same_hash={$key=>9}");
        stored = StoredKey(globals, "$hash");
        Assert.Same(sourceBuffer, Buffer(stored));
        Assert.NotSame(key, stored);
        Assert.Null(typeof(RubyObject).GetProperty("SingletonClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(stored));
        globals["$frozen"] = Wrap(stored);
        Run("$retained={$frozen=>11};$hash['abc'.b]=12;$key << '!';puts $hash['abc'],$hash['abc!'],$retained['abc']");
        Assert.Same(stored, StoredKey(globals, "$hash"));
        Assert.Same(stored, StoredKey(globals, "$retained"));
        Assert.NotSame(sourceBuffer, Buffer(Reference(globals["$key"]!)));
        Assert.Equal("12\n\n11\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HashObservesOnlyNativeCoderangePartitionsAndBypassesCallbacksInIdentityMode(bool json)
    {
        foreach (var tag in new[] { "UTF-8", "US-ASCII", "ASCII-8BIT" })
        foreach (var bytes in new[] { Array.Empty<byte>(), new byte[] { 97 }, new byte[] { 255 } })
        foreach (var saved in new[] { "Unknown", "SevenBit", "Valid", "Broken" })
        {
            // Each row tests an initial snapshot. Native fstring hits retain
            // the first target's cache, so separate runtimes isolate rows.
            var runtime = new RubyInterpreter(TextWriter.Null);
            void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
            Run("$seed='x'");
            var globals = Globals(runtime);
            var seed = Reference(globals["$seed"]!);
            var type = seed.GetType();
            var codeRange = type.GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var replace = type.GetMethod("ReplaceBytes", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Run("$key=''.force_encoding('" + tag + "')");
            var key = Reference(globals["$key"]!);
            replace.Invoke(key, [bytes, type.GetProperty("Encoding")!.GetValue(key)]);
            codeRange.SetValue(key, Enum.Parse(codeRange.FieldType, saved));
            Run("$hash={$key=>7}");
            var expected = saved != "Unknown" || tag == "ASCII-8BIT" || bytes.Length == 0 ? saved :
                bytes[0] < 128 ? "SevenBit" : tag == "US-ASCII" || bytes[0] == 255 ? "Broken" : "Valid";
            Assert.Equal(expected, codeRange.GetValue(key)!.ToString());
            Assert.Equal(expected, codeRange.GetValue(StoredKey(globals, "$hash"))!.ToString());
        }
        var otherRuntime = new RubyInterpreter(TextWriter.Null);
        const string identitySource = """
            class OtherKey
              def hash
                raise 'hash'
              end
              def eql?(other)
                raise 'eql'
              end
            end
            a = OtherKey.new
            b = OtherKey.new
            hash = {}.compare_by_identity
            hash[a] = 7
            raise 'existing key' if hash[a] != 7
            raise 'other key' if hash[b] != nil
            hash[1] = 8
            raise 'integer' if hash[1] != 8
            """;
        using var otherScript = otherRuntime.PrepareBytecode(identitySource, useJson: json);
        otherScript.Execute();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedLookupResolvesLatePrivateStringEqlOverrides(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("$h={'abc'=>7};$q='abc';class << $q;def marker;1;end;end");
        using var lookup = runtime.PrepareBytecode("puts $h[$q]", useJson: json);
        lookup.Execute();
        Run("class << $q;def eql?(other);puts 'late false';false;end;end");
        lookup.Execute();
        Run("class << $q;def eql?(other);puts 'late private';super;end;private :eql?;end");
        lookup.Execute();
        Assert.Equal("f33af0a8e0aaa739c30f4bdf0ee98d91cc2e78c4db44ee2beea611353be46232", Digest(output.ToString()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SmallTableGrowthDuringEqlKeepsMatchedLogicalEntry(bool json)
    {
        // Native-only callbacks-growth-unsafe.rb returns a stale ar-table slot
        // after this transition. The managed contract returns the live entry.
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        const string source = """
            $h={'abc'=>41};$q='abc';$grew=false
            class << $q
              def eql?(other)
                if !$grew
                  $grew=true
                  20.times{|i|$h[i]=i}
                  $h['abc']=42
                end
                true
              end
            end
            puts $h[$q],$h[19],$h['abc']
            """;
        using var script = runtime.PrepareBytecode(source, useJson: json);script.Execute();
        Assert.Equal("42\n19\n42\n", output.ToString());
    }

    private static object[] Entries(object hash) => ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().ToArray();
    private static object StoredKey(IDictionary globals, string name)
    {
        var entry = Entries(Reference(globals[name]!))[0];
        return Reference(entry.GetType().GetField("Item1")!.GetValue(entry)!);
    }
    private static byte[] Buffer(object text)
    {
        var backing = text.GetType().GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(text)!;
        return (byte[])backing.GetType().GetProperty("Bytes")!.GetValue(backing)!;
    }
    private static object Wrap(object value) => typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!
        .GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [value])!;
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static string Digest(string output) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output))).ToLowerInvariant();
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
