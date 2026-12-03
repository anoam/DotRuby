using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringCoercionTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BytesErrorsAndEffectsMatchCruby(bool json, bool optimize)
    {
        const string source = """
            ['UTF-8','US-ASCII','ASCII-8BIT'].each do |encoding|
             ['', 'abc', 'é', "\xE2\x82", "\xFF\x00"].each do |value|
              s=value.b.force_encoding(encoding);s << '';saved=s.b;h={s=>7}
              r=s.to_s {raise 'block called'};z=s.to_str {raise 'block called'}
              puts r.class,z.class,r.inspect,z.inspect,r.encoding.name,z.encoding.name
              puts r.length,z.length,r.valid_encoding?,z.valid_encoding?
              r << '!';z << '?';puts s.inspect,saved.bytes==value.bytes,h[value.b.force_encoding(encoding)]
             end
            end
            s='base';class << s;def marker;7;end;end
            puts s.to_s.marker,s.to_str.marker
            class String
             def bytes;raise 'bytes callback';end
             def encoding;raise 'encoding callback';end
             def initialize_copy(other);raise 'copy callback';end
            end
            puts "\xFF".b.to_s.inspect,"\xE2\x82".to_str.inspect
            def argument(s);puts 'argument';s.replace('effect');nil;end
            s='old'
            begin;s.to_s(argument(s));rescue ArgumentError=>e;puts e.class,e.message,s;end
            begin;s.to_str(nil,nil);rescue ArgumentError=>e;puts e.class,e.message;end
            begin;s.to_s(option:1);rescue ArgumentError=>e;puts e.message;end
            begin;s.to_str(option:1);rescue ArgumentError=>e;puts e.message;end
            """;
        AssertOutput(source, "String\nString\n\"\"\n\"\"\nUTF-8\nUTF-8\n0\n0\ntrue\ntrue\n\"!?\"\ntrue\n7\nString\nString\n\"abc\"\n\"abc\"\nUTF-8\nUTF-8\n3\n3\ntrue\ntrue\n\"abc!?\"\ntrue\n7\nString\nString\n\"é\"\n\"é\"\nUTF-8\nUTF-8\n1\n1\ntrue\ntrue\n\"é!?\"\ntrue\n7\nString\nString\n\"\\xE2\\x82\"\n\"\\xE2\\x82\"\nUTF-8\nUTF-8\n2\n2\nfalse\nfalse\n\"\\xE2\\x82!?\"\ntrue\n7\nString\nString\n\"\\xFF\\u0000\"\n\"\\xFF\\u0000\"\nUTF-8\nUTF-8\n2\n2\nfalse\nfalse\n\"\\xFF\\u0000!?\"\ntrue\n7\nString\nString\n\"\"\n\"\"\nUS-ASCII\nUS-ASCII\n0\n0\ntrue\ntrue\n\"!?\"\ntrue\n7\nString\nString\n\"abc\"\n\"abc\"\nUS-ASCII\nUS-ASCII\n3\n3\ntrue\ntrue\n\"abc!?\"\ntrue\n7\nString\nString\n\"\\xC3\\xA9\"\n\"\\xC3\\xA9\"\nUS-ASCII\nUS-ASCII\n2\n2\nfalse\nfalse\n\"\\xC3\\xA9!?\"\ntrue\n7\nString\nString\n\"\\xE2\\x82\"\n\"\\xE2\\x82\"\nUS-ASCII\nUS-ASCII\n2\n2\nfalse\nfalse\n\"\\xE2\\x82!?\"\ntrue\n7\nString\nString\n\"\\xFF\\x00\"\n\"\\xFF\\x00\"\nUS-ASCII\nUS-ASCII\n2\n2\nfalse\nfalse\n\"\\xFF\\x00!?\"\ntrue\n7\nString\nString\n\"\"\n\"\"\nASCII-8BIT\nASCII-8BIT\n0\n0\ntrue\ntrue\n\"!?\"\ntrue\n7\nString\nString\n\"abc\"\n\"abc\"\nASCII-8BIT\nASCII-8BIT\n3\n3\ntrue\ntrue\n\"abc!?\"\ntrue\n7\nString\nString\n\"\\xC3\\xA9\"\n\"\\xC3\\xA9\"\nASCII-8BIT\nASCII-8BIT\n2\n2\ntrue\ntrue\n\"\\xC3\\xA9!?\"\ntrue\n7\nString\nString\n\"\\xE2\\x82\"\n\"\\xE2\\x82\"\nASCII-8BIT\nASCII-8BIT\n2\n2\ntrue\ntrue\n\"\\xE2\\x82!?\"\ntrue\n7\nString\nString\n\"\\xFF\\x00\"\n\"\\xFF\\x00\"\nASCII-8BIT\nASCII-8BIT\n2\n2\ntrue\ntrue\n\"\\xFF\\x00!?\"\ntrue\n7\n7\n7\n\"\\xFF\"\n\"\\xE2\\x82\"\nargument\nArgumentError\nwrong number of arguments (given 1, expected 0)\neffect\nArgumentError\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 1, expected 0)\n", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NativeBodiesRemainIndependentAndUseOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            s='abc';class << s;def to_s;raise 'singleton to_s';end;end
            puts s.to_str
            begin;s.to_s;rescue RuntimeError=>e;puts e.message;end
            s='xyz';class << s;def to_str;raise 'singleton to_str';end;end
            puts s.to_s
            begin;s.to_str;rescue RuntimeError=>e;puts e.message;end
            puts 'a'+s,'xyz'.delete_prefix(s)
            class String;def to_s;raise 'class to_s';end;end
            puts 'native str'.to_str
            begin;'x'.to_s;rescue RuntimeError=>e;puts e.message;end
            class String;def to_str;'class str';end;end
            puts 'x'.to_str
            class String;private :to_str;end
            begin;'x'.to_str;rescue NoMethodError;puts 'private';end
            puts 'x'+'y'
            """;
        AssertOutput(source, "abc\nsingleton to_s\nxyz\nsingleton to_str\naxyz\n\nnative str\nclass to_s\nclass str\nprivate\nxy\n", json, optimize);
        const string reverse = """
            class String;def to_str;raise 'class to_str';end;end
            puts 'native s'.to_s
            begin;'x'.to_str;rescue RuntimeError=>e;puts e.message;end
            class String;def to_s;'class s';end;end
            puts 'x'.to_s
            class String;private :to_s;end
            begin;'x'.to_s;rescue NoMethodError;puts 'private';end
            puts 'x'.inspect
            """;
        AssertOutput(reverse, "native s\nclass to_str\nclass s\nprivate\n\"x\"\n", json, optimize);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NominalBaseIdentityIncludesFrozenAndSingletonStrings(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        var globals = Globals(runtime);
        Run(runtime, "$s=\"\\xE2\\x82\".b.force_encoding('UTF-8');class << $s;def marker;7;end;end", json);
        var source = Reference(globals["$s"]!);
        Freeze(source);
        Run(runtime, """
            $a=$s.to_s {raise 'block called'};$b=$s.to_str {raise 'block called'}
            puts $a.marker,$b.marker,$a.inspect,$b.encoding.name
            begin;$s.to_s(nil);rescue ArgumentError=>e;puts e.message;end
            begin;$s.to_str(nil,nil);rescue ArgumentError=>e;puts e.message;end
            begin;$a << '!';rescue FrozenError;puts 'frozen';end
            """, json);
        Assert.Same(source, Reference(globals["$a"]!));
        Assert.Same(source, Reference(globals["$b"]!));
        Assert.Equal("7\n7\n\"\\xE2\\x82\"\nUTF-8\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nfrozen\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TrueSubclassReturnsFreshMutableBaseSnapshots(bool json, bool frozen)
    {
        foreach (var encodingName in new[] { "UTF-8", "US-ASCII", "ASCII-8BIT" })
        foreach (var method in new[] { "to_s", "to_str" })
        foreach (var owned in new[] { false, true })
        {
            using var output = new StringWriter();
            var runtime = new RubyInterpreter(output);
            var globals = Globals(runtime);
            Run(runtime, """
                class CoercionSubclass < String
                 def bytes;raise 'bytes callback';end
                 def encoding;raise 'encoding callback';end
                 def initialize_copy(other);raise 'copy callback';end
                end
                $subclass=CoercionSubclass
                """ + ";$seed=''.force_encoding('" + encodingName + "')", json);
            var seed = Reference(globals["$seed"]!);
            var type = seed.GetType();
            var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
            var borrowed = new byte[] { 0x78, 0xc3, 0xa9, 0xff };
            var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
                [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
            var source = constructor.Invoke([Reference(globals["$subclass"]!), encoding, owned ? Array.Empty<byte>() : borrowed]);
            globals["$s"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
            if (owned) Run(runtime, "$s << \"x\\xC3\\xA9\\xFF\".b.force_encoding('" + encodingName + "')", json);
            if (owned) Run(runtime, "$early=$s." + method + ";$s << 'Z';puts $early.inspect;$s.replace($early)", json);
            Run(runtime, "$saved=$s.b;$hash={$s=>7};class << $s;def marker;7;end;end;puts $s.length,$s.valid_encoding?", json);
            if (frozen) Freeze(source);
            Run(runtime, "$a=$s." + method + " {raise 'block called'};$b=$s." + method + ";" + """
                puts $a.class,$b.class,$a.inspect,$a.encoding.name,$a.length,$a.valid_encoding?
                begin;$a.marker;rescue NoMethodError;puts 'fresh singleton';end
                $a << '!';$b.setbyte(0,89)
                puts $a.inspect,$b.inspect,$s.inspect,$saved.inspect
                puts $hash[$s]
                """, json);
            Assert.NotSame(source, Reference(globals["$a"]!));
            Assert.NotSame(source, Reference(globals["$b"]!));
            Assert.NotSame(Reference(globals["$a"]!), Reference(globals["$b"]!));
            var length = encodingName == "UTF-8" ? 3 : 4;
            var valid = encodingName == "ASCII-8BIT" ? "true" : "false";
            var quoted = encodingName == "UTF-8" ? "\"xé\\xFF\"" : "\"x\\xC3\\xA9\\xFF\"";
            var quotedA = quoted[..^1] + "!\"";
            var quotedB = "\"Y" + quoted[2..];
            Assert.Equal((owned ? quoted + "\n" : "") + $"{length}\n{valid}\nString\nString\n{quoted}\n{encodingName}\n{length}\n{valid}\nfresh singleton\n{quotedA}\n{quotedB}\n{quoted}\n\"x\\xC3\\xA9\\xFF\"\n7\n", output.ToString());
            Assert.Equal(new byte[] { 0x78, 0xc3, 0xa9, 0xff }, borrowed);
            if (!frozen)
            {
                output.GetStringBuilder().Clear();
                Run(runtime, "$s << 'Z';$s.force_encoding('ASCII-8BIT');puts $a.inspect,$b.inspect,$saved.inspect,$hash[$b]", json);
                Assert.Equal(quotedA + "\n" + quotedB + "\n\"x\\xC3\\xA9\\xFF\"\n\n", output.ToString());
            }
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NativeBodiesRespectExistingUndefinedMethodEntries(bool json)
    {
        foreach (var method in new[] { "to_s", "to_str" })
        {
            using var output = new StringWriter();
            var runtime = new RubyInterpreter(output);
            var globals = Globals(runtime);
            Run(runtime, "$s='x'", json);
            var stringClass = ((RubyObject)Reference(globals["$s"]!)).Class;
            typeof(RubyModule).GetMethod("UndefineMethod", BindingFlags.Instance | BindingFlags.NonPublic)!
                .Invoke(stringClass, [method]);
            var other = method == "to_s" ? "to_str" : "to_s";
            Run(runtime, "begin;$s." + method + ";rescue NoMethodError;puts 'undefined';end;puts $s." + other + ";puts 'a'+$s", json);
            Assert.Equal("undefined\nx\nax\n", output.ToString());
        }
    }

    private static void AssertOutput(string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, source, json);
        Assert.Equal(expected, output.ToString());
    }

    private static void Run(RubyInterpreter runtime, string source, bool json)
    {
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
    }

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Freeze(object source) => source.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
