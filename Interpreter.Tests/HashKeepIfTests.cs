using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashKeepIfTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        {
            yield return ["basic", basic, "bcd72844cf4252795c852c4879277a3223d136fabfe2d63ee6c63e6daf6e7999", json, optimize, exits];
            yield return ["binding", binding, "e7563f47ed2a7c19fb3e2915d669518f6a0fcdfb5365d0b843616954279c28a6", json, optimize, exits];
            yield return ["control", control, "82a8806162ecf5724f20b31087c16fc5e505c604661213ccae6df24328a3b576", json, optimize, exits];
            yield return ["mutations", mutations, "a73b361ecf7c85053db2a330392b40a209cd37f68ca910a2f0097e432f3bafdc", json, optimize, exits];
            yield return ["guards", guards, "2cc3fbcd4b2e6a65e4f67e5d0961fa5906f56c40d43a4ad66fb0adc0a3d2af44", json, optimize, exits];
            yield return ["enumerator", enumerator, "a32d2e1eaec7c7c4ca30989841957ace68b97d66ce0c371c01f5f7e138cc225c", json, optimize, exits];
            yield return ["dispatch", dispatch, "4e9cdd3c98a19766e4f8ae6158528138caff39828fe97609186b2809b80e6c4d", json, optimize, exits];
            yield return ["bypass", bypass, "bcccd4d0b44393a4c3bdadef4385f7d6e508ac1174d6777e21fd6e50c261e1a3", json, optimize, exits];
        }
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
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
    private const string basic = """
[{}, {a:nil}, {a:false,b:0,c:'',d:[],e:{}}, {nil=>7,false=>nil,a:false,b:9}].each do |h|
 r=h.keep_if{|k,v|puts k,v;v};puts r.class,h.keys,h.values
 r[:proof]=17;puts h.delete(:proof)
end
h={a:1,b:2,c:3};puts h.keep_if{|k,v|false}.keys,h.keep_if{|k,v|nil}.keys,h.keep_if{|k,v|0}.length
h={a:1};begin;h.keep_if(1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;h.keep_if(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.keep_if(a:1);rescue ArgumentError=>e;puts e.message;end
puts h.keep_if(**{}).class,h.keys
h={a:false,b:nil,c:true,d:0,e:Object.new};h.keep_if{|k,v|v};puts h.keys,h.values[0],h.values[1],h.values[2].class

""";
    private const string binding = """
h={a:[1,2],b:false};h.keep_if{|one|puts one.class,one;false};h.keep_if{|a,b,c|puts a,b,c;false};h.keep_if{puts 'none';false}
h={a:1,b:2};r=h.keep_if{|k,v|next k==:a};puts r.keys
h={a:1};i=0;h.keep_if{|k,v|i=i+1;h[k]=9;redo if i==1;puts k,v;false};puts i,h.values
""";
    private const string control = """
h={a:1,b:2,c:3};r=h.keep_if{|k,v|break 17 if k==:b;false};puts r,h.keys;h[:after]=7;puts h.values
h={a:1,b:2,c:3};begin;h.keep_if{|k,v|begin;raise 'failure' if k==:b;false;ensure;puts k;end};rescue RuntimeError=>e;puts e.message;end;puts h.keys;h[:after]=9;puts h.length
class C;def run(h);h.keep_if{|k,v|begin;return 19 if k==:b;false;ensure;puts k;end};end;end
h={a:1,b:2,c:3};puts C.new.run(h),h.keys;h[:after]=11;puts h.length
r=->(h){h.keep_if{|k,v|return 23 if k==:b;false}};h={a:1,b:2};puts r.call(h),h.keys;h[:after]=13;puts h.length
""";
    private const string mutations = """
h={a:1,b:2,c:3,d:4};h.keep_if{|k,v|puts k,v;if k==:a;h[:b]=17;h.delete(:c);end;k==:d};puts h.keys,h.values
h={a:1,b:2};h.keep_if{|k,v|puts k,v;h.clear;false};puts h.length;h[:after]=7;puts h.keys
h={a:1,b:2,c:3};h.keep_if{|k,v|puts k,v;h.delete(k);false};puts h.length
h={a:1,b:2};h.keep_if{|k,v|h.replace(h);h[k]=19;false};puts h.keys,h.values
h={a:1,b:2,c:3};h.keep_if{|k,v|if k==:a;h.shift;end;false};puts h.length
h={a:1,b:2,c:3};h.keep_if{|k,v|if k==:a;h.keep_if{|x,y|x==:b};end;false};puts h.keys
""";
    private const string guards = """
h={a:1,b:2};begin;h.keep_if{|k,v|h[:new]=7};rescue RuntimeError=>e;puts e.message;end;puts h.keys;h[:after]=9;puts h.length
h={a:1};begin;h.keep_if{|k,v|h.replace({z:7})};rescue RuntimeError=>e;puts e.message;end;h[:after]=11;puts h.keys
h={a:1};h.keep_if{|k,v|begin;h.rehash;rescue RuntimeError=>e;puts e.message;end;begin;h.compare_by_identity;rescue RuntimeError=>e;puts e.message;end;false};puts h.keys
h={a:1,b:2};h.keep_if{|k,v|h.each_key{|x|break};begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end;false};h[:after]=13;puts h.keys
h={a:1,b:2};h.each{|pair|h.keep_if{|k,v|k==:b};begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end};h[:after]=17;puts h.keys
h={a:1};h.keep_if{|k,v|h.clear;begin;h.rehash;rescue RuntimeError=>e;puts e.message;end;begin;h[:new]=1;rescue RuntimeError=>e;puts e.message;end;false};h[:after]=19;puts h.keys
""";
    private const string enumerator = """
h={a:1,b:2};e=h.keep_if;puts e.class,e.size;h[:c]=3;puts e.size,e.each.class;r=e.each{|k,v|puts k,v;k==:b};r[:proof]=7;puts h.keys,e.size
f=e.each(9);puts f.class,f.size,e.size;begin;f.each{|k,v|true};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << h
 def keep_if(x=17);puts 'late',x;yield :key,23;29;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :keep_if
end
puts e.size,e.each{|k,v|puts k,v;false},f.each{|k,v|puts k,v;false}
""";
    private const string dispatch = """
module Wrap;def keep_if;puts 'prefix';super;end;end
class Child<Hash;prepend Wrap;end
h=Child.new;h[:a]=1;puts h.keep_if{|k,v|true}.class,h.length
class Child;private :keep_if;def hidden;keep_if{|k,v|false};end;end
puts h.hidden.class;begin;h.keep_if{};rescue NoMethodError;puts 'private';end
class << h;def keep_if;31;end;end;puts h.keep_if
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
 def reject!;raise 'reject';end
end
class String;def hash;raise 'hash';end;def eql?(v);raise 'eql';end;end
h.keep_if{|k,v|puts k,v;v};h.each_key{|k|puts k};puts h.keep_if.size
""";
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedDispatchUsesCurrentVisibilityAndBody(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$h={a:1};$e=$h.keep_if", json);
        using var prepared = runtime.PrepareBytecode("puts $h.keep_if{|k,v|false}.class", useJson: json);
        prepared.Execute(); Run(runtime, "class Hash;def keep_if;23;end;end", json); prepared.Execute();
        Run(runtime, "class Hash;private :keep_if;end", json); Assert.Throws<RubyRaisedException>(() => prepared.Execute());
        Run(runtime, "puts $e.each{|k,v|false};class << $h;def keep_if;[];end;end", json); prepared.Execute();
        Assert.Equal("Hash\nInteger\n23\nArray\n", output.ToString());
    }
}
