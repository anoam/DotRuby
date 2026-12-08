using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericRealTests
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
            class RealNumber < Numeric
              def to_f; raise "unexpected conversion"; end
              def real?; raise "unexpected predicate"; end
            end
            values = [Numeric.new, RealNumber.new, -20, 2 ** 100, -(2 ** 100), 398.72,
                      -0.0, 0.0, -1.0 / 0.0, 1.0 / 0.0, 0.0 / 0.0]
            puts values.map { |value| value.real.equal?(value) }.inspect
            puts [(1.0 / values[6].real).infinite?, (1.0 / values[7].real).infinite?, values[10].real.nan?].inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true, true]
            [-1, 1, true]
            """ + "\n"),
        ("lookup", """
            class RealNumber < Numeric; end
            def parts(values)
              values.map { |value| value.real }
            end
            values = [RealNumber.new, 3, 0.5]
            module RealWrapper
              def real; [:wrapped, super.equal?(self)]; end
            end
            Numeric.prepend(RealWrapper)
            puts parts(values).inspect
            class Numeric
              def real; :replacement; end
            end
            puts parts(values).inspect
            class RealNumber
              def real; :subclass; end
            end
            puts parts(values).inspect
            """, """
            [[:wrapped, true], [:wrapped, true], [:wrapped, true]]
            [[:wrapped, false], [:wrapped, false], [:wrapped, false]]
            [:subclass, [:wrapped, false], [:wrapped, false]]
            """ + "\n"),
        ("arity", """
            class RealNumber < Numeric; end
            value = RealNumber.new
            puts value.real(**{}) { raise "unexpected yield" }.equal?(value)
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
            def invalid(value, positional)
              if positional
                value.real(1, k: 2) { :callee }
              else
                value.real(k: 2)
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(value, true) { :caller }
            invalid(-1, false) { :caller }
            invalid(-0.0, true)
            """, """
            true
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            absent
            observed
            """ + "\n")
    ];
}
