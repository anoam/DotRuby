using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerNegativeUnitPowerTests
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
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("arity")
              end
            end
            class ZeroDivisionError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("zero")
              end
            end
            def attempt(*args)
              puts 0.**(*args) { :callee }
            rescue StandardError => e
              puts e.class, e.message
            end
            attempt { :outer }
            attempt(-1, 0) { :outer }
            attempt(-1) { :outer }
            attempt(-(2 ** 100)) { :outer }
            def power(n)
              (-1) ** n
            end
            class Integer
              def even?; raise "unexpected parity"; end
              def odd?; raise "unexpected parity"; end
              def to_int; raise "unexpected conversion"; end
            end
            puts power(-3), power(-(2 ** 100))
            class Integer
              def **(n); :replaced; end
            end
            puts power(-3)
            """, """
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            ArgumentError
            arity
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            ArgumentError
            arity
            divided by 0
            ASCII-8BIT
            callee
            ZeroDivisionError
            zero
            divided by 0
            ASCII-8BIT
            callee
            ZeroDivisionError
            zero
            -1
            1
            replaced
            """ + "\n"),
        ("units", """
            wide = -(2 ** 130)
            [-1, -2, -(2 ** 62), -(2 ** 62) - 1, wide, wide - 1].each do |power|
              a = 1 ** power
              b = (-1).**(power) { raise "unexpected yield" }
              puts [a, a.class, b, b.class].inspect
              begin
                puts 0 ** power
              rescue StandardError => e
                puts e.class, e.message
              end
            end
            puts [0 ** 0, 0 ** 12, 1 ** 0, (-1) ** 0, (-1) ** 9, (-2) ** 4, 2 ** 90].inspect
            """, """
            [1, Integer, -1, Integer]
            ZeroDivisionError
            divided by 0
            [1, Integer, 1, Integer]
            ZeroDivisionError
            divided by 0
            [1, Integer, 1, Integer]
            ZeroDivisionError
            divided by 0
            [1, Integer, -1, Integer]
            ZeroDivisionError
            divided by 0
            [1, Integer, 1, Integer]
            ZeroDivisionError
            divided by 0
            [1, Integer, -1, Integer]
            ZeroDivisionError
            divided by 0
            [1, 0, 1, 1, -1, 16, 1237940039285380274899124224]
            """ + "\n")
    ];
}
