using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerUnaryPowTests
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
        ("positive", """
            module Warning
              class << self
                def warn(msg)
                  puts :warning
                end
              end
            end
            wide = -(2 ** 127)
            puts ((-2) ** 65), ((-2) ** 64), (wide ** 3), (wide ** 2)
            puts (wide ** 262144).bit_length
            puts (wide ** 262145).infinite?
            n = (2 ** 40) + 1
            puts ((-2) ** n).infinite?, (wide ** n).infinite?
            """, """
            -36893488147419103232
            18446744073709551616
            -4925250774549309901534880012517951725634967408808180833493536675530715221437151326426783281860614455100828498788352
            28948022309329048855892746252171976963317496166410141009864396001978282409984
            33292289
            warning
            -1
            warning
            warning
            1
            -1
            """ + "\n"),
        ("exponent", """
            module Warning
              class << self
                def warn(msg)
                  puts :warning
                end
              end
            end
            n = (2 ** 40) + 1
            heap = Integer.sqrt(n * n)
            puts n == heap, n.equal?(heap)
            puts (-2).pow(n).infinite?
            puts (-2).pow(heap).infinite?
            puts ((-2) ** heap).infinite?
            """, """
            true
            false
            warning
            1
            warning
            -1
            warning
            -1
            """ + "\n"),
        ("bounds", """
            module Warning
              class << self
                def warn(msg)
                  puts :warning
                end
              end
            end
            wide = 2 ** 127
            puts wide.pow(262144).bit_length
            puts wide.pow(262145).infinite?
            puts (-wide).pow(262145).infinite?
            puts (-2).pow(40000001).infinite?
            puts 2.pow(wide).infinite?
            puts (1.0 / (-wide).pow(-262145)).infinite?
            puts (1.0 / 2.pow(-wide)).infinite?
            """, """
            33292289
            warning
            1
            warning
            -1
            warning
            1
            warning
            1
            warning
            -1
            warning
            1
            """ + "\n"),
        ("dispatch", """
            wide = 2 ** 80
            def call_power(x, *args)
              puts x.pow(*args) { :callee }.inspect
            end
            class Integer
              def **(n); raise "unexpected **"; end
            end
            call_power(0, 0)
            call_power(2, 63)
            call_power(-3, 5)
            call_power(-2, -3)
            call_power(-2, -4)
            call_power(-1, -wide - 1)
            call_power(-wide, 3)
            call_power(1, wide)
            puts wide.pow(1).equal?(wide), wide.pow(-1).denominator.equal?(wide)
            call_power(-2, 5, 12)
            call_power(2, 5, -12)
            call_power(0, 3, 0)
            class Integer
              def pow(n); yield; end
            end
            call_power(2, 3)
            """, """
            1
            9223372036854775808
            -243
            (-1/8)
            (1/16)
            -1
            -1766847064778384329583297500742918515827483896875618958121606201292619776
            1
            true
            true
            4
            -4
            0
            :callee
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            class TypeError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            class ZeroDivisionError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            class RangeError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            def probe(x, *args)
              puts x.pow(*args) { :callee }
            rescue StandardError => e
              puts e.class, e.message
            end
            probe(2)
            probe(2, 1, 2, 3)
            probe(0, -1)
            probe(0, nil, nil)
            probe(0, -1, nil)
            probe(0, 3, nil)
            probe(0, 0, 0)
            probe(2, 3, 0)
            """, """
            ASCII-8BIT
            callee
            ArgumentError
            wrong number of arguments (given 0, expected 1..2)
            ASCII-8BIT
            callee
            ArgumentError
            wrong number of arguments (given 3, expected 1..2)
            ASCII-8BIT
            callee
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            callee
            TypeError
            Integer#pow() 2nd argument not allowed unless a 1st argument is integer
            ASCII-8BIT
            callee
            RangeError
            Integer#pow() 1st argument cannot be negative when 2nd argument specified
            ASCII-8BIT
            callee
            TypeError
            Integer#pow() 2nd argument not allowed unless all arguments are integers
            ASCII-8BIT
            callee
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            callee
            ZeroDivisionError
            divided by 0
            """ + "\n")
    ];
}
