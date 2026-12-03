using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ProcCaseEqualityTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var exits in new[] { false, true })
        {
            yield return ["proc_basic", proc_basic, "1d6e8ba479ba809ee3f614ceb2256b6e606f7132c7552461dae7fbd5863057e2", json, optimize, exits];
            yield return ["proc_call_independence", proc_call_independence, "19a12813a2b53c8d37c5554fea88924fba3ddaa17a8b7d205379d21749ea8d54", json, optimize, exits];
            yield return ["proc_controls", proc_controls, "3bc6e465a5723b047568571a109d60d3c02950fbcb3b8a8ddea10157c14f9481", json, optimize, exits];
            yield return ["proc_dispatch", proc_dispatch, "e56c7cf8a7a80e022439f3734a8227f66f50f05b7437e521c3d1e9d35a56fcba", json, optimize, exits];
            yield return ["proc_block", proc_block, "4cdf14f9b48c9c5f93ffeb25a68696795acf5c0eee136842458cbab3529d46da", json, optimize, exits];
        }
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        using var prepared = runtime.PrepareBytecode(source, useJson: json);
        prepared.Execute();
        Assert.True(expected == Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString())))
            .ToLowerInvariant(), name + " output differs from native");
    }

    [Fact]
    public void ProcOwnsPublicCaseEqualityWithOriginalCallImplementation()
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var proc = typeof(RubyInterpreter).GetField("procClass", flags)!.GetValue(runtime)!;
        var own = typeof(RubyModule).GetMethod("FindOwnMethod", flags)!;
        var call = own.Invoke(proc, ["call"]);
        var equality = own.Invoke(proc, ["==="]);
        Assert.NotNull(call);
        Assert.NotNull(equality);
        Assert.False((bool)equality.GetType().GetProperty("IsPrivate")!.GetValue(equality)!);
        Assert.True((bool)call.GetType().GetMethod("HasSameImplementation", flags)!.Invoke(call, [equality])!);
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
    private const string proc_basic = """
p=->(v){puts v;v>1};puts p===2,p===1,[1,2].any?(p),[2,3].all?(p),[2,1].all?(p)
puts (->(v){0})===3,(->(v){nil})===3,(->(v){false})===3
q=->(a,b){a+b};puts q.===(2,3)
begin;p.===;rescue ArgumentError=>e;puts e.message;end
begin;p.===(1,2);rescue ArgumentError=>e;puts e.message;end
puts [].all?(q),[].any?(q)
begin;[1].all?(q);rescue ArgumentError=>e;puts e.message;end
begin;[1].any?(q);rescue ArgumentError=>e;puts e.message;end

""";
    private const string proc_call_independence = """
p=->(v){puts 'body';v>1}
class Proc;def call(v);raise 'wrong-call';end;private :call;end
puts p===2,[2,3].all?(p),[1,2].any?(p)
class << p;def call(v);raise 'wrong-singleton';end;end
puts p===2,[2].all?(p),[2].any?(p)
class Proc;private :===;end
begin;puts p===2;rescue NoMethodError;puts 'private-direct';end
puts [2].all?(p),[2].any?(p)

""";
    private const string proc_controls = """
p=->(v){begin;return v>1;ensure;puts 'return-ensure';end};puts [2,3].all?(p),[1,2].any?(p)
p=->(v){begin;break v>1;ensure;puts 'break-ensure';end};puts [2,3].all?(p),[1,2].any?(p)
p=->(v){next v>1};puts [2,1].all?(p),[1,2].any?(p)
i=0;p=->(v){i=i+1;redo if i==1;puts v;true};puts [2,3].all?(p),i
$a=[1,2];p=->(v){$a.clear;false};puts $a.all?(p),$a.length
$a=[1,2];p=->(v){$a.clear;true};puts $a.all?(p),$a.length
p=->(v){raise 'proc-error'};begin;[1].all?(p);rescue RuntimeError=>e;puts e.message;end
puts [2].all?(->(v){v>1})

""";
    private const string proc_dispatch = """
module ProcPrefix;def ===(v);puts 'prefix';super;end;end
class Proc;prepend ProcPrefix;end
p=->(v){puts 'body';v>1};puts p===2,[2,3].all?(p),[1,2].any?(p)
class << p;def ===(v);puts 'singleton';false;end;private :===;end
puts [2].all?(p),[2].any?(p)

""";
    private const string proc_block = """
h=Hash.new{|hash,key|puts key;key};p=h.default_proc;puts p.===(h,3)
class << p;def call(hash,key);raise 'wrong-block-call';end;end
puts p.===(h,4)

""";
}
