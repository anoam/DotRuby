using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatNextFloatTests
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
            inf = 1.0 / 0.0
            nan = 0.0 / 0.0
            max = 1.7976931348623157e308
            tiny = 5e-324
            pairs = [
              [-inf, -max], [-max, -1.7976931348623155e308],
              [-1.0, -0.9999999999999999], [1.0, 1.0000000000000002],
              [-2.2250738585072014e-308, -2.225073858507201e-308],
              [2.225073858507201e-308, 2.2250738585072014e-308],
              [-0.0, tiny], [0.0, tiny], [tiny, 1e-323], [max, inf], [inf, inf]
            ]
            puts pairs.map { |pair| pair[0].next_float == pair[1] }.inspect
            puts 1.0 / (-tiny).next_float, nan.next_float.nan?
            """, """
            [true, true, true, true, true, true, true, true, true, true, true]
            -Infinity
            true
            """ + "\n"),
        ("dispatch", """
            def step(x)
              x.next_float
            end
            class Numeric
              def next_float; :ancestor; end
            end
            class Float
              def +(other); raise "unexpected addition"; end
              def >(other); raise "unexpected comparison"; end
              def nan?; raise "unexpected predicate"; end
              def to_f; raise "unexpected conversion"; end
            end
            puts [step(1), step(1.0)].inspect
            module WrappedStep
              def next_float; [:wrapper, super]; end
            end
            Float.prepend(WrappedStep)
            puts step(1.0).inspect
            class Float
              def next_float; :replacement; end
            end
            puts step(1.0).inspect
            """, """
            [:ancestor, 1.0000000000000002]
            [:wrapper, 1.0000000000000002]
            [:wrapper, :replacement]
            """ + "\n"),
        ("arity", """
            puts 1.0.next_float(**{}) { raise "unexpected yield" }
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
            def invoke(mixed)
              if mixed
                1.0.next_float(1, key: 2) { :callee }
              else
                1.0.next_float(key: 1)
              end
            rescue ArgumentError => error
              puts error.message
            end
            invoke(true) { :caller }
            invoke(false) { :caller }
            """, """
            1.0000000000000002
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
