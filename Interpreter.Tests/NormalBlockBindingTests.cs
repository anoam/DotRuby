using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class NormalBlockBindingTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["binding-callers", """
class V;def to_ary;puts 'binding';[11,12];end;private :to_ary;end;v=V.new
[v].each{|a,b|puts a,b};puts [v].map{|a,b|a+b};class E;include Enumerable;def each;yield $v;end;end;$v=v;puts E.new.map{|a,b|a+b};puts E.new.find{|a,b|puts a,b;true}.equal?(v);puts E.new.select{|a,b|puts a,b;true}[0].equal?(v)
class E;def each;yield $v,13;end;end;puts E.new.map{|a,b|puts a.equal?($v),b;true};E.new.select{|a,b|puts a.equal?($v),b;true};[v].each{puts 'zero'};[v].each{|x|puts x.equal?(v)};p=->(x){puts x.equal?(v)};p.call(v)
""", "6ca38543ccafac837f38b69455783e8425390017f13d8ea7fefe1a1f1a8f0ab2", json, optimize, exits];
    }
    [Theory][MemberData(nameof(Cases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
