using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerOrdTests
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
            huge = 2 ** 130
            values = [0, -10, 20, -edge - 1, -edge, edge - 1, edge, -huge, huge]
            puts values.map { |value| value.ord.equal?(value) }.inspect
            puts [huge.ord.equal?(2 ** 130), (-10).ord, 20.ord].inspect
            """, """
            [true, true, true, true, true, true, true, true, true]
            [false, -10, 20]
            """ + "\n"),
        ("lookup", """
            def ordinal(value)
              value.ord
            end
            class Numeric
              def ord; :ancestor; end
            end
            class Integer
              def to_i; raise "unexpected to_i"; end
              def to_int; raise "unexpected to_int"; end
            end
            big = 2 ** 100
            puts [ordinal(1.0), ordinal(big).equal?(big)].inspect
            module Wrapper
              def ord; [:wrapped, super]; end
            end
            Integer.prepend(Wrapper)
            pair = ordinal(big)
            puts [pair[0], pair[1].equal?(big)].inspect
            class Integer
              def ord; :replacement; end
            end
            puts ordinal(big).inspect
            """, """
            [:ancestor, true]
            [:wrapped, true]
            [:wrapped, :replacement]
            """ + "\n"),
        ("arity", """
            puts (-3).ord(**{}) { raise "unexpected yield" }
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
            def invalid(mixed)
              if mixed
                5.ord(1, k: 2) { :callee }
              else
                5.ord(k: 2) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(true) { :caller }
            invalid(false)
            """, """
            -3
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            observed
            """ + "\n")
    ];
}
