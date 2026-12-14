using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericArgumentTests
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

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("arity", """
            class ArgumentError
              def initialize(text)
                puts text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :no_block
                end
                super(text)
              end
            end
            class WrongComparison < Numeric
              def <; raise "unused"; end
            end
            def check(*args)
              WrongComparison.new.angle(*args) { :inner }
            rescue ArgumentError => e
              puts e.message
            end
            check(42, k: 3) { :outer }
            check { :outer }
            """, """
            ASCII-8BIT
            inner
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            inner
            wrong number of arguments (given 1, expected 0)
            """ + "\n"),
        ("comparison", """
            class Measure < Numeric
              def initialize(answer)
                @answer = answer
              end
              def negative?; raise "unexpected predicate"; end
              def <(other)
                puts other, other.class
                yield
              rescue LocalJumpError
                @answer
              end
              private :<
            end
            m = Measure.new(0)
            puts m.arg(**{}) { raise "forwarded" }
            puts Measure.new(false).angle, Measure.new(nil).phase
            class Measure
              def <(other); raise "comparison failed"; end
            end
            begin
              m.arg
            rescue RuntimeError => e
              puts e.message
            end
            class Denied < Numeric
              def respond_to?(name, priv); false; end
              def <(other); raise "unexpected comparison"; end
            end
            begin
              Denied.new.phase
            rescue ArgumentError => e
              puts e.message, e.message.encoding.name
            end
            """, """
            0
            Integer
            3.141592653589793
            0
            Integer
            0
            Integer
            0
            0
            comparison failed
            comparison of Denied with 0 failed
            ASCII-8BIT
            """ + "\n"),
        ("signs", """
            wide = 2 ** 100
            pi = Math::PI
            puts (-1).arg.class, 0.angle.class, wide.phase.class
            class Integer
              def <(other); raise "unexpected comparison"; end
              def negative?; raise "unexpected predicate"; end
            end
            module Warning
              class << self
                def warn(*args); end
              end
            end
            module Math
              PI = :replaced
            end
            puts (-1).angle == pi, (-wide).phase == pi, 0.arg, 1.phase, wide.angle
            class Numeric
              def arg; :replacement; end
            end
            puts (-1).arg, (-1).angle, (-1).phase
            """, """
            Float
            Integer
            Integer
            true
            true
            0
            0
            0
            replacement
            3.141592653589793
            3.141592653589793
            """ + "\n")
    ];
}
