using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerDivisionTests
{
    [Fact]
    public void DivisionRoundsDownAndRemainderUsesDivisorsSign()
    {
        var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        interpreter.Execute("""
            puts -7 / 3, -7 % 3, 7 / -3, 7 % -3
            puts -6 / 3, -6 % 3, -7 / -3, -7 % -3
            puts 9223372036854775809 / -2, 9223372036854775809 % -2
            """);

        Assert.Equal("-3\n2\n-3\n-2\n-2\n0\n2\n-1\n-4611686018427387905\n-1\n", output.ToString());
    }

    [Theory]
    [InlineData("1 / 0", "ZeroDivisionError", "divided by 0")]
    [InlineData("1 % 0", "ZeroDivisionError", "divided by 0")]
    [InlineData("1 / \"2\"", "TypeError", "String can't be coerced into Integer")]
    [InlineData("1./(2, 3)", "ArgumentError", "wrong number of arguments (given 2, expected 1)")]
    public void InvalidOperandsRaiseRubyExceptions(string expression, string type, string message)
    {
        var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);

        interpreter.Execute($"""
            begin
              {expression}
            rescue {type} => error
              puts error.message
            end
            """);

        Assert.Equal(message + "\n", output.ToString());
    }
}
