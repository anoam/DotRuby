using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashProcDefaultTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        {
            yield return ["arity", arity, "185e0a21ac84065aa338155d18af45276e994d5bc36ac82a19acae29eca42bf2", json, optimize, exits];
            yield return ["basic", basic, "4c8a7f34abb380c4a31b809e33fc060c4b018f8201d6203f920e7243a07ebad4", json, optimize, exits];
            yield return ["block_params", block_params, "9ab5cb03aba7a016217775ac3df6e0e576e4a090f7d0462db3ee5beaf9712df6", json, optimize, exits];
            yield return ["clones", clones, "12afb49b8640246fcd8c4f5129f79575f9b56fcff3b1b3f6aa5599048ff94dae", json, optimize, exits];
            yield return ["consumers", consumers, "46a25bc90d6c2fd6296cec114f88f69c9041c2a1776cc41a81ef1e24d011c581", json, optimize, exits];
            yield return ["convert", convert, "f1705833b196f299f6319cb8818191e331f86ff6ead3cab4427ffd9f5fea5c24", json, optimize, exits];
            yield return ["dispatch", dispatch, "1a7a44528ee8b44546e66d2c71c5f28bae2aa0d4f388f98a0cb8bdeefdc50157", json, optimize, exits];
            yield return ["escape", escape, "d1bc6cf7f50a74c35429eb086e8509278a0466bfec9cb5c155fdd127c4a9ef94", json, optimize, exits];
            yield return ["identity", identity, "8d7664d3d1b2f334e2730a879a8abac018d4b3b4ea4c07b4363bef33452e7ec2", json, optimize, exits];
            yield return ["method_variants", method_variants, "5cbe98d70981d5c30b1d8f5e22ac533fcd83a10ee60fd1a0eabf560c8f7d055a", json, optimize, exits];
            yield return ["proc_override", proc_override, "af842a326ef8c80797cf5b92dd4c7ea108c0f46e31442b173625bf69ebf1ff6a", json, optimize, exits];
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

    private const string arity = """
h=Hash.new(17)
begin;h.default_proc(1);rescue ArgumentError=>e;puts e.message;end
begin;h.default_proc=();rescue ArgumentError=>e;puts e.message;end
begin;Hash.new(1){2};rescue ArgumentError=>e;puts e.message;end
for p in [-> {0},->(a){1},->(a,b){2},->(a,b,c){3}]
 begin;h.default_proc=p;puts h[:x];rescue TypeError=>e;puts e.message;end
end
puts h.default_proc.class
for x in [false,1,'str',Object.new]
 begin;h.default_proc=x;rescue TypeError=>e;puts e.message;end
end
puts h[:x]
""";

    private const string basic = """
n=0;h=Hash.new {|owner,key| n+=1;owner[key]=[n,key] };puts h.default,h.default_proc.class,h.length;puts h[:a],h[:a],n,h.length;puts h.default(:a),n;puts h.values_at(:b,:c),h.length;puts h.default_proc.call(h,:d),h.length
h.default=false;puts h.default_proc,h.default,h[:z];h.default_proc=nil;puts h.default,h[:z],h.default_proc
h.default_proc=->(owner,key){key};puts h.default,h[:z],h.default(:a);puts h.shift,h.clear.default_proc.class,h.shift
""";

    private const string block_params = """
h=Hash.new { 67 };puts h[:x]
h=Hash.new {|a| a[:v]=71;73 };puts h[:x],h[:v]
h=Hash.new {|a,b,c| [b,c] };puts h[:x]
""";

    private const string clones = """
class H < Hash;end
h=H.new {|owner,key| owner[key]=[key]};h[:a]=1
case h;in {a:,**rest};puts rest.class,rest.default_proc.class,rest[:b],rest.length;end
def rest(**kw);puts kw.class,kw.default_proc.class,kw[:c];end
def named(a: 0,**kw);puts kw.default_proc;end
rest(**h);named(**h);puts({**h}.default_proc)
def onward(**kw);rest(**kw);end
onward(**h);puts h.length
""";

    private const string consumers = """
n=0;h=Hash.new {|owner,key| n+=1;owner[:later]=61;key};h[:a]=nil;h[:b]=false
puts h[:a],h[:b],h.fetch(:x,17),h.delete(:x),h.key?(:x),h.shift,h.shift,h.shift,h.shift,n
puts h.values_at(:first,:later,:last),n
h.clear;puts h.default_proc.class,h.length,h.default,n
""";

    private const string convert = """
class C
 def initialize(p);@p=p;end
 def to_proc;puts 'convert';@p;end
 private :to_proc
end
h=Hash.new(17);p=->(a,b){23};h.default_proc=C.new(p);puts h[:x],h.default_proc.class
for x in [nil,false,1,'str']
 begin;h.default_proc=C.new(x);rescue TypeError=>e;puts e.message;end
 puts h[:x]
end
class E;def to_proc;raise 'conversion failed';end;end
begin;h.default_proc=E.new;rescue RuntimeError=>e;puts e.message;end
puts h[:x]
""";

    private const string dispatch = """
module Prefix
 def default_proc;puts 'getter';super;end
 def default_proc=(p);puts 'setter';super(p);end
 def default(k=nil);puts 'default';super;end
end
class Hash;prepend Prefix;end
h=Hash.new {|h,k| k};puts h[:a],h.default,h.default(:b),h.default_proc.class
h.default_proc=->(h,k){57};puts h[:x]
class << h;private :default;private :default_proc;private :default_proc=;end
puts h[:z]
begin;h.default_proc;rescue NoMethodError;puts 'private';end
begin;h.default_proc=nil;rescue NoMethodError;puts 'private setter';end
""";

    private const string escape = """
def make(v)
 Hash.new {|h,k| v+=1; [v,k]}
end
h=make(10);puts h[:a],h[:b]
def returns
 h=Hash.new { return 31 };h[:x];99
end
puts returns
def expired_return
 Hash.new { return 41 }
end
h=expired_return
begin;h[:x];rescue LocalJumpError=>e;puts e.message;end
h=Hash.new { break 43 }
begin;h[:x];rescue LocalJumpError=>e;puts e.message;end
h=Hash.new { next 47 };puts h[:x]
n=0;h=Hash.new { n+=1;redo if n<3;n };puts h[:x]
class H < Hash
 def initialize
  super
  self[:x]
 end
end
puts H.new { break 53 }
""";

    private const string identity = """
class H < Hash
 def initialize
  super
  @first=default_proc
  super
 end
 def same;@first==default_proc;end
end
h=H.new {|h,k| k};puts h.same
p=h.default_proc;puts p==h.default_proc,p.to_proc==p
case h;in {**rest};puts p==rest.default_proc;end
h.default_proc=p;puts p==h.default_proc
""";

    private const string method_variants = """
def optional(x=1);h=Hash.new {return x+100};h[:x];0;end
puts optional
 def rest(*args);h=Hash.new {return args[0]};h[:x];0;end
puts rest(103)
def keyword(x:107);h=Hash.new {return x};h[:x];0;end
puts keyword(x:109)
def mixed(x=1,y:113);Hash.new {return y};end
h=mixed
begin;[1].each {h[:x]};rescue LocalJumpError=>e;puts e.message;end
h=-> {Hash.new {return 127}}.call
begin;[1].each {h[:x]};rescue LocalJumpError=>e;puts e.message;end
h=Hash.new {break 131}
begin;[1].each {h[:x]};rescue LocalJumpError=>e;puts e.message;end
puts(for x in [1,2,3];break 137;end)
""";

    private const string proc_override = """
p=Hash.new {|a,b| 79}.default_proc
class << p;def call(*args);raise 'ruby call';end;def to_proc;puts 'proc convert';->(a,b){83};end;end
h={};h.default_proc=p;puts h[:x]
q=->(a,b){89};class << q;def to_proc;puts 'lambda convert';nil;end;end
begin;h.default_proc=q;rescue TypeError=>e;puts e.message;end
puts h[:x]
p=Hash.new {|a,b| 97}.default_proc
class << p;def call(*args);raise 'ruby call';end;end
h.default_proc=p;puts h[:x]
""";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExactOwnerKeyProcIdentityAndConvertedSetterResult(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$key=[];$h=Hash.new {|owner,key| $owner=owner;$seen=key;false};$p=$h.default_proc;$r=$h[$key];$again=$h.default_proc", json);
        var globals = Globals(runtime);
        Assert.Same(Reference(globals["$h"]!), Reference(globals["$owner"]!));
        Assert.Same(Reference(globals["$key"]!), Reference(globals["$seen"]!));
        Assert.Same(Reference(globals["$p"]!), Reference(globals["$again"]!));
        Assert.Equal("FalseClass", ((RubyObject)Reference(globals["$r"]!)).Class.Name);
        Run(runtime, "class C;def to_proc;$p;end;end;$c=C.new;$assigned=($h.default_proc=$c)", json);
        Assert.Same(Reference(globals["$c"]!), Reference(globals["$assigned"]!));
        var explicitRuntime = new RubyInterpreter(TextWriter.Null, new ExplicitSetterOptimizer());
        Run(explicitRuntime, "$p=->(h,k){k};class C;def to_proc;$p;end;end;$h={};$c=C.new;$assigned=($h.default_proc=$c)", json);
        var explicitGlobals = Globals(explicitRuntime);
        Assert.Same(Reference(explicitGlobals["$p"]!), Reference(explicitGlobals["$assigned"]!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreparedProcAccessUsesCurrentLookupAndVisibility(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        Run(runtime, "$h=Hash.new { 7 }", json);
        using var script = runtime.PrepareBytecode("begin;puts $h.default_proc.class;rescue NoMethodError;puts 'private';end", useJson: json);
        script.Execute();
        Run(runtime, "class Hash;def default_proc;17;end;end", json); script.Execute();
        Run(runtime, "class Hash;private :default_proc;end", json); script.Execute();
        Assert.Equal("Proc\nInteger\nprivate\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RecursiveMissRaisesRubyStackErrorAndRestoresDepth(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        Run(runtime, "$h=Hash.new {|h,k| h[k]}", json);
        var error = Assert.Throws<RubyRaisedException>(() => Run(runtime, "$h[:x]", json));
        Assert.Equal("SystemStackError", error.Error.Class.Name);
        Run(runtime, "$h.default=17;raise 'cleanup' if $h[:x]!=17", json);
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
    private sealed class ExplicitSetterOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan with { Body = Rewrite(plan.Body) };
        private static ExecutionPlan.Expression Rewrite(ExecutionPlan.Expression expression) => expression switch
        {
            ExecutionPlan.Statements statements => statements with { Body = statements.Body.Select(Rewrite).ToArray() },
            ExecutionPlan.GlobalWrite write => write with { Value = Rewrite(write.Value) },
            ExecutionPlan.Call call => call with { Arguments = call.Arguments.Select(Rewrite).ToArray(),
                AttributeWrite = call.Name == "default_proc=" ? false : call.AttributeWrite },
            _ => expression
        };
    }
}
