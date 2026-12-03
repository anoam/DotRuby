using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class NilPredicateTests
{
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedCallsObserveBothCurrentOwners(bool json,bool optimize)
    {
        using var output=new StringWriter{NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string source){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
        Run("class Later;end;$a=Later.new");
        using var prepared=runtime.PrepareBytecode("puts $a.nil?,nil.nil?",useJson:json);
        prepared.Execute();
        Run("module Kernel;def nil?;23;end;end");
        prepared.Execute();
        Run("class Later;def nil?;super;end;end;class<<$a;def nil?;super;end;end");
        prepared.Execute();
        Run("class NilClass;def nil?;super;end;end");
        prepared.Execute();
        Run("class<<$a;private :nil?;end");
        Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Assert.Equal("false\ntrue\n23\ntrue\n23\ntrue\n23\n23\n",output.ToString());
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void BothOwnersReturnCanonicalBooleanReferences(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        using var script=runtime.PrepareBytecode("$t=true;$f=false;$yes=nil.nil?;$no=Object.new.nil?",useJson:json);
        script.Execute();
        var globals=(System.Collections.IDictionary)typeof(RubyInterpreter).GetField("globals",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
        Assert.Same(Reference(globals["$t"]!),Reference(globals["$yes"]!));
        Assert.Same(Reference(globals["$f"]!),Reference(globals["$no"]!));
    }
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["values",values,"40b0ac0b2165a82035d530b70ebbdaa0fe37cb3238b4c2f246853816dcc04b34",json,optimize,exits];
            yield return ["root",root,"154961c2789861210f71e84dffd27dd41004f96df0263c23c8a9da48e6334f68",json,optimize,exits];
            yield return ["dispatch",dispatch,"2d5c5de5f0a3382e7e72bd0b453134b514b4b373b42aed4ade1ed203801ea415",json,optimize,exits];
            yield return ["kernel",kernel,"8df7024abaf5541547c7aac451eb7bf84465b383b82e9eb72e82bcc2fb3a9ae1",json,optimize,exits];
            yield return ["arguments",arguments,"08c0976b69804f34ae6481283a47e4a39029742cb5f78c0a519688d809bc6a49",json,optimize,exits];
            yield return ["effects",effects,"d8e82b8789107f412e6e63d3ee43c2e59184ff2fa7b3a58d05c429152bbac738",json,optimize,exits];
            yield return ["bypass",bypass,"b8c77a864147a827751b38954756ea3294b6e725092a22825bd82be8cff2ec1c",json,optimize,exits];
            yield return ["truth",truth,"5078742cca7ea7e8c35f1f926cb9f0a280995e085e9537049a9306b62a008268",json,optimize,exits];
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
    private const string values="""
puts nil.nil?,false.nil?,true.nil?,0.nil?,1.nil?,(-1).nil?
puts 999999999999999999999999.nil?,1.25.nil?,(-0.0).nil?,1e300.nil?
puts :nil.nil?,''.nil?,'nil'.nil?,[].nil?,{}.nil?,Object.new.nil?
puts Object.nil?,NilClass.nil?,Kernel.nil?,BasicObject.nil?
"""+"\n";
    private const string root="""
begin;BasicObject.new.nil?;rescue NoMethodError;puts 'bare missing';end
class Bare < BasicObject;def check;nil?;end;end
begin;Bare.new.check;rescue NoMethodError;puts 'inherited missing';end
class Included < BasicObject;include ::Kernel;end
puts Included.new.nil?
class Hidden
private :nil?
def check;nil?;end
end
a=Hidden.new;puts a.check
begin;a.nil?;rescue NoMethodError;puts 'private';end
"""+"\n";
    private const string dispatch="""
class Custom;def nil?;puts 'custom';super;end;end
a=Custom.new;puts a.nil?
class << a;def nil?;puts 'singleton';super;end;end
puts a.nil?
class Forward;def nil?;super;end;end
puts Forward.new.nil? {raise 'ignored'}
class NilClass;def nil?;puts 'nil super';super;end;end
puts nil.nil?
"""+"\n";
    private const string kernel="""
puts nil.nil?,Object.new.nil?
module Kernel;def nil?;puts 'kernel override';23;end;end
puts nil.nil?,Object.new.nil?,false.nil?,1.nil?
class NilClass;def nil?;super;end;end
puts nil.nil?
"""+"\n";
    private const string arguments="""
a=Object.new
puts a.nil? {raise 'ignored'},nil.nil? {raise 'ignored'}
puts a.nil? {break 42},nil.nil? {break 42}
puts a.nil?(**{}),nil.nil?(**{})
begin;a.nil?(1) {raise 'ignored'};rescue ArgumentError=>e;puts e.message;end
begin;nil.nil?(1,2) {raise 'ignored'};rescue ArgumentError=>e;puts e.message;end
begin;a.nil?(x:1);rescue ArgumentError=>e;puts e.message;end
begin;nil.nil?({});rescue ArgumentError=>e;puts e.message;end
def forward(a,**kw);a.nil?(**kw);end
puts forward(a),forward(nil)
begin;forward(nil,x:1);rescue ArgumentError=>e;puts e.message;end
"""+"\n";
    private const string effects="""
def argument;puts 'argument';1;end
begin;nil.nil?(argument) {puts 'block';raise 'block'};rescue ArgumentError=>e;puts e.message;end
class ForwardArg;def nil?(*args);super;end;end
begin;ForwardArg.new.nil?(argument) {raise 'ignored'};rescue ArgumentError=>e;puts e.message;end
class HiddenNil;private :nil?;def check;nil? {raise 'ignored'};end;end
puts HiddenNil.new.check
"""+"\n";
    private const string bypass="""
class Poison
def ==(o);raise 'equals';end
def equal?(o);raise 'identity';end
def eql?(o);raise 'eql';end
def hash;raise 'hash';end
def to_str;raise 'string';end
def to_int;raise 'integer';end
def to_hash;raise 'hash conversion';end
def to_ary;raise 'array';end
def !;raise 'truth';end
end
puts Poison.new.nil?
class NilClass
def ==(o);raise 'nil equals';end
def equal?(o);raise 'nil identity';end
end
puts nil.nil?
"""+"\n";
    private const string truth="""
class Liar;def nil?;raise 'predicate';end;end
a=Liar.new
if a;puts 'object truthy';end
unless a;raise 'object false';end
class NilClass;def nil?;raise 'nil predicate';end;end
class FalseClass;def nil?;raise 'false predicate';end;end
if nil;raise 'nil true';else;puts 'nil false';end
if false;raise 'false true';else;puts 'false false';end
puts [nil,false,a].compact.length,[nil,false,a].compact[0]
h={a:nil,b:false,c:a};puts h.compact.length,h.compact[:b]
puts h[:missing].equal?(nil),{}.default.equal?(nil)
puts (nil || 7),(false || 8),(a && 9)
"""+"\n";
}
