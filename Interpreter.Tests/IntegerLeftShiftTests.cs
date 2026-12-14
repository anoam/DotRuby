using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerLeftShiftTests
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
        ("bits", """
            edge = 2 ** 62
            big = 2 ** 130
            puts [(1 << 33), ((1 << 33) | -1), ((-(1 << 33) - 1) | 5)].inspect
            puts [(3 << 80), (-7 << 3), ((edge - 1) << 1), (-edge << 1)].inspect
            puts [((big + 3) << 4), ((-big - 3) << -2), ((big + 3) << -129), (-7 << -1)].inspect
            puts [(big << 0), (-1 << 0), (0 << big), (1 << -64), (-7 << -64), (-big << -big), (big << -big)].inspect
            puts (big << 0).equal?(big), (1 << 4096).bit_length
            """, """
            [8589934592, -1, -8589934593]
            [3626777458843887524118528, -56, 9223372036854775806, -9223372036854775808]
            [21778071482940061661655974875633165533232, -340282366920938463463374607431768211457, 2, -4]
            [1361129467683753853853498429727072845824, -1, 0, 0, -1, -1, 0]
            false
            4097
            """ + "\n"),
        ("conversion", """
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
            v = Width.new
            $width = -3
            puts (-29).<<(v) { raise "forwarded" }
            $width = 2 ** 130
            puts (0 << v)
            $width = -$width
            puts (-(2 ** 98) << v)
            class Width
              def to_int; 4; end
            end
            puts (3 << v), (3 << 2.9), (-7 << -1.9)
            class Float
              def to_int; -2; end
            end
            puts (15 << 2.9)
            """, """
            converted
            -4
            converted
            0
            converted
            -1
            48
            12
            -4
            3
            """ + "\n"),
        ("errors", """
            class Width
              def to_int; $result; end
            end
            def attempt(n, width)
              puts (n << width)
            rescue StandardError => error
              puts error.class, error.message
            end
            attempt(0, nil)
            attempt(1, "2")
            attempt(3, Float::INFINITY)
            v = Width.new
            $result = nil
            attempt(0, v)
            $result = 2.0
            attempt(4, v)
            $result = 2 ** 67
            attempt(-1, v)
            attempt(2 ** 80, 2 ** 160)
            class Width
              def to_int; raise "width failure"; end
            end
            attempt(0, v)
            """, """
            TypeError
            no implicit conversion of nil into Integer
            TypeError
            no implicit conversion of String into Integer
            FloatDomainError
            Infinity
            TypeError
            can't convert Width to Integer (Width#to_int gives NilClass)
            TypeError
            can't convert Width to Integer (Width#to_int gives Float)
            RangeError
            shift width too big
            RangeError
            shift width too big
            RuntimeError
            width failure
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("bound")
              end
            end
            class RangeError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("large")
              end
            end
            def attempt(*args)
              puts 7.<<(*args) { :callee }
            rescue StandardError => error
              puts error.message
            end
            attempt { :outer }
            attempt(1, 2) { :outer }
            attempt(2 ** 67) { :outer }
            class Integer
              def to_int; raise "unexpected conversion"; end
              def >>(n); raise "unexpected dispatch"; end
            end
            def call(n); 5.<<(n) { raise "unused" }; end
            puts call(-1), call(3)
            class Integer
              def <<(n); n + 4; end
            end
            puts call(3)
            """, """
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            bound
            shift width too big
            ASCII-8BIT
            callee
            large
            2
            40
            7
            """ + "\n")
    ];
}
