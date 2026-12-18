using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelRationalExceptionTests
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
        ("domain", """
            def probe
              puts yield.inspect
            rescue StandardError => e
              puts e.class
            end
            class Right
              def respond_to?(*args)
                raise "queried"
              end
            end
            bad = "4!"
            class << bad
              def inspect
                raise "inspected"
              end
            end
            probe { Rational(nil, nil, exception: false) }
            probe { Rational(bad, Right.new, exception: false) }
            probe { Rational(3, "9/0!", exception: false) }
            probe { Rational("1e99999999999999999999999", exception: false) }
            probe { Rational(1.0 / 0.0, exception: false) }
            probe { Rational(1, 0, exception: false) }
            probe { Rational(1, "0", exception: false) }
            probe { Rational(1, Right.new, exception: false) }
            """, """
            nil
            nil
            nil
            nil
            FloatDomainError
            ZeroDivisionError
            ZeroDivisionError
            RuntimeError
            """ + "\n"),
        ("exits", """
            class Quoted
              def to_r
                yield
              rescue LocalJumpError
                puts :quoted
                throw :done, :to_r
              end
            end
            class Bad
              def to_r
                puts :bad
                nil
              end
            end
            class Number < Numeric
              def to_r
                raise "conversion"
              end
              def /(x)
                throw :done, :division
              end
            end
            def probe
              puts catch(:done) { yield }.inspect
            end
            q = Quoted.new
            probe { Rational(q, exception: true) }
            probe { Rational(q, exception: false) { raise } }
            probe { Rational(Bad.new, q, exception: false) }
            probe { Rational(1, q, exception: false) }
            probe { Rational(Number.new, exception: false) }
            probe { Kernel.Rational(Number.new, 2, exception: false) }
            """, """
            quoted
            :to_r
            quoted
            nil
            bad
            nil
            quoted
            nil
            nil
            :division
            """ + "\n"),
        ("keywords", """
            def probe
              puts yield.inspect
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            class Flag
              def inspect
                "switch"
              end
            end
            opts = {exception: false}
            probe { Kernel.Rational("1.2", 3, **opts) { raise } }
            probe { Rational(9, **{}) }
            probe { Rational(:no, **opts) }
            probe { Rational(3, opts) }
            probe { Rational(exception: nil) }
            probe { Rational(1, 2, 3, bad: true) }
            probe { Rational(nil, exception: nil) }
            probe { Rational(1, exception: Flag.new) }
            probe { Rational(1, exception: 0, x: 2, y: 1) }
            probe { Rational(1, **{"exception" => false}) }
            probe { Rational("x", exception: true) }
            """, """
            (2/5)
            (9/1)
            nil
            TypeError
            not an integer
            ASCII-8BIT
            ArgumentError
            wrong number of arguments (given 0, expected 1..2)
            ASCII-8BIT
            ArgumentError
            wrong number of arguments (given 3, expected 1..2)
            ASCII-8BIT
            ArgumentError
            expected true or false as exception: nil
            ASCII-8BIT
            ArgumentError
            expected true or false as exception: switch
            ASCII-8BIT
            ArgumentError
            unknown keywords: :x, :y
            ASCII-8BIT
            ArgumentError
            unknown keyword: "exception"
            ASCII-8BIT
            ArgumentError
            invalid value for convert(): "x"
            ASCII-8BIT
            """ + "\n")
    ];
}
