using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatToRationalTests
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
            def fraction(x)
              x.to_r
            end
            module Kernel
              def Rational(x)
                raise
              end
              private :Rational
            end
            class Integer
              def <<(n)
                raise
              end
            end
            class Float
              def to_f
                raise
              end
            end
            puts fraction(1.25).inspect
            class Float
              def to_r
                :changed
              end
            end
            puts fraction(1.25)
            """, """
            (5/4)
            changed
            """ + "\n"),
        ("errors", """
            begin
              Float::NAN.to_r(1, 2)
            rescue => e
              puts e.class, e.message, e.message.encoding.name
            end
            class FloatDomainError
              def initialize(message)
                puts yield
                super(message)
              end
            end
            [Float::INFINITY, -Float::INFINITY, Float::NAN].each do |x|
              begin
                x.to_r { :from_call }
              rescue => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            """, """
            ArgumentError
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            from_call
            FloatDomainError
            Infinity
            ASCII-8BIT
            from_call
            FloatDomainError
            -Infinity
            ASCII-8BIT
            from_call
            FloatDomainError
            NaN
            ASCII-8BIT
            """ + "\n"),
        ("exact", """
            [0.0, -0.0, -0.75, 0.3, 1.0.next_float, 4503599627370497.0].each do |x|
              r = x.to_r { raise "yielded" }
              puts [r, r.class, r.frozen?, r.equal?(x.to_r)].inspect
            end
            tiny = 0.0.next_float
            puts tiny.to_r == Rational(1, 2 ** 1074)
            puts (-tiny).to_r == Rational(-1, 2 ** 1074)
            puts Float::MIN.prev_float.to_r == Rational(2 ** 52 - 1, 2 ** 1074)
            puts Float::MIN.to_r == Rational(1, 2 ** 1022)
            puts Float::MAX.to_r == (2 ** 53 - 1) << 971
            """, """
            [(0/1), Rational, true, false]
            [(0/1), Rational, true, false]
            [(-3/4), Rational, true, false]
            [(5404319552844595/18014398509481984), Rational, true, false]
            [(4503599627370497/4503599627370496), Rational, true, false]
            [(4503599627370497/1), Rational, true, false]
            true
            true
            true
            true
            true
            """ + "\n")
    ];
}
