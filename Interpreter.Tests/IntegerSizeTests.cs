using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerSizeTests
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
    [InlineData(false)]
    [InlineData(true)]
    public void SmallValueFromIntegerLiteralUsesFixnumSize(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, new BoxedSmallIntegerOptimizer());
        using var code = runtime.PrepareBytecode("1.size", useJson: json);
        Assert.Equal(8, Assert.IsType<RubyInteger>(code.Execute()).Value);
    }

    private sealed class BoxedSmallIntegerOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan with
        {
            Body = new ExecutionPlan.Call(0, "size", false, false, false, new ExecutionPlan.IntegerLiteral(1), [], null)
        };
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("01-boundaries", """
            puts [0.size, 1.size, (-1).size, 255.size, (-256).size].inspect
            [61, 62, 63, 64, 71, 72, 79, 80, 95, 96, 1000].each do |width|
              power = 2 ** width
              values = [power - 1, power, power + 1, -power + 1, -power, -power - 1]
              puts values.map { |value| value.size }.inspect
            end
            """, """
            [8, 8, 8, 8, 8]
            [8, 8, 8, 8, 8, 8]
            [8, 8, 8, 8, 8, 8]
            [8, 8, 8, 8, 8, 8]
            [8, 9, 9, 8, 9, 9]
            [9, 9, 9, 9, 9, 9]
            [9, 10, 10, 9, 10, 10]
            [10, 10, 10, 10, 10, 10]
            [10, 11, 11, 10, 11, 11]
            [12, 12, 12, 12, 12, 12]
            [12, 13, 13, 12, 13, 13]
            [125, 126, 126, 125, 126, 126]
            """ + "\n"),
        ("02-dispatch", """
            values = [0, -7, 2**80 - 1, -(2**80)]
            class Integer
              def abs; raise "abs called"; end
              def bit_length; raise "bit_length called"; end
              def -@; raise "negation called"; end
              def <(other); raise "comparison called"; end
            end
            def measure(value)
              value.size { raise "block called" }
            end
            puts values.map { |value| measure(value) }.inspect
            module Measure
              def size
                [:wrapper, super]
              end
            end
            Integer.prepend(Measure)
            puts measure(values[3]).inspect
            class Integer
              def size; :replacement; end
            end
            puts measure(values[0]).inspect
            """, """
            [8, 8, 10, 11]
            [:wrapper, 11]
            [:wrapper, :replacement]
            """ + "\n"),
        ("03-binding", """
            begin
              1.size(:extra)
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
            def check_size(kind)
              case kind
              when :direct
                (2**80).size(1, 2) { :callee }
              when :nested
                [1].each { |n| n.size(key: 1) { :callee } }
              when :inject
                [1, 2].inject(:size)
              end
            rescue ArgumentError => error
              puts error.message
            end
            def outer
              check_size(:direct) { :inner }
              check_size(:direct)
              check_size(:nested) { :lexical }
              check_size(:inject) { :hidden }
              0.size(1) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            outer { :restored }
            puts((-1).size(**{}) { raise "block called" })
            """, """
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            inner
            custom
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            no block
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            lexical
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            restored
            custom
            8
            """ + "\n")
    ];
}
