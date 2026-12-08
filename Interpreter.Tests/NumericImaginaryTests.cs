using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericImaginaryTests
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
        ("inherited", """
            class ImagNumber < Numeric
              def real; raise "unexpected real"; end
              def to_i; raise "unexpected conversion"; end
            end
            values = [Numeric.new, ImagNumber.new, -20, 2 ** 100, -(2 ** 100), 398.72,
                      -0.0, 0.0, -1.0 / 0.0, 1.0 / 0.0, 0.0 / 0.0]
            puts values.map { |value| value.imaginary.equal?(0) }.inspect
            puts values.map { |value| value.imag.equal?(0) }.inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true, true]
            [true, true, true, true, true, true, true, true, true, true, true]
            """ + "\n"),
        ("lookup", """
            class ImagNumber < Numeric; end
            def parts(value)
              [value.imaginary, value.imag]
            end
            instance = ImagNumber.new
            puts parts(instance).inspect
            class ImagNumber
              def imag; :short; end
            end
            puts parts(instance).inspect
            module ImagWrapper
              def imaginary; [:long, super]; end
              def imag; [:short, super]; end
            end
            Numeric.prepend(ImagWrapper)
            puts parts(-1).inspect
            class Numeric
              def imaginary; :new_long; end
            end
            puts parts(-1).inspect, parts(instance).inspect
            class Numeric
              def imag; :new_short; end
            end
            puts parts(0.5).inspect
            """, """
            [0, 0]
            [0, :short]
            [[:long, 0], [:short, 0]]
            [[:long, :new_long], [:short, 0]]
            [[:long, :new_long], :short]
            [[:long, :new_long], [:short, :new_short]]
            """ + "\n"),
        ("arguments", """
            number = Numeric.new
            puts number.imaginary(**{}) { raise "unexpected yield" }
            puts number.imag(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("observed")
              end
            end
            def invalid(number, short)
              if short
                number.imag(1, k: 2) { :callee }
              else
                number.imaginary(k: 2) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(number, true) { :caller }
            invalid(-3, false) { :caller }
            invalid(0.5, true)
            """, """
            0
            0
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            absent
            observed
            """ + "\n")
    ];
}
