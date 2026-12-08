using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericRealPredicateTests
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
        ("inherited", """
            class UncooperativeNumber < Numeric
              def real; raise "unexpected real"; end
              def to_f; raise "unexpected conversion"; end
            end
            values = [Numeric.new, UncooperativeNumber.new, -1, 0, 2 ** 100, -0.0, 0.125,
                      1.0 / 0.0, -1.0 / 0.0, 0.0 / 0.0]
            puts values.map { |value| value.real?.equal?(true) }.inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true]
            """ + "\n"),
        ("lookup", """
            class RealProbe < Numeric; end
            def predicates(values)
              values.map { |value| value.real? }
            end
            values = [RealProbe.new, -3, 0.5]
            puts predicates(values).inspect
            module PredicateWrapper
              def real?; [:wrapper, super]; end
            end
            Numeric.prepend(PredicateWrapper)
            puts predicates(values).inspect
            class Numeric
              def real?; :ancestor; end
            end
            puts predicates(values).inspect
            class RealProbe
              def real?; false; end
            end
            puts predicates(values).inspect
            puts values.map { |value| value.real.equal?(value) }.inspect
            """, """
            [true, true, true]
            [[:wrapper, true], [:wrapper, true], [:wrapper, true]]
            [[:wrapper, :ancestor], [:wrapper, :ancestor], [:wrapper, :ancestor]]
            [false, [:wrapper, :ancestor], [:wrapper, :ancestor]]
            [true, true, true]
            """ + "\n"),
        ("arguments", """
            puts 4.real?(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("observed")
              end
            end
            def invalid(value, kind)
              if kind == :mixed
                value.real?(3, key: 4) { :callee }
              else
                value.real?(key: 4) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(Numeric.new, :mixed) { :caller }
            invalid(-0.0, :keyword)
            """, """
            true
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            caller
            observed
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            absent
            observed
            """ + "\n")
    ];
}
