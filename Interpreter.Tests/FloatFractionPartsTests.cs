using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatFractionPartsTests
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
              def initialize(message)
                puts yield
                super(message)
              end
            end
            begin
              Float::NAN.numerator(1) { :num }
            rescue => e
              puts e.class, e.message, e.message.encoding.name
            end
            begin
              1.5.denominator(1, 2) { :den }
            rescue => e
              puts e.class, e.message, e.message.encoding.name
            end
            """, """
            num
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            den
            ArgumentError
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            """ + "\n"),
        ("dispatch", """
            def parts(x)
              puts [x.numerator, x.denominator].inspect
            end
            class Rational
              def numerator
                :other_n
              end
              def denominator
                :other_d
              end
            end
            parts(0.75)
            class Float
              def to_r
                raise
              end
              def finite?
                raise
              end
            end
            parts(-0.75)
            class Float
              def numerator
                :custom_n
              end
              def denominator
                :custom_d
              end
            end
            parts(0.75)
            """, """
            [3, 4]
            [-3, 4]
            [:custom_n, :custom_d]
            """ + "\n"),
        ("finite", """
            [0.0, -0.0, -1.125, 0.3, 42.0].each do |x|
              n = x.numerator { raise }
              d = x.denominator { raise }
              puts [n, d, n.class, d.class].inspect
            end
            tiny = 0.0.prev_float
            puts [tiny.numerator, tiny.denominator == 2 ** 1074].inspect
            puts [Float::MAX.numerator == (2 ** 53 - 1) << 971, Float::MAX.denominator].inspect
            """, """
            [0, 1, Integer, Integer]
            [0, 1, Integer, Integer]
            [-9, 8, Integer, Integer]
            [5404319552844595, 18014398509481984, Integer, Integer]
            [42, 1, Integer, Integer]
            [-1, true]
            [true, 1]
            """ + "\n"),
        ("special", """
            [Float::NAN, Float::INFINITY, -Float::INFINITY].each do |x|
              n = x.numerator { raise }
              d = x.denominator { raise }
              puts [n.equal?(x), n.nan?, n.infinite?, d, d.class].inspect
            end
            """, """
            [true, true, nil, 1, Integer]
            [true, false, 1, 1, Integer]
            [true, false, -1, 1, Integer]
            """ + "\n")
    ];
}
