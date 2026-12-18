using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalFdivTests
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
        ("coerce", """
            class Operand
              def initialize(value); @value = value; end
              def ==(other)
                puts other
                @value.equal?(:zero)
              end
              def coerce(x)
                puts x.inspect
                [self, @value]
              end
              def /(value)
                yield
              rescue LocalJumpError
                value
              end
              private :==
              private :coerce
              private :/
            end
            class Result
              def to_f
                yield
              rescue LocalJumpError
                :custom
              end
              private :to_f
            end
            class Rational
              def to_f; raise; end
            end
            class Float
              def to_f; raise; end
            end
            r = Rational(2, 3)
            puts r.fdiv(Operand.new(:zero)).infinite?
            puts r.fdiv(Operand.new(Result.new)) { raise }
            puts r.fdiv(Operand.new(Rational(1, 4))) == 0.25
            f = -0.0
            puts r.fdiv(Operand.new(f)).equal?(f)
            """, """
            0
            1
            0
            (2/3)
            custom
            0
            (2/3)
            true
            0
            (2/3)
            true
            """ + "\n"),
        ("errors", """
            class Bad
              def coerce(x); [x]; end
            end
            class Failure
              def ==(x); raise "zero check"; end
            end
            class Missing
              def coerce(x); [self, x]; end
              def /(x); self; end
            end
            x = Rational(1)
            [Bad.new, Failure.new, Missing.new, nil].each do |other|
              begin
                x.fdiv(other)
              rescue => e
                puts e.class
              end
            end
            begin
              x.fdiv
            rescue ArgumentError => e
              puts e.message
            end
            begin
              x.fdiv(1, 2)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            TypeError
            RuntimeError
            NoMethodError
            TypeError
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("exact", """
            huge = 2 ** 1500
            x = Rational(huge, 3)
            puts x.fdiv(huge) == 1.0 / 3, x.fdiv(Rational(-huge, 9)) == -3.0
            tiny = Rational(-1, huge)
            puts tiny.fdiv(Rational(2, huge)) == -0.5
            puts (1.0 / tiny.fdiv(1)).infinite?, tiny.fdiv(0).nan?
            x = Rational(3, 4)
            puts x.fdiv(1) { raise }.class, x.fdiv(-0.5) == -1.5
            puts x.fdiv(Float::NAN).nan?, (1.0 / x.fdiv(-Float::INFINITY)).infinite?
            [0, Rational(0), 0.0, -0.0].each do |zero|
              puts [x.fdiv(zero).infinite?, (-x).fdiv(zero).infinite?, Rational(0).fdiv(zero).nan?].inspect
            end
            """, """
            true
            true
            true
            -1
            true
            Float
            true
            true
            -1
            [1, -1, true]
            [1, -1, true]
            [1, -1, true]
            [1, -1, true]
            """ + "\n"),
        ("overrides", """
            x = Rational(-3, 4)
            z = Rational(0)
            class Rational
              def ==(other); raise; end
              def /(other); raise; end
              def quo(other); raise; end
              def to_f; raise; end
            end
            class Integer
              def ==(other); raise; end
            end
            class Float
              def ==(other)
                puts other
                false
              end
              def /(other); raise; end
            end
            puts x.fdiv(0).infinite?, x.fdiv(z).infinite?, x.fdiv(-0.0).infinite?
            puts x.fdiv(1), x.fdiv(x), x.fdiv(0.5)
            class Rational
              def fdiv(other); yield other; end
            end
            puts x.fdiv(:replaced) { |arg| arg }
            """, """
            0
            -1
            -1
            1
            0
            -0.75
            1.0
            -1.5
            replaced
            """ + "\n")
    ];
}
