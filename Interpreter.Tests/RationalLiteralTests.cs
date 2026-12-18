using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalLiteralTests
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
    public void ReusesOnlyThePreparedLiteralSite(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        using var first = runtime.PrepareBytecode("1.2_5r", useJson: json);
        using var second = runtime.PrepareBytecode("1.2_5r", useJson: json);
        var value = first.Execute();
        Assert.Same(value, first.Execute());
        Assert.NotSame(value, second.Execute());
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("identity", """
            def Rational(*args)
              raise "unexpected Rational"
            end
            class Integer
              def to_r
                raise "unexpected to_r"
              end
            end
            def fraction
              1.2_5r
            end
            x = fraction
            puts [x.class, x.frozen?, x.numerator, x.denominator].inspect
            puts x.equal?(fraction), x.equal?(1.2_5r), defined?(2r)
            class Rational
              def +(other)
                other.numerator
              end
            end
            puts x + 7r
            """, """
            [Rational, true, 5, 4]
            true
            false
            expression
            7
            """ + "\n"),
        ("literals", """
            puts [0r, +0d31r, -0xffr, 0b1010_1100r, 0o37r, 0755r].inspect
            puts [1_000.0_25r, -1.2_5r, +0.000_1r, 0.0_0r, 1.20_00r].inspect
            puts [0x100000000000000000000000001r, 123456789012345678901234567890.0625r].inspect
            puts "π=#{-0.1234567890_12345678901234567890r}"
            puts (1 / 3r).inspect
            """, """
            [(0/1), (31/1), (-255/1), (172/1), (31/1), (493/1)]
            [(40001/40), (-5/4), (1/10000), (0/1), (6/5)]
            [(20282409603651670423947251286017/1), (1975308624197530862419753086241/16)]
            π=-12345678901234567890123456789/100000000000000000000000000000
            (1/3)
            """ + "\n")
    ];
}
