using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerNumeratorTests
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
        ("identity", """
            edge = 2 ** 62
            huge = 99999999999999 ** 99
            values = [0, -7, 7, -edge - 1, -edge, edge - 1, edge, -huge, huge]
            puts values.map { |value| value.numerator.equal?(value) }.inspect
            puts [(-7).numerator, 0.numerator, 7.numerator, huge.numerator.equal?(99999999999999 ** 99)].inspect
            """, """
            [true, true, true, true, true, true, true, true, true]
            [-7, 0, 7, false]
            """ + "\n"),
        ("lookup", """
            class Numeric
              def numerator; :ancestor; end
            end
            class SampleNumber < Numeric; end
            class Integer
              def ord; raise "unexpected ord"; end
              def to_i; raise "unexpected to_i"; end
            end
            def part(value)
              value.numerator
            end
            n = -(2 ** 100)
            puts [part(SampleNumber.new), part(n).equal?(n)].inspect
            module FractionWrapper
              def numerator; [:wrapped, super]; end
            end
            Integer.prepend(FractionWrapper)
            pair = part(n)
            puts [pair[0], pair[1].equal?(n)].inspect
            class Integer
              def numerator; :replaced; end
            end
            puts part(n).inspect
            """, """
            [:ancestor, true]
            [:wrapped, true]
            [:wrapped, :replaced]
            """ + "\n"),
        ("arity", """
            puts 4.numerator(**{}) { raise "unexpected yield" }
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
                7.numerator(1, k: 2) { :callee }
              else
                7.numerator(k: 2) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(true) { :caller }
            invalid(false)
            """, """
            4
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
