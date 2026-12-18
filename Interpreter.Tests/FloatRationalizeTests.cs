using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatRationalizeTests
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
        ("automatic", """
            [0.0, -0.0, 0.3, -1.333, 3382729202.92822, 1.0.next_float, -4503599627370497.0].each do |x|
              r = x.rationalize { raise }
              puts [r, r.frozen?, r.equal?(x.rationalize)].inspect
            end
            puts Float::MAX.rationalize == Float::MAX.to_r
            puts Float::MIN.rationalize == Rational(1, (2**1075)/(2**53 + 1) + 1)
            puts 0.0.next_float.rationalize == Rational(1, (2**1127)/(2**53 + 1) + 1)
            """, """
            [(0/1), true, false]
            [(0/1), true, false]
            [(3/10), true, false]
            [(-1333/1000), true, false]
            [(4806858197361/1421), true, false]
            [(3002399751580332/3002399751580331), true, false]
            [(-4503599627370497/1), true, false]
            true
            true
            true
            """ + "\n"),
        ("dispatch", """
            class Tolerance
              def abs
                puts :abs
                0.0
              end
              private :abs
            end
            class Float
              def to_r
                raise
              end
              def ceil
                raise
              end
              def -(e)
                puts :minus, self > 0
                1.25
              end
              def +(e)
                puts :plus
                2.25
              end
              private :-
              private :+
            end
            class Rational
              def ceil
                puts inspect
                2
              end
              private :ceil
            end
            puts (-0.3).rationalize(0).inspect
            puts (-0.3).rationalize(Tolerance.new).inspect
            puts (-2.0).rationalize.inspect
            class Float
              def rationalize
                yield
              end
            end
            puts 0.3.rationalize { :replacement }
            """, """
            (-5404319552844595/18014398509481984)
            abs
            minus
            true
            plus
            (-2/1)
            (9007199254740991/4503599627370496)
            (-2/1)
            replacement
            """ + "\n"),
        ("errors", """
            begin
              Float::NAN.rationalize(nil, 1)
            rescue => error
              puts error.class, error.message, error.message.encoding.name
            end
            begin
              Float::INFINITY.rationalize(nil)
            rescue => error
              puts error.class
            end
            [Float::NAN, -Float::INFINITY, Float::INFINITY].each do |x|
              begin
                x.rationalize
              rescue => error
                puts error.class, error.message, error.message.encoding.name
              end
            end
            s = 0.0.next_float
            [[-Float::INFINITY, 0], [1.0, Float::INFINITY], [Float::INFINITY, Float::INFINITY], [s * 2, s], [0.3, 2**1024]].each do |pair|
              begin
                pair[0].rationalize(pair[1])
              rescue => error
                puts error.class, error.message, error.message.encoding.name
              end
            end
            """, """
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            ASCII-8BIT
            NoMethodError
            FloatDomainError
            NaN
            ASCII-8BIT
            FloatDomainError
            Infinity
            ASCII-8BIT
            FloatDomainError
            Infinity
            ASCII-8BIT
            FloatDomainError
            Infinity
            ASCII-8BIT
            FloatDomainError
            -Infinity
            ASCII-8BIT
            FloatDomainError
            NaN
            ASCII-8BIT
            FloatDomainError
            Infinity
            ASCII-8BIT
            FloatDomainError
            -Infinity
            ASCII-8BIT
            """ + "\n"),
        ("explicit", """
            [0, -0.0, Rational(0), 1.0e-25, -0.05, 0.001, Rational(-1,10), -2].each do |epsilon|
              puts (-0.3).rationalize(epsilon) { raise }.inspect
            end
            puts 1.75.rationalize(0.25).inspect, (-0.0).rationalize(2).inspect
            puts Float::MAX.rationalize(Float::MAX).inspect
            """, """
            (-5404319552844595/18014398509481984)
            (-5404319552844595/18014398509481984)
            (-5404319552844595/18014398509481984)
            (-5404319552844595/18014398509481984)
            (-1/3)
            (-3/10)
            (-1/3)
            (1/1)
            (2/1)
            (-2/1)
            (0/1)
            """ + "\n")
    ];
}
