using System.Numerics;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Literals_and_division_preserve_ieee_results(bool json)
    {
        const string source = """
            puts 7 / 2
            puts 7 / 2.0
            puts 1 / -0.0
            puts 0 / 0.0
            puts 5e-324
            puts 5e-324 / 2.0
            puts 1 / 5e-324
            puts 1e1000
            puts 1.0e20
            puts 1.0e-20
            puts -1124309963951403.9
            """;

        Assert.Equal("3\n3.5\n-Infinity\nNaN\n5.0e-324\n0.0\nInfinity\nInfinity\n1.0e+20\n1.0e-20\n-1124309963951403.9\n",
            Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Big_integer_conversion_rounds_to_nearest_even(bool json)
    {
        const string source = """
            puts 9007199254740993 / 1.0
            puts 9007199254740995 / 1.0
            puts 4611686018427388416 / 1.0
            puts 4611686018427388417 / 1.0
            puts -4611686018427388417 / 1.0
            """;

        Assert.Equal("9.007199254740992e+15\n9.007199254740996e+15\n4.611686018427388e+18\n4.611686018427389e+18\n-4.611686018427389e+18\n",
            Run(source, json));
    }

    [Fact]
    public void Integer_to_double_helper_has_expected_bits()
    {
        Assert.Equal(0x4340000000000000L, BitConverter.DoubleToInt64Bits(RubyFloat.FromInteger(BigInteger.One << 53)));
        Assert.Equal(0x4340000000000000L, BitConverter.DoubleToInt64Bits(RubyFloat.FromInteger((BigInteger.One << 53) + 1)));
        Assert.Equal(0x4340000000000002L, BitConverter.DoubleToInt64Bits(RubyFloat.FromInteger((BigInteger.One << 53) + 3)));
        Assert.Equal(unchecked((long)0xc340000000000002), BitConverter.DoubleToInt64Bits(RubyFloat.FromInteger(-((BigInteger.One << 53) + 3))));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Float_division_accepts_integer_and_float_operands(bool json)
    {
        Assert.Equal("3.5\n3.5\n-0.0\n", Run("puts 7.0 / 2, 7.0 / 2.0, -0.0", json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Numeric_equality_is_symmetric_for_integer_and_float(bool json)
    {
        Assert.Equal("true\ntrue\nfalse\n", Run("puts 1 == 1.0, 1.0 == 1, 9007199254740993 == 9007199254740992.0", json));
    }

    private static string Run(string source, bool json)
    {
        var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);
        script.Execute();
        return output.ToString();
    }
}
