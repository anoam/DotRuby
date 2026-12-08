using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerAbsoluteValueTests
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

    [Theory]
    [InlineData(false, 1, "[false, true, true, true, false, false]")]
    [InlineData(true, 1, "[false, true, true, true, false, false]")]
    [InlineData(false, -1, "[false, false, false, true, true, true]")]
    [InlineData(true, -1, "[false, false, false, true, true, true]")]
    public void BoxedSmallIntegerPreservesPositiveReceiverAndPacksNegativeResult(bool json, int boxedValue,
        string expected)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, new BoxedIntegerOptimizer(boxedValue));
        using var script = runtime.PrepareBytecode("""
            value = 0
            a = value.abs
            b = value.magnitude
            puts [value.equal?(1), a.equal?(value), b.equal?(value), a.equal?(b), a.equal?(1), b.equal?(1)].inspect
            """, useJson: json);
        script.Execute();
        Assert.Equal(expected + "\n", output.ToString());
    }

    private sealed class BoxedIntegerOptimizer(int value) : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)
        {
            var statements = (ExecutionPlan.Statements)plan.Body;
            var assignment = (ExecutionPlan.LocalWrite)statements.Body[0];
            var boxed = assignment with { Value = new ExecutionPlan.IntegerLiteral(value) };
            return plan with { Body = statements with { Body = [boxed, .. statements.Body[1..]] } };
        }
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("01-values", """
            puts [0.abs, 0.magnitude, 1.abs, (-1).magnitude, (-17).abs, 17.magnitude].inspect
            edge = 2 ** 62
            [edge - 1, edge, edge + 1, 2 ** 80, 2 ** 1000].each do |positive|
              negative = -positive
              puts [positive.abs.equal?(positive), positive.magnitude.equal?(positive),
                    negative.abs == positive, negative.magnitude == positive,
                    negative.abs.equal?(negative.magnitude), negative < 0].inspect
            end
            """, """
            [0, 0, 1, 1, 17, 17]
            [true, true, true, true, true, true]
            [true, true, true, true, false, true]
            [true, true, true, true, false, true]
            [true, true, true, true, false, true]
            [true, true, true, true, false, true]
            """ + "\n"),
        ("02-dispatch", """
            values = [-3, -(2**62), -(2**80)]
            class Integer
              def <(other); raise "comparison called"; end
              def -@; raise "negation called"; end
            end
            def pair(x)
              [x.abs, x.magnitude]
            end
            puts values.map { |x| pair(x) }.inspect
            module Wrapper
              def magnitude; [:wrapper, super]; end
            end
            Integer.prepend(Wrapper)
            class Integer
              def abs; :replacement_abs; end
            end
            puts pair(values[0]).inspect
            class Integer
              def magnitude; :replacement_magnitude; end
            end
            puts pair(values[0]).inspect
            """, """
            [[3, 3], [4611686018427387904, 4611686018427387904], [1208925819614629174706176, 1208925819614629174706176]]
            [:replacement_abs, [:wrapper, 3]]
            [:replacement_abs, [:wrapper, :replacement_magnitude]]
            """ + "\n"),
        ("03-binding", """
            puts [(-17).abs(**{}) { raise "unused" }, (-17).magnitude { raise "unused" }].inspect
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
            def invoke(which)
              if which == :abs
                1.abs(1, 2) { :callee }
              else
                (2**80).magnitude(key: 1) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invoke(:abs) { :caller_abs }
            invoke(:magnitude) { :caller_magnitude }
            invoke(:magnitude)
            """, """
            [17, 17]
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller_abs
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            caller_magnitude
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            custom
            """ + "\n")
    ];
}
