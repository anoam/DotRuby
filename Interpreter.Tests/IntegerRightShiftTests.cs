using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerRightShiftTests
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
        ("signed", """
            edge = 2 ** 62
            big = 2 ** 130
            puts [(2 >> 1), (-9 >> 1), (-42 >> 2), (7 >> 32), (-7 >> 64), (-1 >> 0)].inspect
            puts [(-42949672980000000000000 >> 14), (-42949672980000000000001 >> 14)].inspect
            puts [((edge - 1) >> -1), (-edge >> -1), ((big - 1) >> 68), (-big >> 68)].inspect
            puts [(big >> 130), ((-big - 1) >> 130), ((-big - 1) >> 131), (big >> -2), (-7 >> -70)].inspect
            puts [((big >> 0) == big), (big >> 0).equal?(big), (big >> big), (-big >> big), (0 >> -big)].inspect
            """, """
            [1, -5, -11, 0, -1, -1]
            [-2621440001220703125, -2621440001220703126]
            [9223372036854775806, -9223372036854775808, 4611686018427387903, -4611686018427387904]
            [1, -2, -1, 5444517870735015415413993718908291383296, -8264141345021879123968]
            [true, false, 0, -1, 0]
            """ + "\n"),
        ("width", """
            class Width
              def coerce(x); raise "unexpected coerce"; end
              def to_i; raise "unexpected to_i"; end
              def to_int
                yield
              rescue LocalJumpError
                puts :converted
                $width
              end
              private :to_int
            end
            def shift(n, width)
              puts n.>>(width) { raise "forwarded" }
            rescue StandardError => error
              puts error.class, error.message
            end
            w = Width.new
            $width = 2
            shift(-17, w)
            $width = 2 ** 130
            shift(-(2 ** 80), w)
            $width = -(2 ** 67)
            shift(0, w)
            shift(2 ** 80, w)
            $width = "2"
            shift(3, w)
            class Width
              def to_int; -3; end
            end
            shift(3, w)
            class Width
              def to_int; raise "bad width"; end
            end
            shift(0, w)
            shift(0, nil)
            shift(2 ** 80, "2")
            shift(8, Float::NAN)
            shift(-9, 1.9)
            class Float
              def to_int; -1; end
            end
            shift(-9, 1.9)
            """, """
            converted
            -5
            converted
            -1
            converted
            0
            converted
            RangeError
            shift width too big
            converted
            TypeError
            can't convert Width to Integer (Width#to_int gives String)
            24
            RuntimeError
            bad width
            TypeError
            no implicit conversion of nil into Integer
            TypeError
            no implicit conversion of String into Integer
            FloatDomainError
            NaN
            -5
            -18
            """ + "\n"),
        ("dispatch", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("arity")
              end
            end
            class RangeError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("limit")
              end
            end
            def attempt(*args)
              puts 9.>>(*args) { :callee }
            rescue StandardError => error
              puts error.message
            end
            attempt { :outer }
            attempt(1, 2) { :outer }
            attempt(-(2 ** 67)) { :outer }
            class Integer
              def to_int; raise "unexpected conversion"; end
              def <<(n); raise "unexpected dispatch"; end
            end
            def shift(n); 9 >> n; end
            puts shift(-2), shift(2)
            class Integer
              def >>(n); n + 4; end
            end
            puts shift(2)
            """, """
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            arity
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            arity
            shift width too big
            ASCII-8BIT
            callee
            limit
            36
            2
            6
            """ + "\n")
    ];
}
