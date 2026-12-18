using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalToRationalTests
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
            r = Rational(2, 5)
            begin
              r.to_r(nil)
            rescue => error
              puts error.class, error.message, error.message.encoding.name
            end
            class ArgumentError
              def initialize(message)
                puts message, yield
              end
            end
            begin
              r.to_r(1, 2) { :received }
            rescue => error
              puts error.class
            end
            """, """
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            wrong number of arguments (given 2, expected 0)
            received
            ArgumentError
            """ + "\n"),
        ("identity", """
            values = [Rational(0), Rational(-8, 6), Rational(2 ** 100, 3)]
            class Rational
              def numerator
                raise "unexpected numerator"
              end
              def denominator
                raise "unexpected denominator"
              end
            end
            def convert(r)
              r.to_r { raise "unexpected yield" }
            end
            values.each do |r|
              puts convert(r).equal?(r)
            end
            class Rational
              def to_r
                :changed
              end
            end
            puts convert(values[0]), 3.to_r.inspect
            """, """
            true
            true
            true
            changed
            (3/1)
            """ + "\n")
    ];
}
