using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashDefaultTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        {
            yield return ["factories", factories, "b32b42c554e6dbf155d4ee1e6e002e474b6d920ef4199205ea9852481970ba49", json, optimize];
            yield return ["clone metadata", cloneMetadata, "e87e64f103b2aff404d92b2335a7cc9060f1d2ae637130ba33fd9e65948e87be", json, optimize];
            yield return ["scalar", scalar, "2658c1e4a5553f9e891377228fa08bbb00c8733aa0da9647e3e373c614927cb7", json, optimize];
            yield return ["initialize", initialize, "d64cd6d26674f728108cb4561daeaefde039c5744301d42e3c53ea1dd784eb04", json, optimize];
            yield return ["dispatch", dispatch, "29ffc97e4d4819242553db6a9f87d39b2c21464bbc85048012701967fa5ec658", json, optimize];
            yield return ["assignment", assignment, "440c205bef496118703248fb475cbb203a06f7c8d32f805ad1e6e4de95a5c3f7", json, optimize];
            yield return ["consumers", consumers, "58a26ed820978a7cb95554779aad1e45a220ba8f80108dff82d826cc63e9d9bf", json, optimize];
            yield return ["override_block", override_block, "97afb32146d8cc7352e8ddba149a17ee9e7faa84e5021a54a97f44f570f5e3a1", json, optimize];
            yield return ["prepared", prepared, "651994c3313eca7d6619b5cfc5076913eddcd8c2b030225f035ff5228f930539", json, optimize];
        }
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, source, json);
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    private const string factories = """
h=Hash.new(17);h[:a]=2
class << h;def default(*args);raise 'ruby default';end;end
case h;in {a:,**rest};puts a,rest.default,rest.class;end
puts({**h}.default);puts({z:1,**h}.default);puts({**h,z:1}.default)
def rest(**kw);puts kw.default,kw.length;end
def known(a:3,**kw);puts a,kw.default,kw.length;end
rest(**h);known(**h);rest(z:1,**h);rest(**h,z:1)
def onward(**kw);rest(**kw);end
onward(**h)
h.clear;rest(**h)
class Parent;def call(**kw);puts kw.default;end;end
class Child < Parent;def call(**kw);super;end;end
Child.new.call(**h)
""";

    private const string cloneMetadata = """
class ScalarSub < Hash
  def initialize(x)
    @memo=[]
    super(x)
  end
  def memo
    @memo
  end
end
h=ScalarSub.new(17)
h[:a]=3
class << h
  def singleton_tag
    51
  end
end
def probe(h)
  puts h.class,h.default
  begin;h.memo<<1;puts h.memo.length;rescue NoMethodError;puts 'no memo';end
  begin;puts h.singleton_tag;rescue NoMethodError;puts 'no singleton';end
end
def rest(**kw)
  probe(kw)
end
def named(a: 7,**kw)
  probe(kw)
end
def onward(**kw)
  rest(**kw)
end
puts 'literal'
probe({**h})
puts 'rest'
rest(**h)
puts 'named'
named(**h)
puts 'onward'
onward(**h)
puts 'pattern'
case h
in {a:,**r}
  probe(r)
end
puts 'source'
puts h.memo.length,h.singleton_tag
""";

    private const string scalar = """
h=Hash.new;puts h.class,h.length,h.default,h.default(:x),h[:x]
h=Hash.new(false);puts h.default,h[:x];h[:a]=nil;h[:b]=false;puts h.values_at(:a,:x,:b)
v=[];h=Hash.new(v);h[:x]<<7;h.default(:any)<<9;puts v,h.default,h.length
h.default=nil;puts h.default,h[:x];h.default=h;h[:x][:added]=23;puts h[:added],h.default[:added];h.clear;puts h.length,h.default.length,h.shift
begin;Hash.new(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.default(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.default=();rescue ArgumentError=>e;puts e.message;end
""";

    private const string initialize = """
class H < Hash
 def initialize(value=nil);@tag=17;super(value);self[:a]=3;99;end
 def tag;@tag;end
 def reset(*args);initialize(*args);end
end
h=H.new(false);puts h.class,h.tag,h.default,h[:a],h.length
r=h.reset(23);h[:via]=29;puts r,h[:via],h[:a],h.default,h.length
h.reset;puts h.default,h[:a],h[:via]
begin;h.reset(1,2);rescue ArgumentError=>e;puts e.message;end
puts h.default,h.length
begin;h.initialize;rescue NoMethodError;puts 'private';end
class Bare < Hash;def initialize;@tag=31;end;def tag;@tag;end;end
b=Bare.new;puts b.class,b.length,b.default,b.tag;b[:x]=7;puts b[:x]
class Hash;def reset_native(*args);initialize(*args);end;end
h={a:1};r=h.reset_native(false);r[:b]=2;puts h.values,h.default;h.reset_native;puts h.values,h.default
""";

    private const string dispatch = """
module InitPrefix
 def initialize(v=nil);puts 'init prefix';super(v);end
 def default(k=nil);puts 'default prefix';super;end
 def default=(v);puts 'set prefix';super(v);end
end
class Hash;prepend InitPrefix;end
h=Hash.new(11);puts h.default,h.default(:present),h[:missing],h.values_at(:missing)
h.default=13;puts h.default
class << h;def default(k=nil);puts 'private default';super;end;private :default;end
puts h[:x],h.values_at(:x)
begin;h.default;rescue NoMethodError;puts 'private';end
class << Hash;def new(v);puts 'class new';super(v);end;end
puts Hash.new(17)[:x]
""";

    private const string assignment = """
h=Hash.new(3)
class << h;def default=(v);super(v);91;end;end
puts(h.default=7);puts h.default;puts h.default=(11);puts h.default
puts h.default
""";

    private const string consumers = """
h=Hash.new(17);h[:a]=nil;h[:b]=false
puts h[:z],h.values_at(:z,:a,:b,:z),h.fetch(:z,19),h.delete(:z),h.key?(:z),h.member?(:z)
def kw(a:23,**rest);puts a,rest.keys;end
kw(**h);puts((h in {z:}), (h in {a:nil,b:false}));h.clear;puts h.default,h[:z],h.shift;kw(**h)
class << h;def default(key=nil);if key==:first;self.default=29;self[:later]=31;end;super;end;private :default;end
puts h.values_at(:first,:later,:last)
""";

    private const string override_block = """
class H < Hash;def initialize;@v=yield;end;def value;@v;end;end
h=H.new { 37 };puts h.class,h.value,h.default,h.length
begin;Hash.new(1){2};rescue ArgumentError=>e;puts e.message;end
""";

    private const string prepared = """
$h=Hash.new(3);puts $h[:x],$h.default
class Hash;def initialize(v);self.default=v+10;end;end
$h=Hash.new(3);puts $h[:x],$h.default
class Hash;def default(k=nil);super_value=41;super_value;end;end
puts $h[:x],$h.default
class Hash;private :default;end
puts $h[:x];begin;puts $h.default;rescue NoMethodError;puts 'private';end
""";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ScalarReinitializationSafelyClearsProcMode(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$h=Hash.new { 29 };$h[:a]=23;class << $h;def reset(*args);initialize(*args);end;end", json);
        Run(runtime, "$h.reset(17);raise 'state' if $h.default_proc!=nil || $h.default!=17 || $h[:x]!=17 || $h[:a]!=23", json);
        Run(runtime, "$h.reset;raise 'state' if $h.default_proc!=nil || $h[:x]!=nil || $h[:a]!=23", json);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedAllocationAndDefaultsUseLiveLookup(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var create = runtime.PrepareBytecode("$h=Hash.new(3)", useJson: json);
        using var read = runtime.PrepareBytecode("puts $h[:x],$h.default", useJson: json);
        create.Execute(); read.Execute();
        Run(runtime, "class Hash;def initialize(v);self.default=v+10;end;end", json);
        create.Execute(); read.Execute();
        Run(runtime, "class Hash;def default(k=nil);41;end;end", json);
        read.Execute();
        Run(runtime, "class Hash;private :default;end", json);
        Run(runtime, "puts $h[:x];begin;puts $h.default;rescue NoMethodError;puts 'private';end", json);
        Assert.Equal("3\n3\n13\n13\n41\n41\n41\nprivate\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllocationPayloadAndDefaultGetterPreserveClassIdentityAndStringCache(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "class H < Hash;end;$s='é';$h=H.new($s);$a=$h.default;$b=$h.default(:x)", json);
        var globals = Globals(runtime);
        var hash = Reference(globals["$h"]!);
        Assert.Equal("RubyHash", hash.GetType().Name);
        Assert.Equal("H", ((RubyObject)hash).Class.Name);
        var text = Reference(globals["$s"]!);
        Assert.Same(text, Reference(globals["$a"]!));
        Assert.Same(text, Reference(globals["$b"]!));
        var cache = text.GetType().GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        cache.SetValue(text, Enum.Parse(cache.FieldType, "Unknown"));
        Run(runtime, "$h.default;$h.default(:x);$h.clear;$h.default", json);
        Assert.Equal("Unknown", cache.GetValue(text)!.ToString());
        Assert.Same(text, Reference(hash.GetType().GetProperty("DefaultValue", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(hash)!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PublicCallAttributeWriteDistinguishesAssignmentFromMethodResult(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, new ExplicitSetterOptimizer());
        Run(runtime, "$h=Hash.new;class << $h;def default=(v);super(v);91;end;end", json);
        Run(runtime, "puts($h.default=7);puts $h.default", json);
        Assert.Equal("91\n7\n", output.ToString());
    }

    private sealed class ExplicitSetterOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan with { Body = Rewrite(plan.Body) };
        private static ExecutionPlan.Expression Rewrite(ExecutionPlan.Expression expression) => expression switch
        {
            ExecutionPlan.Statements statements => statements with { Body = statements.Body.Select(Rewrite).ToArray() },
            ExecutionPlan.Call call => call with
            {
                Arguments = call.Arguments.Select(Rewrite).ToArray(),
                AttributeWrite = call.Name == "default=" ? false : call.AttributeWrite
            },
            _ => expression
        };
    }

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Run(RubyInterpreter runtime, string source, bool json)
    {
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
