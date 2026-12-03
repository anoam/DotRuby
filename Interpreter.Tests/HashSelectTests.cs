using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashSelectTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        foreach (var method in new[] { "select", "filter" })
        foreach (var item in cases)
            yield return [item.Name, Expand(item.Source, method), item.Expected, item.Name == "captured", json, optimize, exits];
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
    private static string Expand(string source, string method) => source.Replace("OTHER", method == "select" ? "filter" : "select").Replace("SELECT", method);
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
    private static void Run(RubyInterpreter runtime, string source, bool json)
    { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
    private static readonly (string Name, string Source, string Expected)[] cases =
    [
        ("truth", truth, "0f8d9b805b147b1e95fb01a4c52b02288eb194e1369918d70972b67ec79b7c9e"),
        ("arity", arity, "4de36b9b8f7680eafee6cac99af3d1a9c1f3b3917343fea84f59542d603b5f0f"),
        ("binding", binding, "9c75f20de6cabf724e6d5352e59a4106a8af3e6e2ad324d2cf4b3d4477b2f7f0"),
        ("control", control, "c7f10eb1e3bd8ff6bd84bc7d911bba410644170668e02101f7a9086ccef9a02b"),
        ("copied", copied, "ab7f47a3859b5fb54f5aa2a1ee4767c51a1c03ba6039a59c282cb0e9a3fb114f"),
        ("bang", bang, "02deabaf74b12f0c2640caebca5f09ae0fda1cc5ddc3ba8ad29dfe601d665941"),
        ("guards", guards, "d21d12025110f0c1d240ad40881c9f25b5bf320299993d1edfcf3195c6fff30b"),
        ("enumerator", enumerator, "3f2d88017c7440dedd5f7f82d39f42dec3a44bcd21607bd80034ceb0d7fd95e4"),
        ("dispatch", dispatch, "d401a5832bb640f8f28ed3f15a578174b33b43dea1b18cbfff9397192e29e24e"),
        ("bypass", bypass, "d188a4c5da51d39edc4ab63c7377f02fa559e306cb87633726bf53dcf1bab4c2"),
        ("captured", captured, "dbb18525a6749615fe9e8752af631544bc8c9ca8c27b679f61ac2e211b49682c"),
    ];
    private const string truth = """
[{}, {a:nil,b:false,c:0,d:'',e:[],f:{}}].each do |h|
 r=h.SELECT{|k,v|puts k,v;v};puts r.class,r.keys,r.values,h.keys
 r[:proof]=17;puts h.delete(:proof),r.delete(:proof)
 r=h.SELECT!{|k,v|v};puts r.class,h.keys,h.values
 puts h.SELECT!{true}.class,h.SELECT!{false}.class
end
h={a:false,b:nil,c:true,d:0,e:Object.new};puts h.SELECT{|k,v|v}.keys;puts h.SELECT!{|k,v|v}.keys
""";
    private const string arity = """
h={a:1};begin;h.SELECT(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.SELECT!(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.SELECT(a:1);rescue ArgumentError=>e;puts e.message;end
begin;h.SELECT!(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.SELECT(**{}).class,h.SELECT!(**{}).class,h.keys
""";
    private const string binding = """
h={a:[1,2],b:false};h.SELECT{|one|puts one.class,one;true};h.SELECT!{|a,b,c|puts a,b,c;true};h.SELECT{puts 'none';true}
h={a:1,b:2};r=h.SELECT{|k,v|next k==:a};puts r.keys,h.keys
h={a:1};i=0;r=h.SELECT{|k,v|i=i+1;h[k]=9;redo if i==1;puts k,v;true};puts i,r.values,h.values
h={a:1};i=0;r=h.SELECT!{|k,v|i=i+1;h[k]=9;redo if i==1;puts k,v;true};puts i,r.class,h.values
""";
    private const string control = """
h={a:1,b:2,c:3};r=h.SELECT{|k,v|h[:effect]=17 if k==:a;break 19 if k==:b;false};puts r,h.keys
h={a:1,b:2,c:3};r=h.SELECT!{|k,v|break 17 if k==:b;false};puts r,h.keys;h[:after]=7;puts h.values
h={a:1,b:2};begin;h.SELECT{|k,v|begin;h[:effect]=23;raise 'failure' if k==:b;false;ensure;puts k;end};rescue RuntimeError=>e;puts e.message;end;puts h.keys
h={a:1,b:2};begin;h.SELECT!{|k,v|raise 'failure' if k==:b;false};rescue RuntimeError=>e;puts e.message;end;puts h.keys;h[:after]=9;puts h.length
class C;def run(h);h.SELECT{|k,v|return 19 if k==:b;false};end;def bang(h);h.SELECT!{|k,v|return 23 if k==:b;false};end;end
h={a:1,b:2};puts C.new.run(h),h.keys,C.new.bang(h),h.keys
r=->(h){h.SELECT{|k,v|return 29 if k==:b;false}};h={a:1,b:2};puts r.call(h),h.keys
r=->(h){h.SELECT!{|k,v|return 31 if k==:b;false}};puts r.call(h),h.keys
""";
    private const string copied = """
h={a:1,b:2,c:3};r=h.SELECT{|k,v|puts k,v;if k==:a;h[:b]=17;h.delete(:c);h[:new]=19;end;k!=:b};puts r.keys,r.values,h.keys,h.values
h={a:1,b:2};r=h.SELECT{|k,v|puts k,v;h.clear;true};puts r.keys,r.values,h.length
h={a:1,b:2};r=h.SELECT{|k,v|puts k,v;h.replace({z:23});h.rehash;h.compare_by_identity;true};puts r.keys,r.values,r.compare_by_identity?,h.keys,h.compare_by_identity?
h={a:[],b:[]};r=h.SELECT{|k,v|v<<7;true};puts r.values,h.values
h={a:1,b:2};r=h.SELECT{|k,v|h.OTHER!{false};true};puts r.keys,h.length
""";
    private const string bang = """
h={a:1,b:2,c:3,d:4};r=h.SELECT!{|k,v|puts k,v;if k==:a;h[:b]=17;h.delete(:c);end;k!=:d};puts r.class,h.keys,h.values
h={a:1,b:2};r=h.SELECT!{|k,v|h.clear;true};puts r.class,h.length
h={a:1,b:2};r=h.SELECT!{|k,v|h.delete(k);true};puts r.class,h.length
h={a:1};r=h.SELECT!{|k,v|h[k]=19;true};puts r.class,h.values
h={a:1};r=h.SELECT!{|k,v|h.delete(k);false};puts r.class,h.length
h={a:1,b:2};r=h.SELECT!{|k,v|h.replace(h);true};puts r.class,h.values
h={a:1,b:2,c:3};r=h.SELECT!{|k,v|h.OTHER!{|x,y|x!=:b};true};puts r.class,h.keys
""";
    private const string guards = """
h={a:1};begin;h.SELECT!{|k,v|h[:new]=7};rescue RuntimeError=>e;puts e.message;end;h[:after]=9;puts h.keys
h={a:1};begin;h.SELECT!{|k,v|h.replace({z:7})};rescue RuntimeError=>e;puts e.message;end;h[:after]=11;puts h.keys
h={a:1};h.SELECT!{|k,v|begin;h.rehash;rescue RuntimeError=>e;puts e.message;end;begin;h.compare_by_identity;rescue RuntimeError=>e;puts e.message;end;true};puts h.keys
h={a:1,b:2};h.each{|pair|h.SELECT!{|k,v|k!=:b};begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end};h[:after]=17;puts h.keys
h={a:1};h.each{|pair|r=h.SELECT{|k,v|begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end;true};puts r.keys};h[:after]=19;puts h.keys
""";
    private const string enumerator = """
h={a:1,b:2};e=h.SELECT;f=h.SELECT!;puts e.class,f.class,e.size,f.size;h[:c]=3;puts e.size,f.size,e.each.class,f.each.class
r=e.each{|k,v|puts k,v;k!=:b};puts r.keys,h.keys,e.size
r=f.each{|k,v|k!=:b};puts r.class,h.keys,f.size
x=e.each(9);y=f.each(11);puts x.class,y.class,x.size,y.size
begin;x.each{true};rescue ArgumentError=>err;puts err.message;end
begin;y.each{true};rescue ArgumentError=>err;puts err.message;end
class << h
 def SELECT(x=17);puts 'late copy',x;yield :key,23;29;end
 def SELECT!(x=19);puts 'late bang',x;yield :key,31;37;end
 def OTHER;raise 'other copy';end
 def OTHER!;raise 'other bang';end
 def size;raise 'size';end
 def length;raise 'length';end
 private :SELECT
 private :SELECT!
end
puts e.size,f.size,e.each{|k,v|puts k,v;true},f.each{|k,v|puts k,v;true},x.each{true},y.each{true}
""";
    private const string dispatch = """
module Wrap;def SELECT;puts 'prefix';super;end;def SELECT!;puts 'bang prefix';super;end;end
class Child<Hash;prepend Wrap;def marker;@marker;end;def mark;@marker=17;end;end
h=Child.new(19);h.mark;h[:a]=1;r=h.SELECT{true};puts r.class,r.default,r.default_proc,h.marker
puts h.SELECT!{true}.class;puts h.SELECT!{false}.class
class Child;private :SELECT;private :SELECT!;def hidden;puts SELECT{true}.class,SELECT!{true}.class;end;end
h.hidden;begin;h.SELECT{};rescue NoMethodError;puts 'private';end;begin;h.SELECT!{};rescue NoMethodError;puts 'private bang';end
class << h;def SELECT;23;end;def SELECT!;29;end;end;puts h.SELECT,h.SELECT!
h=Hash.new{|a,b|raise 'proc'};h[:a]=7;r=h.SELECT{true};puts r.default,r.default_proc,h.default_proc.class
h={}.compare_by_identity;a='a';b='a';h[a]=1;h[b]=2;r=h.SELECT{|k,v|v==1};puts r.compare_by_identity?,r.length,r[b],r[a],h.length
h={a:1,b:2};e=h.OTHER;f=h.OTHER!;class Hash;def SELECT;raise 'unrelated copy';end;def SELECT!;raise 'unrelated bang';end;end
puts e.each{true}.keys,f.each{true}.class,h.keys
""";
    private const string bypass = """
h=Hash.new{|a,b|raise 'proc'};h['abc']=1;h[:live]=false
class << h
 def each;raise 'each';end
 def each_pair;raise 'each pair';end
 def keys;raise 'keys';end
 def values;raise 'values';end
 def [](k);raise 'get';end
 def default(k=nil);raise 'default';end
 def size;raise 'size';end
 def length;raise 'length';end
 def delete(k);raise 'delete';end
 def clear;raise 'clear';end
 def dup;raise 'dup';end
 def initialize_copy(x);raise 'copy';end
 def delete_if;raise 'delete_if';end
 def keep_if;raise 'keep_if';end
 def reject;raise 'reject';end
 def reject!;raise 'reject bang';end
 def OTHER;raise 'other';end
 def OTHER!;raise 'other bang';end
end
class String;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end
class Hash;def []=(k,v);raise 'set';end;end
r=h.SELECT{|k,v|puts k,v;v};puts r.keys,r.values
h.SELECT!{|k,v|puts k,v;v};h.each_key{|k|puts k};puts h.SELECT.size,h.SELECT!.size
""";
    private const string captured = """
[false,true].each do |large|
 $a.slice!(0,99);$a<<'a';$b.slice!(0,99);$b<<'b'
 h={};if large;9.times{|i|h[i]=i};h.clear;end
 h[$a]=[7];h[$b]=[19];$b.slice!(0);$b<<'a'
 r=h.SELECT{|k,v|puts k,v;true};puts h.length,r.length,r[$b].class
 r.keys[0]<<'x';puts $a,r.keys,h.keys
 r.rehash;puts r.length,r.keys,r.values,h.length
end
""";
    private static void InstallKeys(RubyInterpreter runtime, bool json)
    {
        Run(runtime, "class Key<String;def hash;raise 'hash';end;end;$class=Key;$seed='abc'", json);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
        var seed = Reference(globals["$seed"]!); var type = seed.GetType();
        var encoding = type.GetProperty("Encoding", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)!.GetValue(seed)!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        foreach (var name in new[] { "a", "b" })
        {
            var key = constructor.Invoke([Reference(globals["$class"]!), encoding, Encoding.UTF8.GetBytes(name)]);
            globals["$" + name] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public,
                null, [typeof(RubyObject)], null)!.Invoke(null, [key]);
        }
    }
    public static IEnumerable<object[]> DispatchCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var method in new[] { "select", "filter", "select!", "filter!" })
            yield return [json, optimize, method];
    }
    [Theory][MemberData(nameof(DispatchCases))]
    public void PreparedDispatchUsesIndependentCurrentVisibilityAndBody(bool json, bool optimize, string method)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:1};$e=$h."+method, json);
        using var prepared = runtime.PrepareBytecode("puts $h."+method+"{|k,v|true}.class", useJson: json);
        prepared.Execute(); Run(runtime, "class Hash;def "+method+";23;end;end", json); prepared.Execute();
        Run(runtime, "class Hash;private :"+method+";end", json); Assert.Throws<RubyRaisedException>(() => prepared.Execute());
        Run(runtime, "puts $e.each{|k,v|false};class << $h;def "+method+";[];end;end", json); prepared.Execute();
        Assert.Equal((method.EndsWith('!') ? "NilClass" : "Hash")+"\nInteger\n23\nArray\n", output.ToString());
    }
}
