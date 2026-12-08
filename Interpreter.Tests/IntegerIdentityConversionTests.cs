using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerIdentityConversionTests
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
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReturnsExactHostSuppliedBoxedInteger(bool json, bool optimizeExits)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, new BoxedIntegerOptimizer(),
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var seed = runtime.PrepareBytecode("$boxed = 1", useJson: json);
        var boxed = Assert.IsType<RubyInteger>(seed.Execute());
        using var explicitConversion = runtime.PrepareBytecode("$boxed.to_i", useJson: json);
        using var implicitConversion = runtime.PrepareBytecode("$boxed.to_int", useJson: json);
        Assert.Same(boxed, explicitConversion.Execute());
        Assert.Same(boxed, implicitConversion.Execute());
    }

    private sealed class BoxedIntegerOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) =>
            plan.Body is ExecutionPlan.Statements { Body: [ExecutionPlan.GlobalWrite assignment] }
                ? plan with { Body = assignment with { Value = new ExecutionPlan.IntegerLiteral(1) } }
                : plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("01-identity", """
            edge = 2 ** 62
            huge = 2 ** 1000
            values = [0, -1, 1, -edge - 1, -edge, -edge + 1, edge - 1, edge, edge + 1, -huge, huge]
            puts values.map { |x| x.to_i.equal?(x) && x.to_int.equal?(x) }.inspect
            puts [huge.to_i.equal?(huge.to_int), huge.to_i.equal?(2 ** 1000)].inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true, true]
            [true, false]
            """ + "\n"),
        ("02-dispatch", """
            def convert(x)
              [x.to_i, x.to_int]
            end
            puts convert(7).inspect
            class Integer
              def to_int; :implicit; end
            end
            puts convert(7).inspect
            module Conversions
              def to_i; [:explicit_wrapper, super]; end
              def to_int; [:implicit_wrapper, super]; end
            end
            Integer.prepend(Conversions)
            puts convert(7).inspect
            class Integer
              def to_i; :explicit; end
            end
            puts convert(7).inspect
            """, """
            [7, 7]
            [7, :implicit]
            [[:explicit_wrapper, 7], [:implicit_wrapper, :implicit]]
            [[:explicit_wrapper, :explicit], [:implicit_wrapper, :implicit]]
            """ + "\n"),
        ("03-binding", """
            puts [5.to_i(**{}) { raise "unused" }, (-5).to_int { raise "unused" }].inspect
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
            def convert(name)
              if name == :to_i
                1.to_i(1, 2) { :callee }
              else
                (2**80).to_int(key: 1) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            convert(:to_i) { :explicit_caller }
            convert(:to_int) { :implicit_caller }
            convert(:to_i)
            """, """
            [5, -5]
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            explicit_caller
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            implicit_caller
            custom
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            no block
            custom
            """ + "\n"),
        ("04-consumers", """
            class Index
              def to_i; raise "wrong conversion"; end
              def to_int
                puts "index.to_int"
                1
              end
            end
            class Integer
              def to_i; :explicit; end
            end
            puts [2.to_i, 2.to_int].inspect
            class Integer
              def to_int; :implicit; end
            end
            puts [2.to_i, 2.to_int].inspect
            puts "abc".getbyte(1), "abc".getbyte(Index.new)
            puts (10..14).first(Index.new).inspect
            """, """
            [:explicit, 2]
            [:explicit, :implicit]
            index.to_int
            98
            98
            index.to_int
            index.to_int
            [10]
            """ + "\n")
    ];
}
