using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelRationalFloatsTests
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
        ("dispatch", """
            r = Rational(2, 3)
            class Float
              def to_r; raise "converted Float"; end
              def /(x); raise "divided Float"; end
            end
            class Integer
              def to_r; puts :integer; Rational(7, 9); end
            end
            class Rational
              def to_r; raise "converted Rational"; end
              def /(arg)
                yield
              rescue LocalJumpError
                [self, arg]
              end
              private :/
            end
            puts Kernel.Rational(0.75).inspect
            puts Rational(0.5, 1.0).inspect
            puts Rational(r, 1.0).equal?(r)
            puts Kernel.Rational(2, 1.0) { raise }.inspect
            puts Rational(-0.25, 0.0) { raise }.inspect
            puts Kernel.Rational(r, -0.5).inspect
            puts Rational(0.125, -2).inspect
            """, """
            (3/4)
            (1/2)
            true
            integer
            [(7/9), (1/1)]
            [(-1/4), (0/1)]
            [(2/3), (-1/2)]
            [(1/8), -2]
            """ + "\n"),
        ("errors", """
            def failure
              yield
            rescue StandardError => e
              puts [e.class, e.message, e.message.encoding.name].inspect
            end
            failure { Rational(Float::NAN, 1, 2) }
            failure { Kernel.Rational(Float::INFINITY, nil) }
            failure { Rational(nil, Float::NAN) }
            failure { Rational(-Float::INFINITY, Float::NAN) }
            failure { Rational(Float::NAN, -0.0) }
            failure { Kernel.Rational(0.0, Float::INFINITY) }
            failure { Rational(0.0, 0.0) }
            failure { Kernel.Rational(1, -0.0) }
            class FloatDomainError
              def initialize(message)
                yield
                super(message)
              end
            end
            failure { Rational(Float::NAN) { puts :forwarded } }
            """, """
            [ArgumentError, "wrong number of arguments (given 3, expected 1..2)", "ASCII-8BIT"]
            [TypeError, "can't convert nil into Rational", "ASCII-8BIT"]
            [TypeError, "can't convert nil into Rational", "ASCII-8BIT"]
            [FloatDomainError, "-Infinity", "ASCII-8BIT"]
            [FloatDomainError, "NaN", "ASCII-8BIT"]
            [FloatDomainError, "Infinity", "ASCII-8BIT"]
            [ZeroDivisionError, "divided by 0", "ASCII-8BIT"]
            [ZeroDivisionError, "divided by 0", "ASCII-8BIT"]
            forwarded
            [FloatDomainError, "NaN", "ASCII-8BIT"]
            """ + "\n"),
        ("values", """
            r = Rational(0.3) { raise }
            puts [r, r.frozen?, r.equal?(Kernel.Rational(0.3))].inspect
            puts [Kernel.Rational(-0.0), Rational(0.0, -0.5), Rational(-0.0, -3)].inspect
            x = Rational(5, 6)
            puts [Rational(-0.75, x), Kernel.Rational(x, -0.25), Rational(x, 1.0).equal?(x)].inspect
            puts [Rational(0.3, 0.1), Rational(3, -0.25), Kernel.Rational(-0.5, 4)].inspect
            tiny = 0.0.next_float
            puts Rational(tiny, 2).denominator == 2 ** 1075
            puts Rational(Float::MAX, tiny).numerator == ((2 ** 53 - 1) << 2045)
            """, """
            [(5404319552844595/18014398509481984), true, false]
            [(0/1), (0/1), (0/1)]
            [(-9/10), (-10/3), true]
            [(10808639105689190/3602879701896397), (-12/1), (-1/8)]
            true
            true
            """ + "\n")
    ];
}
