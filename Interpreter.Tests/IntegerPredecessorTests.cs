using System.Numerics;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerPredecessorTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var optimizeExits in new[] { false, true })
        foreach (var (name, source, expected) in Fixtures)
            yield return [name, source, expected, json, optimize, optimizeExits];
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    public static IEnumerable<object[]> RewrittenLiterals()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimizeExits in new[] { false, true })
        foreach (var (value, boxed) in new[]
        {
            (1L, true), (1L << 62, true), (-(1L << 62), true),
            (long.MinValue, false), (long.MaxValue, false)
        })
            yield return [value, boxed, json, optimizeExits];
    }

    [Theory]
    [MemberData(nameof(RewrittenLiterals))]
    public void RewrittenIntegerLiteralReturnsPackedPredecessor(long value, bool boxed, bool json, bool optimizeExits)
    {
        var expected = new BigInteger(value) - 1;
        var fitsFixnum = expected >= -(1L << 62) && expected < (1L << 62);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, new LiteralOptimizer(value, boxed),
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var code = runtime.PrepareBytecode($"""
            value = 0
            answer = value.pred
            puts answer, answer.equal?({expected})
            """, useJson: json);
        code.Execute();
        Assert.Equal($"{expected}\n{(fitsFixnum ? "true" : "false")}\n", output.ToString());
    }

    private sealed class LiteralOptimizer(long value, bool boxed) : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)
        {
            var statements = (ExecutionPlan.Statements)plan.Body;
            var assignment = (ExecutionPlan.LocalWrite)statements.Body[0];
            ExecutionPlan.Expression literal = boxed
                ? new ExecutionPlan.IntegerLiteral(value)
                : new ExecutionPlan.SmallIntegerLiteral(value);
            var rewritten = assignment with { Value = literal };
            return plan with { Body = statements with { Body = [rewritten, .. statements.Body[1..]] } };
        }
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("01-values", """
            edge = 2 ** 62
            puts [(-2).pred, (-1).pred, 0.pred, 1.pred, 2.pred].inspect
            puts [(edge - 1).pred, edge.pred, (edge + 1).pred,
                  (-edge + 1).pred, (-edge).pred, (-edge - 1).pred].inspect
            puts [edge.pred.equal?(edge - 1), (-edge).pred.equal?((-edge).pred)].inspect
            [63, 64, 128, 1000].each do |width|
              power = 2 ** width
              puts [power.pred == power - 1, (-power).pred == -power - 1,
                    power.pred.succ == power, (-power).pred.succ == -power].inspect
            end
            """, """
            [-3, -2, -1, 0, 1]
            [4611686018427387902, 4611686018427387903, 4611686018427387904, -4611686018427387904, -4611686018427387905, -4611686018427387906]
            [true, false]
            [true, true, true, true]
            [true, true, true, true]
            [true, true, true, true]
            [true, true, true, true]
            """ + "\n"),
        ("02-dispatch", """
            values = [1, -(2**62), 2**62, -(2**100)]
            class Integer
              def -(other); raise "unexpected subtraction"; end
            end
            def previous(value)
              value.pred { raise "unexpected yield" }
            end
            puts values.map { |value| previous(value) }.inspect
            module Previous
              def pred; [:wrapper, super]; end
            end
            Integer.prepend(Previous)
            puts previous(values[1]).inspect
            class Integer
              def pred; :replacement; end
            end
            puts previous(values[2]).inspect
            puts 1.succ
            """, """
            [0, -4611686018427387905, 4611686018427387903, -1267650600228229401496703205377]
            [:wrapper, -4611686018427387905]
            [:wrapper, :replacement]
            2
            """ + "\n"),
        ("03-binding", """
            puts 2.pred(**{}) { raise "unexpected yield" }
            begin
              2.pred(:extra)
            rescue ArgumentError => error
              puts error.class, error.message, error.message.encoding.name
            end
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("custom")
              end
            end
            def exercise(kind)
              if kind == :direct
                0.pred(1, 2) { :callee }
              elsif kind == :keywords
                (2**80).pred(key: 1) { :callee_keywords }
              elsif kind == :positional_hash
                1.pred({})
              elsif kind == :inject
                [1, 2].inject(:pred)
              end
            rescue ArgumentError => error
              puts error.message
            end
            exercise(:direct) { :caller }
            exercise(:direct)
            exercise(:keywords) { :caller_keywords }
            exercise(:positional_hash) { :caller_hash }
            exercise(:inject) { :caller_inject }
            """, """
            1
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            custom
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            callee_keywords
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            custom
            """ + "\n")
    ];
}
