using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatNanTests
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
            nan = 0.0 / 0.0
            values = [nan, -nan, 1.0 / 0.0, -1.0 / 0.0, -0.0, 0.0, -1.5, 5e-324, -5e-324,
                      1.7976931348623157e308, -1.7976931348623157e308]
            class Float
              def ==(other); raise "unexpected comparison"; end
              def finite?; raise "unexpected finite?"; end
              def infinite?; raise "unexpected infinite?"; end
              def to_f; raise "unexpected conversion"; end
            end
            puts values.map { |value| value.nan? }.inspect
            """, "[true, true, false, false, false, false, false, false, false, false, false]\n"),
        ("dispatch", """
            def classify(x)
              x.nan?
            end
            class Numeric
              def nan?; :ancestor; end
            end
            nan = 0.0 / 0.0
            puts [classify(1), classify(2.0), classify(nan)].inspect
            module WrappedFloat
              def nan?; [:wrapper, super]; end
            end
            Float.prepend(WrappedFloat)
            puts classify(nan).inspect
            class Float
              def nan?; :replacement; end
            end
            puts classify(nan).inspect
            """, """
            [:ancestor, false, true]
            [:wrapper, true]
            [:wrapper, :replacement]
            """ + "\n"),
        ("arity", """
            puts 1.0.nan?(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("observed")
              end
            end
            def invoke(mixed)
              if mixed
                1.0.nan?(1, key: 2) { :callee }
              else
                0.0.nan?(key: 1)
              end
            rescue ArgumentError => error
              puts error.message
            end
            invoke(true) { :caller }
            invoke(false) { :caller }
            """, """
            false
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            observed
            """ + "\n")
    ];
}
