using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatNegativeTests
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
        ("classify", """
            values = [-1.0 / 0.0, -1.7976931348623157e308, -0.5, 0.0.prev_float,
                      -0.0, 0.0, 0.0.next_float, 0.5, 1.0 / 0.0, 0.0 / 0.0]
            class Float
              def <(other)
                raise "public comparison"
              end
            end
            begin
              -0.5 < 0
            rescue RuntimeError => error
              puts error.message
            end
            puts values.map { |value| value.negative? { raise "unexpected yield" } }.inspect
            """, """
            public comparison
            [true, true, true, true, false, false, false, false, false, false]
            """ + "\n"),
        ("lookup", """
            class Numeric
              def negative?
                :numeric
              end
            end
            def classify(value)
              value.negative?
            end
            puts [classify(-1), classify(2.0)].inspect
            module NegativeTrace
              def negative?
                [:trace, super]
              end
            end
            Float.prepend(NegativeTrace)
            puts classify(-2.0).inspect
            class Float
              def negative?
                :redefined
              end
            end
            puts classify(-2.0).inspect
            """, """
            [:numeric, false]
            [:trace, true]
            [:trace, :redefined]
            """ + "\n"),
        ("binding", """
            puts (-0.25).negative?(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :no_block
                end
                super(message)
              end
            end
            def invalid(value, mode)
              case mode
              when :one
                value.negative?(42) { :callee }
              when :keywords
                value.negative?(extra: 1) { :callee }
              else
                value.negative?(42, extra: 1) { :callee }
              end
            rescue ArgumentError => error
              puts error.class
            end
            invalid(0.0, :one) { :caller }
            invalid(-1.0, :keywords)
            invalid(1.0, :mixed) { :mixed_caller }
            """, """
            true
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            caller
            ArgumentError
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            no_block
            ArgumentError
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            mixed_caller
            ArgumentError
            """ + "\n")
    ];
}
