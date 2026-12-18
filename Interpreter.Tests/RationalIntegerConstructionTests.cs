using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalIntegerConstructionTests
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
        ("access", """
            def failure
              yield
            rescue StandardError => e
              puts e.class
            end
            puts Kernel.respond_to?(:Rational), Object.new.respond_to?(:Rational), Object.new.respond_to?(:Rational, true)
            puts Rational.respond_to?(:new), Rational.respond_to?(:allocate)
            failure { Object.new.Rational(2) }
            failure { Rational.new(3, 5) }
            failure { Rational.allocate }
            class Rational
              def mutate
                @numerator = 0
              end
            end
            r = Rational(2, 3)
            failure { r.mutate }
            failure { class << r; def test; 1; end; end }
            puts r.numerator, r.denominator
            """, """
            true
            false
            true
            false
            false
            NoMethodError
            NoMethodError
            NoMethodError
            FrozenError
            FrozenError
            2
            3
            """ + "\n"),
        ("components", """
            r = Rational(24, -36) { raise "yield" }
            puts [Rational.superclass, r.class, r.is_a?(Numeric), r.frozen?, r.freeze.equal?(r)].inspect
            puts [r.numerator, r.denominator, r.to_s, r.inspect, r.to_s.encoding.name, r.inspect.encoding.name].inspect
            puts [Kernel.Rational(-6, -2), Rational(0, -7), Kernel.Rational(12), Rational(2, 4)].inspect
            puts r.equal?(Rational(-2, 3)), r.to_s.equal?(r.to_s)
            n = 2 ** 101
            puts [Rational(n).numerator.equal?(n), Rational(n, 1).numerator.equal?(n), Rational(1, n).denominator.equal?(n)].inspect
            q = Rational(n, n + 1)
            puts [q, q.numerator.equal?(n), q.numerator.equal?(q.numerator), q.denominator.equal?(q.denominator)].inspect
            puts Rational(-1, n).denominator.equal?(n), Rational(n * 21, -n * 35).inspect
            """, """
            [Numeric, Rational, true, true, true]
            [-2, 3, "-2/3", "(-2/3)", "US-ASCII", "US-ASCII"]
            [(3/1), (0/1), (12/1), (1/2)]
            false
            false
            [true, true, true]
            [(2535301200456458802993406410752/2535301200456458802993406410753), false, true, true]
            false
            (-3/5)
            """ + "\n"),
        ("dispatch", """
            class Integer
              def gcd(n); raise "gcd"; end
              def div(n); raise "div"; end
              def to_r; raise "to_r"; end
              def to_s; self == 2 ? "two" : "three"; end
              def inspect; self == 2 ? "TWO" : "THREE"; end
            end
            class Rational
              def numerator; :replaced; end
            end
            def Rational(a, b); :local; end
            r = Kernel.Rational(-4, -6)
            puts Rational(1, 2), r.numerator, r.to_s, r.inspect
            """, """
            local
            replaced
            two/three
            (TWO/THREE)
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                yield
              end
            end
            class ZeroDivisionError
              def initialize(message)
                puts message, message.encoding.name
                yield
              end
            end
            def failure
              yield
            rescue StandardError => e
              puts e.class
            end
            failure { Rational() { puts :none } }
            failure { Kernel.Rational(1, 2, 3) { puts :many } }
            failure { Rational(0, 0) { puts :zero } }
            r = Rational(1, 2)
            failure { r.denominator(1) { puts :denominator } }
            failure { r.numerator(1) { puts :numerator } }
            failure { r.to_s(2) { puts :display } }
            failure { r.inspect(2) { puts :inspect } }
            puts r.numerator { raise "yield" }, r.denominator { raise "yield" }
            """, """
            wrong number of arguments (given 0, expected 1..2)
            ASCII-8BIT
            none
            ArgumentError
            wrong number of arguments (given 3, expected 1..2)
            ASCII-8BIT
            many
            ArgumentError
            divided by 0
            ASCII-8BIT
            zero
            ZeroDivisionError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            denominator
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            numerator
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            display
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            inspect
            ArgumentError
            1
            2
            """ + "\n")
    ];
}
