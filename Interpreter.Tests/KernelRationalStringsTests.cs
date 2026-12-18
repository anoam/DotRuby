using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelRationalStringsTests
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
            class String
              def to_r
                raise "unexpected"
              end
            end
            class Rational
              def /(other)
                yield
              rescue LocalJumpError
                [self, other]
              end
              private :/
            end
            puts Rational("3/4").inspect
            puts Kernel.Rational("3/4", "2") { raise }.inspect
            puts Rational(2, ".5").inspect
            class String
              def inspect
                "custom"
              end
            end
            begin
              Rational("bad")
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            (3/4)
            [(3/4), (2/1)]
            [(2/1), (1/2)]
            invalid value for convert(): custom
            """ + "\n"),
        ("errors", """
            def check
              puts yield.inspect
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            ["", "1e", "1/", "1/-2", "1_.2", "5\0", "7\xFF".b, "1é", "1/0tail", "1e99999999999999999999x"].each do |s|
              check { Rational(s) }
            end
            check { Kernel.Rational("1/0", nil, 1) }
            check { Rational("1/0", nil) }
            check { Rational("a", "1/0") }
            check { Rational(Float::NAN, "a") }
            check { Rational(0.5, "1/") }
            check { Kernel.Rational("1", "0") }
            class ArgumentError
              def initialize(message)
                yield
                super(message)
              end
            end
            check { Rational("x") { puts :forwarded } }
            """, """
            ArgumentError
            invalid value for convert(): ""
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "1e"
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "1/"
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "1/-2"
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "1_.2"
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "5\u0000"
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "7\xFF"
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "1é"
            UTF-8
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "1e99999999999999999999x"
            ASCII-8BIT
            ArgumentError
            wrong number of arguments (given 3, expected 1..2)
            ASCII-8BIT
            TypeError
            can't convert nil into Rational
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "a"
            ASCII-8BIT
            FloatDomainError
            NaN
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "1/"
            ASCII-8BIT
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            forwarded
            ArgumentError
            invalid value for convert(): "x"
            ASCII-8BIT
            """ + "\n"),
        ("values", """
            value = Rational(" \t-.5_2e+2/4.0 \n") { raise }
            puts [value, value.frozen?, value.equal?(Kernel.Rational("-13"))].inspect
            puts [Rational(".52", ".6"), Kernel.Rational(".52", "1.6"), Rational("0.6") == 0.6.to_r].inspect
            puts [Rational("9/8", 3), Rational(4, "1.5"), Rational("1.5", 0.5), Rational(0.5, "1.5")].inspect
            puts [Rational("1/3", value), Rational(value, "1/3"), Rational(value, "2/2").equal?(value)].inspect
            [".", "1.", "1e+", "1e ", "1e-/2", "0_.4", "1_2/3".b, "1e-99999999999999999999"].each do |s|
              puts Rational(s).inspect
            end
            puts Rational("1", "-1e-99999999999999999999").infinite?
            """, """
            [(-13/1), true, false]
            [(13/15), (13/40), false]
            [(3/8), (8/3), (3/1), (1/3)]
            [(-1/39), (-39/1), true]
            (0/1)
            (1/1)
            (1/1)
            (1/1)
            (1/2)
            (2/5)
            (4/1)
            (0/1)
            -1
            """ + "\n")
    ];
}
