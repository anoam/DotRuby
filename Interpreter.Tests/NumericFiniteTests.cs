using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericFiniteTests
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
        ("01-values", """
            class SampleNumber < Numeric
              def infinite?; raise "infinite? called"; end
              def to_f; raise "to_f called"; end
            end
            puts [Numeric.new, SampleNumber.new, 0, -1, 2 ** 1000, -(2 ** 1000)].map { |x| x.finite? }.inspect
            class Float
              def infinite?; raise "infinite? called"; end
              def to_f; raise "to_f called"; end
            end
            values = [0.0, -0.0, 5e-324, -5e-324, 1.7976931348623157e308, -1.7976931348623157e308,
                      0.0 / 0.0, 1.0 / 0.0, -1.0 / 0.0]
            puts values.map { |x| x.finite? }.inspect
            """, """
            [true, true, true, true, true, true]
            [true, true, true, true, true, true, false, false, false]
            """ + "\n"),
        ("02-dispatch", """
            class SampleNumber < Numeric; end
            def classify
              [SampleNumber.new, 3, 0.25, 1.0 / 0.0].map { |x| x.finite? }
            end
            puts classify.inspect
            module WrappedNumeric
              def finite?; [:numeric, super]; end
            end
            Numeric.prepend(WrappedNumeric)
            puts classify.inspect
            module WrappedFloat
              def finite?; [:float, super]; end
            end
            Float.prepend(WrappedFloat)
            puts classify.inspect
            class Numeric
              def finite?; :replaced; end
            end
            puts classify.inspect
            class SampleNumber
              def finite?; [:sample, super]; end
            end
            puts classify.inspect
            """, """
            [true, true, true, false]
            [[:numeric, true], [:numeric, true], true, false]
            [[:numeric, true], [:numeric, true], [:float, true], [:float, false]]
            [[:numeric, :replaced], [:numeric, :replaced], [:float, true], [:float, false]]
            [[:sample, [:numeric, :replaced]], [:numeric, :replaced], [:float, true], [:float, false]]
            """ + "\n"),
        ("03-binding", """
            class SampleNumber < Numeric; end
            puts [SampleNumber.new.finite?(**{}) { raise "unused" }, 0.25.finite? { raise "unused" }].inspect
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("custom")
              end
            end
            def classify(value)
              value.finite?(1, key: 2) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            def classify_without_block(value)
              value.finite?(key: 2)
            rescue ArgumentError => error
              puts error.message
            end
            classify(SampleNumber.new) { :caller }
            classify(1)
            classify(0.5) { :caller }
            classify_without_block(1) { :caller }
            classify_without_block(0.5) { :caller }
            """, """
            [true, true]
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            custom
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            no block
            custom
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            caller
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            custom
            """ + "\n")
    ];
}
