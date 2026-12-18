using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NilToArrayTests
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
        ("arity", """
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name, yield
                super
              end
            end
            def wrong_arity
              begin
                nil.to_a(1, 2) { :callee }
              rescue ArgumentError => error
                puts error.class
              end
              begin
                nil.to_a(key: 1) { :callee }
              rescue ArgumentError => error
                puts error.class
              end
            end
            wrong_arity { :caller }
            """, """
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            callee
            ArgumentError
            """ + "\n"),
        ("dispatch", """
            class Array
              class << self
                def new
                  raise "Array.new"
                end
              end
              def initialize
                raise "Array#initialize"
              end
            end
            def convert
              nil.to_a { :from_block }
            end
            puts convert.inspect
            class NilClass
              def to_a
                [:override, yield]
              end
            end
            puts convert.inspect, Array.try_convert(nil).nil?
            """, """
            []
            [:override, :from_block]
            true
            """ + "\n"),
        ("fresh", """
            puts nil.respond_to?(:to_a), nil.respond_to?(:to_ary), Array.try_convert(nil).nil?
            first = nil.to_a { raise "unexpected yield" }
            second = nil.to_a(**{})
            puts first.class, first.inspect, first.equal?(second)
            first << :left
            second << :right
            puts first.inspect, second.inspect, nil.to_a.inspect
            """, """
            true
            false
            true
            Array
            []
            false
            [:left]
            [:right]
            []
            """ + "\n")
    ];
}
