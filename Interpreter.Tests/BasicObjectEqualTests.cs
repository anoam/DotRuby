using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class BasicObjectEqualTests
{
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedCallsObserveLaterDefinitions(bool json,bool optimize)
    {
        using var output=new StringWriter{NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string source){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
        Run("class Later;end;$a=Later.new;$b=Later.new");
        using var prepared=runtime.PrepareBytecode("puts $a.equal?($a),$a.equal?($b)",useJson:json);
        prepared.Execute();
        Run("class Later;def equal?(o);puts 'late';super;end;end");
        prepared.Execute();
        Run("class<<$a;def equal?(o);puts 'singleton';super;end;end");
        prepared.Execute();
        Run("class<<$a;private :equal?;end");
        Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Assert.Equal("true\nfalse\nlate\nlate\ntrue\nfalse\nsingleton\nlate\nsingleton\nlate\ntrue\nfalse\n",output.ToString());
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void NativeResultsAreCanonicalBooleansAndManagedIdentityIsUnchanged(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        using var script=runtime.PrepareBytecode("$t=true;$f=false;$a=1.25;$b=1.25;$yes=$a.equal?($b);$no=$a.equal?(nil)",useJson:json);
        script.Execute();
        var globals=(System.Collections.IDictionary)typeof(RubyInterpreter).GetField("globals",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
        Assert.Same(Reference(globals["$t"]!),Reference(globals["$yes"]!));
        Assert.Same(Reference(globals["$f"]!),Reference(globals["$no"]!));
        var a=globals["$a"]!;var b=globals["$b"]!;
        Assert.False((bool)a.GetType().GetMethod("HasSameIdentity")!.Invoke(a,[b])!);
    }
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["objects",objects,"2ec30f95e0cc49ad0ce45d764f6b2bc7d00c6b5081b14a4dcf316586204020dd",json,optimize,exits];
            yield return ["immediates",immediates,"9aa99b0b6e5401dac3cd1997bce21e655e248d80e51cef9b17aaafa160161551",json,optimize,exits];
            yield return ["floats",floats,"85d4778395a553b539e28b7d59720a2253a5bc75fbf10ae2767fa9adff48074c",json,optimize,exits];
            yield return ["root",root,"d577936eac6f74688b3340654641fdfe58260222f445be8a3d0627b3ac50cadb",json,optimize,exits];
            yield return ["bypass",bypass,"7e68fc5c978ad6f88d12590fb71210515bbbb9d7f543bd1076eb625865b18bbd",json,optimize,exits];
            yield return ["dispatch",dispatch,"a22cc0f1276d6cdb303b41635e49e3fc8278128c9440152ab37b88914c5a83ad",json,optimize,exits];
            yield return ["arguments",arguments,"7516df747243dcd833c6157a183fb70534b95b299633a9efe1addd257d7f3b17",json,optimize,exits];
            yield return ["canonicalkeys",canonicalkeys,"8036fbcbb9471783ac46072da60b96f2137d6ff12eee20a23519c9a5261095f4",json,optimize,exits];
        }
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
    {
        Assert.NotEmpty(name);
        using var output=new StringWriter{NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,
            new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
        using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
        Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer:IPlanOptimizer
    {
        public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;
    }
    private const string objects="""
a=Object.new;b=Object.new;puts a.equal?(a),a.equal?(b),b.equal?(a)
s='same';t='same';puts s.equal?(s),s.equal?(t),s==t
a=[1];b=[1];puts a.equal?(a),a.equal?(b),a==b
a={a:1};b={a:1};puts a.equal?(a),a.equal?(b),a==b
a=[];b=[];a<<a;b<<b;puts a.equal?(a),a.equal?(b)
puts Object.equal?(Object),Object.equal?(BasicObject),Kernel.equal?(Kernel)
"""+"\n";
    private const string immediates="""
puts nil.equal?(nil),nil.equal?(false),false.equal?(false),false.equal?(true),true.equal?(true)
puts 0.equal?(0),1.equal?(1),(-1).equal?(-1),1.equal?(1.0),1.0.equal?(1)
puts 4611686018427387903.equal?(4611686018427387903),(-4611686018427387904).equal?(-4611686018427387904)
puts 4611686018427387904.equal?(4611686018427387904),(-4611686018427387905).equal?(-4611686018427387905)
a=999999999999999999999999;puts a.equal?(a),a.equal?(999999999999999999999999)
puts :same.equal?(:same),:same.equal?(:other),:'hé'.equal?(:'hé')
"""+"\n";
    private const string floats="""
puts 0.0.equal?(0.0),1.0.equal?(1.0),1.25.equal?(1.25),(-2.5).equal?(-2.5)
puts (-0.0).equal?(-0.0),0.0.equal?(-0.0),1e300.equal?(1e300),1e-300.equal?(1e-300)
a=-0.0;b=1e300;puts a.equal?(a),b.equal?(b),a.equal?(b)
puts 2.0000000000000004.equal?(2.0000000000000004),2.0.equal?(2.0000000000000004)
"""+"\n";
    private const string root="""
a=BasicObject.new;b=BasicObject.new;puts a.equal?(a),a.equal?(b)
class Bare < BasicObject;def same(o);equal?(o);end;def equal?(o);super;end;end
a=Bare.new;b=Bare.new;puts a.same(a),a.same(b),a.equal?(a),a.equal?(b)
module Noise;def equal?(o);raise 'kernel leaked';end;end
module Kernel;include Noise;end
puts BasicObject.new.equal?(BasicObject.new)
class << a;def equal?(o);super;end;end
puts a.equal?(a),a.equal?(b)
"""+"\n";
    private const string bypass="""
class Poison
def ==(o);raise 'equals';end
def eql?(o);raise 'eql';end
def hash;raise 'hash';end
def to_int;raise 'int';end
def to_str;raise 'str';end
def to_hash;raise 'hash conversion';end
def to_ary;raise 'array conversion';end
def !;raise 'truth';end
end
a=Poison.new;b=Poison.new;puts a.equal?(a),a.equal?(b),a.equal?(nil)
class << a;def equal?(o);raise 'public identity';end;end
h={}.compare_by_identity;h[a]=17;h[b]=19;puts h[a],h[b],h.length
puts [a]==[a],[a].include?(a);x=[a];x.delete(a);puts x.length
class Lie;def equal?(o);true;end;end
a=Lie.new;b=Lie.new;h={}.compare_by_identity;h[a]=23;puts a.equal?(b),h.key?(a),h.key?(b)
"""+"\n";
    private const string dispatch="""
class Custom
def equal?(o);puts 'override';super;end
end
a=Custom.new;b=Custom.new;puts a.equal?(a),a.equal?(b)
class << a;def equal?(o);puts 'singleton';super;end;end
puts a.equal?(a),a.equal?(b)
class Hidden
private :equal?
def same(o);equal?(o);end
end
a=Hidden.new;puts a.same(a)
begin;a.equal?(a);rescue NoMethodError;puts 'private';end
class Forward
def equal?(other);super;end
end
a=Forward.new;puts a.equal?(a){raise 'ignored'},a.equal?(Object.new){raise 'ignored'}
"""+"\n";
    private const string arguments="""
a=Object.new
begin;a.equal?;rescue ArgumentError=>e;puts e.message;end
begin;a.equal?(a,a);rescue ArgumentError=>e;puts e.message;end
begin;a.equal?(**{});rescue ArgumentError=>e;puts e.message;end
puts a.equal?(a,**{}),a.equal?(x:1),a.equal?({x:1})
begin;a.equal?(a,x:1);rescue ArgumentError=>e;puts e.message;end
puts a.equal?(a){raise 'ignored'},a.equal?(nil){break 42}
def forward(a,**kw);a.equal?(**kw);end
puts forward(a,x:1)
"""+"\n";
    private const string canonicalkeys="""
a={'same'=>1};b={'same'=>2};s=a.keys[0];t=b.keys[0]
puts s.equal?(t),s.equal?(s),s.equal?('same')
c={}.compare_by_identity;c[s]=3;puts c.key?(t),c.key?('same')
s='a';t='a';a={s=>1};b={t=>2};puts a.keys[0].equal?(b.keys[0]),s.equal?(a.keys[0])
s<<'b';puts a.keys[0],s,a.keys[0].equal?(b.keys[0])
"""+"\n";
}
