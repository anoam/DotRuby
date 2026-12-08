using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericUnaryPlusTests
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
            class SampleNumber < Numeric
              def +(other); raise "unexpected addition"; end
              def coerce(other); raise "unexpected coercion"; end
            end
            nan = 0.0 / 0.0
            values = [SampleNumber.new, -1, 0, 2 ** 100, -34.56, -0.0, 0.0, nan]
            puts values.map { |value| (+value).equal?(value) }.inspect
            puts values.map { |value| value.+@.equal?(value) }.inspect
            puts [(1.0 / (+values[5])).infinite?, (1.0 / values[6].+@).infinite?, (+nan).nan?].inspect
            """, """
            [true, true, true, true, true, true, true, true]
            [true, true, true, true, true, true, true, true]
            [-1, 1, true]
            """ + "\n"),
        ("lookup", """
            class NumberWithPlus < Numeric
              def +(other); :binary; end
            end
            def unary(x)
              [+x, x.+@]
            end
            x = NumberWithPlus.new
            puts unary(x).map { |result| result.equal?(x) }.inspect
            module Wrapper
              def +@; [:wrapper, super]; end
            end
            Numeric.prepend(Wrapper)
            puts unary(x).map { |result| [result[0], result[1].equal?(x)] }.inspect
            class Numeric
              def +@; :numeric; end
            end
            puts [unary(x), unary(4), unary(1.0)].inspect
            class NumberWithPlus
              def +@; :child; end
            end
            puts [unary(x), x + 7].inspect
            """, """
            [true, true]
            [[:wrapper, true], [:wrapper, true]]
            [[[:wrapper, :numeric], [:wrapper, :numeric]], [[:wrapper, :numeric], [:wrapper, :numeric]], [[:wrapper, :numeric], [:wrapper, :numeric]]]
            [[:child, :child], :binary]
            """ + "\n"),
        ("arity", """
            class ArityNumber < Numeric; end
            x = ArityNumber.new
            puts x.+@(**{}) { raise "unexpected yield" }.equal?(x)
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
            def invalid(x, mixed)
              if mixed
                x.+@(1, key: 2) { :callee }
              else
                x.+@(key: 1)
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(x, true) { :caller }
            invalid(1, false) { :caller }
            """, """
            true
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
