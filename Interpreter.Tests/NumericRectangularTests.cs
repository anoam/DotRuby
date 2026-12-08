using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericRectangularTests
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
        ("components", """
            class RectNumber < Numeric
              def real; raise "unexpected real"; end
              def imaginary; raise "unexpected imaginary"; end
              def imag; raise "unexpected imag"; end
            end
            def original_parts?(pair, value)
              pair.class.equal?(Array) && pair.size == 2 && pair[0].equal?(value) && pair[1].equal?(0)
            end
            values = [Numeric.new, RectNumber.new, -20, 2 ** 100, -(2 ** 100), 398.72,
                      -0.0, 0.0, -1.0 / 0.0, 1.0 / 0.0, 0.0 / 0.0]
            puts values.map { |value| original_parts?(value.rectangular, value) }.inspect
            puts values.map { |value| original_parts?(value.rect, value) }.inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true, true]
            [true, true, true, true, true, true, true, true, true, true, true]
            """ + "\n"),
        ("mutation", """
            class Array
              class << self
                def new(*args); raise "unexpected Array.new"; end
              end
              def initialize(*args); raise "unexpected Array#initialize"; end
            end
            value = -3
            first = value.rectangular
            second = value.rect
            puts [first.equal?(second), first.equal?(value.rectangular), second.equal?(value.rect)].inspect
            first[0] = :changed
            first << :extra
            puts [first, second, value.rectangular, value.rect].inspect
            second.clear
            puts [first, second, value.rectangular, value.rect].inspect
            """, """
            [false, false, false]
            [[:changed, 0, :extra], [-3, 0], [-3, 0], [-3, 0]]
            [[:changed, 0, :extra], [], [-3, 0], [-3, 0]]
            """ + "\n"),
        ("lookup", """
            def parts(value)
              [value.rectangular, value.rect]
            end
            module RectWrapper
              def rectangular; [:long, super]; end
              def rect; [:short, super]; end
            end
            Numeric.prepend(RectWrapper)
            puts parts(3).inspect
            class Numeric
              def rectangular; :replaced_long; end
            end
            puts parts(3).inspect
            class RectNumber < Numeric
              private :rect
              def inherited_rect; rect; end
            end
            value = RectNumber.new
            begin
              value.rect
            rescue NoMethodError
              puts :private_short
            end
            puts [value.inherited_rect[1][0].equal?(value), value.rectangular].inspect
            class Numeric
              def rect; :replaced_short; end
            end
            puts parts(3).inspect
            class RectNumber
              def rect; :own; end
            end
            puts parts(value).inspect
            """, """
            [[:long, [3, 0]], [:short, [3, 0]]]
            [[:long, :replaced_long], [:short, [3, 0]]]
            private_short
            [true, [:long, :replaced_long]]
            [[:long, :replaced_long], [:short, :replaced_short]]
            [[:long, :replaced_long], :own]
            """ + "\n"),
        ("arguments", """
            puts 4.rectangular(**{}) { raise "unexpected yield" }.inspect
            puts 4.rect(**{}) { raise "unexpected yield" }.inspect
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
            def invalid(value, short)
              if short
                value.rect(1, k: 2) { :callee }
              else
                value.rectangular(k: 2)
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(0.5, true) { :caller }
            invalid(-3, false) { :caller }
            """, """
            [4, 0]
            [4, 0]
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            absent
            observed
            """ + "\n")
    ];
}
