using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class BranchingTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LogicalOperatorsShortCircuitAndReturnAnOperand(bool json)
    {
        AssertOutput("""
            a = nil || 3
            b = false && missing
            c = 0 && 4
            d = 5 || missing
            e = false or 6
            f = true and 7
            puts a, b, c, d, e, f
            puts((true and 8))
            puts((false or 9))
            """, "3\nfalse\n4\n5\nfalse\ntrue\n8\n9\n", json);
    }

    [Theory]
    [InlineData("&&")]
    [InlineData("||")]
    public void LogicalOperatorsCannotBeDefinedAsMethods(string name)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var error = Assert.Throws<RubyRaisedException>(() => runtime.Prepare($"def {name}(other); other; end"));
        Assert.Equal("SyntaxError", error.Error.Class.Name);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WhenEvaluatesSubjectOnceAndUsesCaseEquality(bool json)
    {
        AssertOutput("""
            class Matcher
              def ===(value)
                puts value
                value == 6
              end
            end
            count = 0
            result = case (count += 1; 6)
            when "6", *[3, 4], Matcher.new
              10
            when missing
              0
            end
            puts result, count
            puts(case; when *[false, nil], 1; 12; end)
            puts(case 9; when Integer; 13; end)
            puts(case :x; when :x; 14; end)
            puts(case "x"; when "x"; 15; end)
            """, "6\n10\n1\n12\n13\n14\n15\n", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PatternMatchingHandlesGuardsPinsAlternationAndBindings(bool json)
    {
        AssertOutput("""
            class Tuple
              def deconstruct
                [1, 2, 3, 4]
              end
            end
            last = 4
            result = case Tuple.new
            in [1, *middle, ^last] unless false
              middle
            else
              missing
            end
            puts result
            matched = ([1, 2] in [(0 | 1) => first, second])
            puts matched, first, second
            [3] => [third]
            puts third
            begin
              [4] => [5]
            rescue NoMatchingPatternError
              puts 6
            end
            """, "2\n3\ntrue\n1\n2\n3\n6\n", json);
    }

    [Fact]
    public void BuiltInCaseEqualitySurvivesRedefinitionOfEquality()
    {
        AssertOutput("""
            class Integer
              def ==(other); false; end
            end
            class String
              def ==(other); false; end
            end
            puts(case 1; when 1; 7; end)
            puts(case "a"; when "a"; 8; end)
            """, "7\n8\n");
    }

    [Fact]
    public void DefinedChecksNamesWithoutRunningTheQueriedMethodOrArguments()
    {
        AssertOutput("""
            class Target
              def f(x)
                missing
              end
            end
            def receiver
              puts 1
              Target.new
            end
            puts defined?(receiver.f(puts 2))
            puts defined?(receiver.f(missing))
            puts defined?(puts), defined?(Object.puts)
            puts defined?(Object::Integer), defined?(Missing::Constant)
            puts defined?(@value), defined?(local = 3), defined?(local)
            @value = nil
            puts defined?(@value), local
            """, "1\nmethod\n\nmethod\n\nconstant\n\n\nassignment\nlocal-variable\ninstance-variable\n\n");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FindPatternReusesOnlyOuterDeconstructionAndCapturesBothEnds(bool json)
    {
        AssertOutput("""
            class Tuple
              def deconstruct
                puts "deconstruct"
                [0, 1, 2, 3]
              end
            end
            tuple = Tuple.new
            case tuple
            in [1]
            in [*left, 1, 2, *right]
              puts left, right
            end
            case [tuple]
            in [[1]]
            in [[2]]
            else
              puts "no match"
            end
            """, "deconstruct\n0\n3\ndeconstruct\ndeconstruct\nno match\n", json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void HashPatternsRequestKeysAndKeepMissingKeyDetails(bool json)
    {
        AssertOutput("""
            class Record
              def deconstruct_keys(keys)
                puts keys
                {a: nil, b: 4}
              end
            end
            record = Record.new
            case record
            in {a: 1}
            in {a:, **rest}
              puts a, rest[:b]
            end
            puts(({a: 2} in {a: 2, **nil}))
            puts(({a: 2, b: 4} in {a: 2, **nil}))
            puts(({a: 2} in {}))
            puts(({} in {**}))
            begin
              record => {missing:}
            rescue NoMatchingPatternKeyError => error
              puts error.key, error.matchee[:b]
            end
            """, "a\n\n\n4\ntrue\nfalse\nfalse\ntrue\nmissing\nmissing\n4\n", json);
    }

    private static void AssertOutput(string source, string expected, bool json = false)
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, output.ToString());
    }
}
