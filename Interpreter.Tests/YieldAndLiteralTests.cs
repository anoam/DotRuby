using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class YieldAndLiteralTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void YieldPassesArgumentsAndBreakRunsEnsure(bool json)
    {
        AssertOutput("""
            def run
              yield [1, 2]
              yield 3, 4
            ensure
              puts 5
            end
            puts(run { |a, b| puts a, b; break 6 if a == 3 })
            """, "1\n2\n3\n4\n5\n6\n", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HashSplatConvertsInOrderAndAssignmentsShortCircuit(bool json)
    {
        AssertOutput("""
            class Source
              def to_hash
                puts 1
                {x: 2}
              end
            end
            def later
              puts 3
              4
            end
            h = {**Source.new, x: later}
            @a ||= h[:x]
            @a ||= missing
            a &&= missing
            a ||= @a
            a &&= 5
            puts a, @a
            """, "1\n3\n5\n4\n", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RangesDistinguishOpenAndExclusiveBounds(bool json)
    {
        AssertOutput("""
            puts(case 3; when 1...3; 0; when 1..3; 1; end)
            puts((..3).cover?(3), (...3).cover?(3))
            puts((3..).cover?(3), (3..).cover?(2))
            puts(("a".."c").cover?("b"), (1..2).cover?("2"))
            puts((0...2).exclude_end?, (0..2).end)
            """, "1\ntrue\nfalse\ntrue\nfalse\ntrue\nfalse\ntrue\n2\n", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PositionalDefaultsAndRestForwardThroughSuper(bool json)
    {
        AssertOutput("""
            class Parent
              def take(*args); puts args; end
            end
            class Child < Parent
              def take(x, y = x + 1, *middle, z)
                y += 1
                super
              end
            end
            Child.new.take(1, 8)
            Child.new.take(2, 3, 4, 5, 6)
            class Anonymous < Parent
              def take(x = 1, *, z); super; end
            end
            Anonymous.new.take(7, 8, 9)
            """, "1\n3\n8\n2\n4\n4\n5\n6\n7\n8\n9\n", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ArraySplatCoercesBeforeEvaluatingLaterElements(bool json)
    {
        AssertOutput("""
            class Source
              def to_a
                puts 1
                [2, 3]
              end
            end
            def later
              puts 4
              5
            end
            puts [0, *Source.new, *nil, *6, later]
            """, "1\n4\n0\n2\n3\n6\n5\n", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PositionalSplatsWorkInCallsYieldSuperAndReturn(bool json)
    {
        AssertOutput("""
            class Base
              def collect(*values); values; end
            end
            class Child < Base
              def collect(first, *rest)
                yield first, *rest
                super(*rest, first)
              end
            end
            def pack(values); return *values; end
            puts(Child.new.collect(*[1, 2], 3) { |a, b, c| puts a, b, c })
            matched = (pack([4]) in [4])
            puts matched
            """,
            "1\n2\n3\n2\n3\n1\ntrue\n", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GlobalAssignmentAndInterpolatedSymbolsShareRuntimeState(bool json)
    {
        AssertOutput("""
            puts defined?($counter)
            def increment
              $counter ||= 0
              $counter += 1
              :"key#{$counter}"
            end
            puts increment, increment
            $counter &&= nil
            puts defined?($counter), $counter
            """, "\nkey1\nkey2\nglobal-variable\n\n", json);
    }

    private static void AssertOutput(string source, string expected, bool json)
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, output.ToString());
    }
}
