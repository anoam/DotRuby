using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerPowerTests
{
    [Theory]
    [InlineData("0 ** 0", "1")]
    [InlineData("2 ** 3 ** 2", "512")]
    [InlineData("-2 ** 4", "-16")]
    [InlineData("(-2) ** 4", "16")]
    [InlineData("2 ** 62", "4611686018427387904")]
    [InlineData("(-2) ** 63", "-9223372036854775808")]
    [InlineData("(-1) ** 9223372036854775809", "-1")]
    public void IntegerPowerIsExact(string expression, string expected)
    {
        using var output = new StringWriter();
        new RubyInterpreter(output).Execute($"puts({expression})");

        Assert.Equal(expected + "\n", output.ToString());
    }

    [Theory]
    [InlineData("(-123456789123456789123456789).pow(18446744073709551617, -987654321987654321987654321)",
        "-311130720311130720311130720")]
    [InlineData("(-123456789123456789123456789).pow(18446744073709551617, 987654321987654321987654321)",
        "676523601676523601676523601")]
    [InlineData("2.pow(0, -5)", "-4")]
    [InlineData("2.pow(0, -1)", "0")]
    [InlineData("(-2).pow(3, -4)", "0")]
    public void ModularPowerUsesTheSignOfTheModulus(string expression, string expected)
    {
        using var output = new StringWriter();
        new RubyInterpreter(output).Execute($"puts({expression})");

        Assert.Equal(expected + "\n", output.ToString());
    }
}
