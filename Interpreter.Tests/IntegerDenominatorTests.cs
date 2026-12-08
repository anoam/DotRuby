using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerDenominatorTests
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
            edge = 2 ** 62
            values = [20, -2709, 99999999 ** 99, -(99999 ** 621), 0, 1, -edge - 1, -edge, edge - 1, edge]
            puts values.map { |value| value.denominator.equal?(1) }.inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true]
            """ + "\n"),
        ("lookup", """
            class Numeric
              def denominator; :ancestor; end
            end
            class FractionProbe < Numeric; end
            class Integer
              def numerator; raise "unexpected numerator"; end
              def to_i; raise "unexpected conversion"; end
            end
            def part(value)
              value.denominator
            end
            value = -(2 ** 100)
            puts [part(FractionProbe.new), part(value)].inspect
            module FractionWrapper
              def denominator; [:wrapped, super]; end
            end
            Integer.prepend(FractionWrapper)
            puts part(value).inspect
            class Integer
              def denominator; :replacement; end
            end
            puts part(value).inspect
            """, """
            [:ancestor, 1]
            [:wrapped, 1]
            [:wrapped, :replacement]
            """ + "\n"),
        ("arity", """
            puts 42.denominator(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("caught")
              end
            end
            def invalid(positional)
              if positional
                42.denominator(1, k: 2) { :callee }
              else
                42.denominator(k: 2) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(true) { :caller }
            invalid(false)
            """, """
            1
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            caught
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            absent
            caught
            """ + "\n")
    ];
}
