using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NilToHashTests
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
            def convert_with_arguments
              begin
                nil.to_h(1, 2) { :positional }
              rescue ArgumentError => error
                puts error.class
              end
              begin
                nil.to_h(key: 1) { :keyword }
              rescue ArgumentError => error
                puts error.class
              end
            end
            convert_with_arguments { :caller }
            """, """
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            positional
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            keyword
            ArgumentError
            """ + "\n"),
        ("dispatch", """
            class Hash
              class << self
                def new
                  raise "Hash.new"
                end
              end
              def initialize
                raise "Hash#initialize"
              end
            end
            def convert
              nil.to_h { :value }
            end
            puts convert.inspect
            class NilClass
              def to_h
                {key: yield}
              end
            end
            puts convert[:key], Hash.try_convert(nil).nil?
            """, """
            {}
            value
            true
            """ + "\n"),
        ("fresh", """
            puts nil.respond_to?(:to_h), nil.respond_to?(:to_hash), Hash.try_convert(nil).nil?
            first = nil.to_h { raise "unexpected yield" }
            puts first.class, first.inspect, first.default.inspect, first[:missing].inspect
            first.default = :absent
            first.compare_by_identity
            first[:a] = 1
            second = nil.to_h(**{})
            puts first.equal?(second), second.empty?, second.default.inspect, second.compare_by_identity?
            second["b"] = 2
            puts first[:a], first["b"], second[:a].inspect, second["b"], nil.to_h.inspect
            """, """
            true
            false
            true
            Hash
            {}
            nil
            nil
            false
            true
            nil
            false
            1
            absent
            nil
            2
            {}
            """ + "\n")
    ];
}
