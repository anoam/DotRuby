using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatAdjacencyTests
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

    [Theory]
    [InlineData(0xfff0000000000042UL, 0xfff8000000000042UL, 0xfff8000000000042UL)]
    [InlineData(0x7ff0000000000001UL, 0x7ff8000000000001UL, 0x7ff8000000000001UL)]
    [InlineData(0x7ff8000000000036UL, 0x7ff8000000000036UL, 0x7ff8000000000036UL)]
    [InlineData(0xfff8000000000042UL, 0xfff8000000000042UL, 0xfff8000000000042UL)]
    [InlineData(0x8000000000000000UL, 0x8000000000000001UL, 0x0000000000000001UL)]
    [InlineData(0x0000000000000000UL, 0x8000000000000001UL, 0x0000000000000001UL)]
    [InlineData(0x8000000000000001UL, 0x8000000000000002UL, 0x8000000000000000UL)]
    [InlineData(0x0000000000000001UL, 0x0000000000000000UL, 0x0000000000000002UL)]
    [InlineData(0xfff0000000000000UL, 0xfff0000000000000UL, 0xffefffffffffffffUL)]
    [InlineData(0x7ff0000000000000UL, 0x7fefffffffffffffUL, 0x7ff0000000000000UL)]
    [InlineData(0xffefffffffffffffUL, 0xfff0000000000000UL, 0xffeffffffffffffeUL)]
    [InlineData(0x7fefffffffffffffUL, 0x7feffffffffffffeUL, 0x7ff0000000000000UL)]
    public void AdjacentBitsMatchPinnedNative(ulong inputBits, ulong previousBits, ulong nextBits)
    {
        var runtime = NumericNativeCases.WithFloatInput(inputBits);
        var previous = Assert.IsType<RubyFloat>(runtime.Execute("Input.prev_float"));
        var next = Assert.IsType<RubyFloat>(runtime.Execute("Input.next_float"));
        Assert.Equal(previousBits, BitConverter.DoubleToUInt64Bits(previous.Value));
        Assert.Equal(nextBits, BitConverter.DoubleToUInt64Bits(next.Value));
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("values", """
            inf = 1.0 / 0.0
            tiny = 5e-324
            max = 1.7976931348623157e308
            pairs = [
              [-inf, -inf], [-max, -inf], [inf, max], [max, 1.7976931348623155e308],
              [-1.0, -1.0000000000000002], [1.0, 0.9999999999999999],
              [2.2250738585072014e-308, 2.225073858507201e-308],
              [-2.225073858507201e-308, -2.2250738585072014e-308],
              [-0.0, -tiny], [0.0, -tiny], [-tiny, -1e-323]
            ]
            puts pairs.map { |pair| pair[0].prev_float == pair[1] }.inspect
            puts 1.0 / tiny.prev_float, (0.0 / 0.0).prev_float.nan?
            samples = [-max, -1.0, -tiny, tiny, 1.0, max]
            puts samples.map { |x| x.prev_float.next_float == x && x.next_float.prev_float == x }.inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true, true]
            Infinity
            true
            [true, true, true, true, true, true]
            """ + "\n"),
        ("dispatch", """
            def down(x)
              x.prev_float
            end
            class Numeric
              def prev_float; :ancestor; end
            end
            class Float
              def -(other); raise "unexpected subtraction"; end
              def <(other); raise "unexpected comparison"; end
              def nan?; raise "unexpected predicate"; end
              def to_f; raise "unexpected conversion"; end
            end
            puts [down(1), down(1.0), 1.0.next_float].inspect
            class Float
              def next_float; :up; end
            end
            module WrappedDown
              def prev_float; [:wrapper, super]; end
            end
            Float.prepend(WrappedDown)
            puts [down(1.0), 1.0.next_float].inspect
            class Float
              def prev_float; :down; end
            end
            puts [down(1.0), 1.0.next_float].inspect
            """, """
            [:ancestor, 0.9999999999999999, 1.0000000000000002]
            [[:wrapper, 0.9999999999999999], :up]
            [[:wrapper, :down], :up]
            """ + "\n"),
        ("arity", """
            puts 1.0.prev_float(**{}) { raise "unexpected yield" }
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
                1.0.prev_float(1, key: 2) { :callee }
              else
                1.0.prev_float(key: 1)
              end
            rescue ArgumentError => error
              puts error.message
            end
            invoke(true) { :caller }
            invoke(false) { :caller }
            """, """
            0.9999999999999999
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
