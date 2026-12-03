using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericCoercionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void IntegerDivisionUsesPrivateCoerceAndPrivateReturnedOperator(bool json)
    {
        const string source = """
            class Quotient
              private def /(number)
                number + 100
              end
            end
            rhs = Object.new
            class << rhs
              private def coerce(number)
                @received = number
                [Quotient.new, number]
              end
              def received; @received; end
            end
            puts 6 / rhs, rhs.received
            begin
              rhs.coerce(6)
            rescue NoMethodError => error
              puts error.class
            end
            begin
              Quotient.new / 6
            rescue NoMethodError => error
              puts error.class
            end
            """;

        Assert.Equal("106\n6\nNoMethodError\nNoMethodError\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FloatDivisionUsesPrivateCoerceAndPrivateReturnedOperator(bool json)
    {
        const string source = """
            class Quotient
              private def /(number)
                number
              end
            end
            rhs = Object.new
            class << rhs
              private def coerce(number)
                @received = number
                [Quotient.new, number]
              end
              def received; @received; end
            end
            puts 6.5 / rhs, rhs.received
            begin
              rhs.coerce(6.5)
            rescue NoMethodError => error
              puts error.class
            end
            """;

        Assert.Equal("6.5\n6.5\nNoMethodError\n", Run(source, json));
    }

    [Theory]
    [InlineData(false, "7", "Integer")]
    [InlineData(true, "7", "Integer")]
    [InlineData(false, "7.5", "Float")]
    [InlineData(true, "7.5", "Float")]
    public void CoerceRequiresExactlyTwoArrayEntriesAndPropagatesFailures(bool json, string left, string type)
    {
        var source = $"""
            class InvalidCoerce
              def initialize(result); @result = result; end
              def coerce(number); @result; end
            end
            [[], [1], [1, 2, 3], nil, "invalid"].each do |result|
              begin
                {left} / InvalidCoerce.new(result)
              rescue TypeError => error
                puts error.message
              end
            end
            begin
              {left} / Object.new
            rescue TypeError => error
              puts error.message
            end
            raising = Object.new
            class << raising
              def coerce(number)
                raise ZeroDivisionError, "user exception"
              end
            end
            begin
              {left} / raising
            rescue ZeroDivisionError => error
              puts error.message
            end
            """;

        Assert.Equal("coerce must return [x, y]\ncoerce must return [x, y]\ncoerce must return [x, y]\n" +
            $"coerce must return [x, y]\ncoerce must return [x, y]\nObject can't be coerced into {type}\nuser exception\n",
            Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FiniteRepeatedCoercePairIsNotRejectedAsRecursive(bool json)
    {
        const string source = """
            class RetryCoerce
              def initialize; @calls = 0; end
              def coerce(left)
                @calls += 1
                if @calls == 1
                  [left, self]
                else
                  [left, 2]
                end
              end
              def calls; @calls; end
            end
            integer = RetryCoerce.new
            floating = RetryCoerce.new
            puts 6 / integer, integer.calls, 6.5 / floating, floating.calls
            """;

        Assert.Equal("3\n2\n3.25\n2\n", Run(source, json));
    }

    private static string Run(string source, bool json)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);
        script.Execute();
        return output.ToString();
    }
}
