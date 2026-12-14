using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatPositiveTests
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
        ("values", """
            values = [0.0, -0.0, 0.0.next_float, 0.0.prev_float, 1.25, -1.25,
                      1.7976931348623157e308, 1.0 / 0.0, -1.0 / 0.0, 0.0 / 0.0]
            class Float
              def >(other); :replaced; end
            end
            puts 1.25 > 0
            puts values.map { |value| value.positive? { raise "unexpected yield" } }.inspect
            """, """
            replaced
            [false, false, true, false, true, false, true, true, false, false]
            """ + "\n"),
        ("lookup", """
            class Numeric
              def positive?; :ancestor; end
            end
            class SignProbe < Numeric; end
            def sign(value)
              value.positive?
            end
            puts [sign(SignProbe.new), sign(1.0)].inspect
            module PositiveWrapper
              def positive?; [:wrapper, super]; end
            end
            Float.prepend(PositiveWrapper)
            puts sign(-0.25).inspect
            class Float
              def positive?; :replacement; end
            end
            puts sign(-0.25).inspect
            """, """
            [:ancestor, true]
            [:wrapper, false]
            [:wrapper, :replacement]
            """ + "\n"),
        ("binding", """
            puts 1.0.positive?(**{}) { raise "unexpected yield" }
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
            def invalid(value, mixed)
              if mixed
                value.positive?(:extra, key: 1) { :callee }
              else
                value.positive?(key: 1) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(-1.0, true) { :caller }
            invalid(0.0, false)
            """, """
            true
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            absent
            observed
            """ + "\n")
    ];
}
