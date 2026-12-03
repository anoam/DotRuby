using DotRuby.Interpreter;
using System.Runtime.ExceptionServices;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class LambdaTests
{
    private static string Execute(string source, bool json, bool optimizeRootLambdaExits)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output, optimizer: null, options: new RubyInterpreterOptions
        {
            OptimizeRootLambdaExits = optimizeRootLambdaExits
        });
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);
        script.Execute();
        return output.ToString();
    }

    private static (string Output, int LambdaExits) ExecuteAndCountLambdaExits(string source, bool json,
        bool optimizeRootLambdaExits)
    {
        var thread = Environment.CurrentManagedThreadId;
        var exits = 0;
        EventHandler<FirstChanceExceptionEventArgs> handler = (_, args) =>
        {
            if (Environment.CurrentManagedThreadId == thread &&
                args.Exception.GetType().FullName == "DotRuby.Interpreter.RubyInterpreter+LambdaExit")
                exits++;
        };
        AppDomain.CurrentDomain.FirstChanceException += handler;
        try
        {
            return (Execute(source, json, optimizeRootLambdaExits), exits);
        }
        finally
        {
            AppDomain.CurrentDomain.FirstChanceException -= handler;
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LambdaCapturesItsLexicalFrameAndCreatesAFreshCallFrame(bool json)
    {
        const string source = """
            value = 1
            increment = -> { value += 1 }
            puts increment.call, increment.call, value
            """;
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);

        script.Execute();

        Assert.Equal("2\n3\n3\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LambdaBindsRequiredParameters(bool json)
    {
        const string source = "puts ->(left, right) { left + right }.call(2, 3)";
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);

        script.Execute();

        Assert.Equal("5\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LambdaRequiresItsDeclaredNumberOfArguments(bool json)
    {
        var interpreter = new RubyInterpreter(TextWriter.Null);
        using var script = json
            ? interpreter.PrepareJson("->(value) { value }.call")
            : interpreter.Prepare("->(value) { value }.call");
        var error = Assert.Throws<RubyRaisedException>(() => script.Execute());

        Assert.Equal("ArgumentError", error.Error.Class.Name);
        Assert.Contains("given 0, expected 1", error.Error.Message);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LambdaLocalTransfersRunEnsureAndUseTheTransferValue(bool json)
    {
        const string source = """
            puts -> { begin break false || true ensure puts "ensure-break" end }.call
            puts -> { begin next false || true ensure puts "ensure-next" end }.call
            puts -> { begin return false || true ensure puts "ensure-return" end }.call
            puts -> { begin return 1 ensure return 2 end }.call
            """;
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);

        script.Execute();

        Assert.Equal("ensure-break\ntrue\nensure-next\ntrue\nensure-return\ntrue\n2\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LambdaKeepsNestedLoopAndBlockBreaksSeparateButReturnsThroughNestedBlocks(bool json)
    {
        const string source = """
            puts -> { loop { break :loop_value }; :after_loop }.call
            puts -> { [1].each { break :block_break }; :after_block }.call
            puts -> { begin [1].each { return :nested_return }; :after ensure puts "outer-ensure" end }.call
            """;
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);

        script.Execute();

        Assert.Equal("after_loop\nafter_block\nouter-ensure\nnested_return\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LambdaRedoRestartsItsOwnInvocation(bool json)
    {
        const string source = "i = 0; trace = []; puts -> { begin i += 1; redo if i == 1; i ensure trace << i end }.call; puts trace";
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);

        script.Execute();

        Assert.Equal("2\n1\n2\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NestedAndRecursiveLambdasUseTheirOwnBoundaries(bool json)
    {
        const string source = """
            outer = -> { inner = -> { [1].each { return :inner_return } }; puts inner.call; :outer_continues }
            puts outer.call
            recursive = nil
            recursive = ->(n) { return 0 if n == 0; recursive.call(n - 1) + 1 }
            puts recursive.call(3)
            """;
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);

        script.Execute();

        Assert.Equal("inner_return\nouter_continues\n3\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RootLambdaExitOptimizationMatchesTheBoundaryPath(bool json)
    {
        const string source = """
            puts -> { break :break_value }.call
            puts -> { next :next_value }.call
            puts -> { return :return_value }.call
            runs = 0
            puts -> { runs += 1; redo if runs == 1; runs }.call
            """;

        var baseline = Execute(source, json, optimizeRootLambdaExits: false);
        var optimized = Execute(source, json, optimizeRootLambdaExits: true);

        Assert.Equal("break_value\nnext_value\nreturn_value\n2\n", baseline);
        Assert.Equal(baseline, optimized);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RootLambdaExitOptimizationActuallyAvoidsDirectLambdaExitExceptions(bool json)
    {
        const string direct = """
            puts -> { return :value }.call
            i = 0
            puts -> { i += 1; redo if i == 1; i }.call
            """;
        var baseline = ExecuteAndCountLambdaExits(direct, json, optimizeRootLambdaExits: false);
        var optimized = ExecuteAndCountLambdaExits(direct, json, optimizeRootLambdaExits: true);

        Assert.Equal(baseline.Output, optimized.Output);
        Assert.True(baseline.LambdaExits >= 2);
        Assert.Equal(0, optimized.LambdaExits);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProtectedLambdaReturnRelaysThroughNestedEnsuresInTheSameInvocation(bool json)
    {
        const string source = """
            recursive = nil
            recursive = ->(n) do
              begin
                begin
                  return n
                ensure
                  puts "inner #{n}"
                end
                puts "unreachable"
              ensure
                puts "outer #{n}"
                puts recursive.call(n - 1) if n > 0
              end
              puts "unreachable"
            end
            puts recursive.call(2)
            """;

        var baseline = ExecuteAndCountLambdaExits(source, json, optimizeRootLambdaExits: false);
        var optimized = ExecuteAndCountLambdaExits(source, json, optimizeRootLambdaExits: true);

        Assert.Equal("inner 2\nouter 2\ninner 1\nouter 1\ninner 0\nouter 0\n0\n1\n2\n", baseline.Output);
        Assert.Equal(baseline.Output, optimized.Output);
        Assert.Equal(3, baseline.LambdaExits);
        Assert.Equal(0, optimized.LambdaExits);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProtectedLambdaReturnKeepsExceptionFallbacks(bool json)
    {
        const string source = """
            puts -> { begin [1].each { return :nested } ensure puts "block-ensure" end }.call
            puts -> { begin return :saved ensure return :override end }.call
            puts -> { begin return :body rescue puts "rescued" ensure puts "rescue-ensure" end }.call
            """;

        var baseline = Execute(source, json, optimizeRootLambdaExits: false);
        var optimized = ExecuteAndCountLambdaExits(source, json, optimizeRootLambdaExits: true);

        Assert.Equal("block-ensure\nnested\noverride\nrescue-ensure\nbody\n", baseline);
        Assert.Equal(baseline, optimized.Output);
        Assert.Equal(3, optimized.LambdaExits);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RootLambdaExitOptimizationDoesNotBypassProcCallDispatch(bool json)
    {
        const string source = """
            class Proc
              def call
                :overridden
              end
            end
            puts -> { return :unreachable }.call
            """;

        Assert.Equal(Execute(source, json, optimizeRootLambdaExits: false),
            Execute(source, json, optimizeRootLambdaExits: true));
        Assert.Equal("overridden\n", Execute(source, json, optimizeRootLambdaExits: true));
    }
}
