using Xunit;

namespace DotRuby.Interpreter.Tests;

internal static class NumericNativeCases
{
    internal static IEnumerable<object[]> Expand((string Name, string Source, string Expected)[] fixtures)
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var optimizeExits in new[] { false, true })
        foreach (var (name, source, expected) in fixtures)
            yield return [name, source, expected, json, optimize, optimizeExits];
    }

    internal static string Run(string source, bool json, bool optimize, bool optimizeExits,
        Action<RubyInterpreter>? configure = null)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        configure?.Invoke(runtime);
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        return output.ToString();
    }

    internal static RubyInterpreter WithFloatInput(ulong bits)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, new InjectFloatLiteral(bits));
        var input = Assert.IsType<RubyFloat>(runtime.Execute("Input = 1.0"));
        Assert.Equal(bits, BitConverter.DoubleToUInt64Bits(input.Value));
        return runtime;
    }

    private sealed class InjectFloatLiteral(ulong bits) : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;

        public ExecutionPlan Optimize(ExecutionPlan plan)
        {
            if (plan.Body is not ExecutionPlan.Statements { Body: [ExecutionPlan.ConstantWrite assignment] })
                return plan;

            var input = new ExecutionPlan.FloatLiteral(BitConverter.UInt64BitsToDouble(bits));
            return plan with { Body = assignment with { Value = input } };
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
