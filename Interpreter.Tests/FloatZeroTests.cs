using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatZeroTests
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
            values = [0.0, -0.0, 0.0.next_float, 0.0.prev_float, 1.0, -1.0,
                      1.0 / 0.0, -1.0 / 0.0, 0.0 / 0.0, 1.7976931348623157e308]
            class Float
              def ==(other)
                raise "Float#== called"
              end
            end
            begin
              values[0] == 0
            rescue RuntimeError => error
              puts error.message
            end
            puts values.map { |value| value.zero? { raise "unexpected yield" } }.inspect
            """, """
            Float#== called
            [true, true, false, false, false, false, false, false, false, false]
            """ + "\n"),
        ("lookup", """
            class Numeric
              def zero?; :ancestor; end
            end
            class ZeroProbe < Numeric; end
            def check(value)
              value.zero?
            end
            puts [check(ZeroProbe.new), check(1), check(0.0), check(-0.5)].inspect
            module FloatZeroWrapper
              def zero?; [:wrapper, super]; end
            end
            Float.prepend(FloatZeroWrapper)
            puts check(-0.0).inspect
            class Float
              def zero?; :replacement; end
            end
            puts check(-0.0).inspect
            """, """
            [:ancestor, false, true, false]
            [:wrapper, true]
            [:wrapper, :replacement]
            """ + "\n"),
        ("binding", """
            puts (-0.0).zero?(**{}) { raise "unexpected yield" }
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
                value.zero?(:extra, key: 1) { :callee }
              else
                value.zero?(key: 1) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(0.0, true) { :caller }
            invalid(-1.0, false)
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
