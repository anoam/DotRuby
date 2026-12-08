using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerZeroTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BoxedZeroFromOptimizerIsZero(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, new BoxedZeroOptimizer());
        using var code = runtime.PrepareBytecode("0.zero?", useJson: json);
        Assert.Equal("TrueClass", code.Execute().Class.Name);
    }

    private sealed class BoxedZeroOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan with
        {
            Body = new ExecutionPlan.Call(0, "zero?", false, false, false, new ExecutionPlan.IntegerLiteral(0), [], null)
        };
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("values", """
            edge = 2 ** 62
            huge = 2 ** 160
            values = [0, 1, -1, edge - 1, edge, -edge, -edge - 1, huge, -huge, huge - huge]
            class Integer
              def ==(other)
                raise "Integer#== was called"
              end
            end
            begin
              values[0] == values[1]
            rescue RuntimeError => error
              puts error.message
            end
            puts values.map { |value| value.zero? { raise "unexpected yield" } }.inspect
            """, """
            Integer#== was called
            [true, false, false, false, false, false, false, false, false, true]
            """ + "\n"),
        ("lookup", """
            class Numeric
              def zero?; :ancestor; end
            end
            class ZeroProbe < Numeric; end
            def check(value)
              value.zero?
            end
            puts [check(ZeroProbe.new), check(0), check(2 ** 100)].inspect
            module ZeroWrapper
              def zero?; [:wrapper, super]; end
            end
            Integer.prepend(ZeroWrapper)
            puts check(0).inspect
            class Integer
              def zero?; :replacement; end
            end
            puts check(0).inspect
            """, """
            [:ancestor, true, false]
            [:wrapper, true]
            [:wrapper, :replacement]
            """ + "\n"),
        ("binding", """
            puts 0.zero?(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("observed")
              end
            end
            def invalid(value, mixed)
              if mixed
                value.zero?(1, key: 2) { :callee }
              else
                value.zero?(key: 2) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(0, true) { :caller }
            invalid(-(2 ** 100), false)
            """, """
            true
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            absent
            observed
            """ + "\n")
    ];
}
