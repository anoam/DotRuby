using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ImaginaryLiteralTests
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
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReusesOnlyTheCompiledOccurrence(bool json, bool sharePlanNode)
    {
        const string source = "pair = [-1.2_5ri, -1.2_5ri]; raise 'shared compiled occurrences' if pair[0].equal?(pair[1]); pair[0]";
        var runtime = new RubyInterpreter(TextWriter.Null, sharePlanNode ? new ShareLiteralNode() : null);
        using var first = runtime.PrepareBytecode(source, useJson: json);
        using var second = runtime.PrepareBytecode(source, useJson: json);

        var value = first.Execute();
        Assert.Same(value, first.Execute());
        Assert.NotSame(value, second.Execute());
    }

    private sealed class ShareLiteralNode : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;

        public ExecutionPlan Optimize(ExecutionPlan plan)
        {
            var statements = Assert.IsType<ExecutionPlan.Statements>(plan.Body);
            var assignment = Assert.IsType<ExecutionPlan.LocalWrite>(statements.Body[0]);
            var pair = Assert.IsType<ExecutionPlan.ArrayExpression>(assignment.Value);
            var shared = pair.Elements[0];
            var body = statements.Body.ToArray();
            body[0] = assignment with { Value = pair with { Elements = [shared, shared] } };
            return plan with { Body = statements with { Body = body } };
        }
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("components", """
            puts :components
            values = [2i, -2i, 2.5i, -0.0i, (1.25ri), (-1.25ri),
                      9_223_372_036_854_775_809i, -0x1_0000_0000_0000_0001i, 0b1010_1100i,
                      0x100000000000000000000000001ri, 123456789012345678901234567890.0625ri,
                      -0_0i, 2.5_0e+20i]
            values.each do |z|
              puts [z.class, z.real, z.real.class, z.imag, z.imaginary.class, z.frozen?, z.real?].inspect
            end
            puts (1.0 / values[3].imag).inspect
            puts "π=#{(-1_000.0_25ri).imag}"
            """, """
            components
            [Complex, 0, Integer, 2, Integer, true, false]
            [Complex, 0, Integer, -2, Integer, true, false]
            [Complex, 0, Integer, 2.5, Float, true, false]
            [Complex, 0, Integer, -0.0, Float, true, false]
            [Complex, 0, Integer, (5/4), Rational, true, false]
            [Complex, 0, Integer, (-5/4), Rational, true, false]
            [Complex, 0, Integer, 9223372036854775809, Integer, true, false]
            [Complex, 0, Integer, -18446744073709551617, Integer, true, false]
            [Complex, 0, Integer, 172, Integer, true, false]
            [Complex, 0, Integer, (20282409603651670423947251286017/1), Rational, true, false]
            [Complex, 0, Integer, (1975308624197530862419753086241/16), Rational, true, false]
            [Complex, 0, Integer, 0, Integer, true, false]
            [Complex, 0, Integer, 2.5e+20, Float, true, false]
            -Infinity
            π=-40001/40
            """ + "\n"),
        ("dispatch", """
            class Complex
              def -@
                [:unary, imag]
              end
              class << self
                def rect(*args)
                  raise "unexpected Complex.rect"
                end
                def rectangular(*args)
                  raise "unexpected Complex.rectangular"
                end
              end
            end
            module Kernel
              def Complex(*args)
                raise "unexpected Kernel#Complex"
              end
              def Rational(*args)
                raise "unexpected Kernel#Rational"
              end
              class << self
                def Complex(*args)
                  raise "unexpected Kernel.Complex"
                end
              end
            end
            class Numeric
              def i
                raise "unexpected Numeric#i"
              end
              def to_r
                raise "unexpected Numeric#to_r"
              end
            end
            module Shadow
              Complex = Object
              class << self
                def value
                  -1.25ri
                end
              end
            end
            puts :dispatch
            puts [Shadow.value.class.equal?(Complex), Shadow.value.imag, (-2i).imag,
                  (1.0 / (-0.0i).imag), (- 2i), -(2i)].inspect
            """, """
            dispatch
            [true, (-5/4), -2, -Infinity, [:unary, 2], [:unary, 2]]
            """ + "\n"),
        ("site-identity", """
            def compiled_values
              [42i, 2.5i, -1.2_5ri, 9_223_372_036_854_775_809i]
            end
            puts :sites
            first = compiled_values
            second = compiled_values
            puts first.equal?(second)
            puts [first[0].equal?(second[0]), first[1].equal?(second[1]),
                  first[2].equal?(second[2]), first[2].imag.equal?(second[2].imag),
                  first[3].equal?(second[3]), first[3].imag.equal?(second[3].imag)].inspect
            ordinary = 42i
            puts [ordinary.equal?(first[0]), (42i).equal?(42i), (-1.2_5ri).equal?(first[2]),
                  ordinary.freeze.equal?(ordinary), defined?((-2.5i))].inspect
            """, """
            sites
            false
            [true, true, true, true, true, true]
            [false, false, false, true, "expression"]
            """ + "\n")
    ];
}
