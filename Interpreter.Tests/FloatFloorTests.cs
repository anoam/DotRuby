using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatFloorTests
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
        ("numbers", """
            puts (-1.75).floor, 2.5.floor, (-1.25).floor(1), 123.5.floor(-1)
            puts 5.div(2.0) == (5 / 2.0).floor
            puts (-100.01).floor(-2), (2.0 ** 80).floor(-4)
            puts (0.3 / 0.1).floor, 0.29.floor(2) == 0.29
            puts 0.3.prev_float.floor(1) == 0.2
            puts 7.0.floor(1).class, (-1.234).floor(2) == -1.24
            puts 0.0.prev_float.floor(1) == -0.1, 0.0.next_float.floor(1) == 0.0
            puts (1.0 / (-0.0).floor(1)).infinite?, (-0.0).floor(-2147483648)
            puts Float::MIN.floor(309).nan?, Float::MIN.floor(358).equal?(Float::MIN)
            puts Float::MAX.floor == (2 ** 1024) - (2 ** 971)
            """, """
            -2
            2
            -1.3
            120
            true
            -200
            1208925819614629174700000
            2
            true
            true
            Float
            true
            true
            true
            -1
            0
            true
            true
            true
            """ + "\n"),
        ("conversion", """
            class Precision
              def to_int
                puts :converted
                yield
              rescue LocalJumpError
                -1
              end
              private :to_int
            end
            class BadPrecision
              def to_int
                2.0
              end
            end
            puts 146.8.floor(Precision.new) { raise "unexpected block" }
            puts 146.8.floor(-1.9), 146.8.floor(1.9) == 146.8
            begin
              1.0.floor(Precision.new, 0)
            rescue => e
              puts e.class, e.message
            end
            [nil, BadPrecision.new, 2147483648, -2147483649, 2 ** 70, Float::NAN, Float::INFINITY].each do |digits|
              begin
                0.0.floor(digits)
              rescue => e
                puts e.class, e.message
              end
            end
            """, """
            converted
            140
            140
            true
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            TypeError
            no implicit conversion from nil to integer
            TypeError
            can't convert BadPrecision to Integer (BadPrecision#to_int gives Float)
            RangeError
            integer 2147483648 too big to convert to `int'
            RangeError
            integer -2147483649 too small to convert to `int'
            RangeError
            bignum too big to convert into `long'
            RangeError
            float NaN out of range of integer
            RangeError
            float Inf out of range of integer
            """ + "\n"),
        ("special", """
            [Float::NAN, Float::INFINITY, -Float::INFINITY].each do |x|
              [0, -2].each do |n|
                begin
                  x.floor(n)
                rescue => e
                  puts e.class, e.message, e.message.encoding.name
                end
              end
              puts x.floor(17).equal?(x), x.floor(18).equal?(x)
            end
            puts Float::NAN.floor(1).nan?, (-Float::INFINITY).floor(1).infinite?
            """, """
            FloatDomainError
            NaN
            ASCII-8BIT
            FloatDomainError
            NaN
            ASCII-8BIT
            false
            true
            FloatDomainError
            Infinity
            ASCII-8BIT
            FloatDomainError
            Infinity
            ASCII-8BIT
            false
            true
            FloatDomainError
            -Infinity
            ASCII-8BIT
            FloatDomainError
            -Infinity
            ASCII-8BIT
            false
            true
            true
            -1
            """ + "\n"),
        ("dispatch", """
            class Integer
              def floor(precision)
                :integer_override
              end
            end
            class Float
              def to_int
                raise "unexpected to_int"
              end
            end
            puts 125.floor(-1), (-125.125).floor(-1.0) { raise "unexpected block" }
            puts 1.234.floor(2) == 1.23
            class Float
              def floor(precision)
                yield precision
              end
            end
            puts 1.25.floor(42) { |n| n + 1 }
            """, """
            integer_override
            -130
            true
            43
            """ + "\n")
    ];
}
