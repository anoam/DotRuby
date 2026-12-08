using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatAbsTests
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
    [InlineData(0xfff0000000000042UL, 0x7ff0000000000042UL)]
    [InlineData(0x7ff0000000000001UL, 0x7ff0000000000001UL)]
    [InlineData(0xfff8000000000042UL, 0x7ff8000000000042UL)]
    [InlineData(0x7ff8000000000036UL, 0x7ff8000000000036UL)]
    [InlineData(0x8000000000000000UL, 0x0000000000000000UL)]
    [InlineData(0x8000000000000001UL, 0x0000000000000001UL)]
    [InlineData(0xfff0000000000000UL, 0x7ff0000000000000UL)]
    public void ResultBitsMatchPinnedNative(ulong inputBits, ulong expected)
    {
        var runtime = NumericNativeCases.WithFloatInput(inputBits);
        var absolute = Assert.IsType<RubyFloat>(runtime.Execute("Input.abs"));
        var magnitude = Assert.IsType<RubyFloat>(runtime.Execute("Input.magnitude"));
        Assert.Equal(expected, BitConverter.DoubleToUInt64Bits(absolute.Value));
        Assert.Equal(expected, BitConverter.DoubleToUInt64Bits(magnitude.Value));
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("values", """
            inf = 1.0 / 0.0
            tiny = 5e-324
            max = 1.7976931348623157e308
            [[-99.1, 99.1], [4.5, 4.5], [-tiny, tiny], [-max, max], [-inf, inf], [inf, inf]].each do |pair|
              x = pair[0]
              puts [x.abs.class == Float, x.abs == pair[1], x.magnitude == pair[1]].inspect
            end
            [-0.0, 0.0].each do |x|
              puts [1.0 / x.abs, 1.0 / x.magnitude, 1.0 / x].inspect
            end
            nan = 0.0 / 0.0
            puts [nan.abs.nan?, nan.magnitude.nan?].inspect
            """, """
            [true, true, true]
            [true, true, true]
            [true, true, true]
            [true, true, true]
            [true, true, true]
            [true, true, true]
            [Infinity, Infinity, -Infinity]
            [Infinity, Infinity, Infinity]
            [true, true]
            """ + "\n"),
        ("identity", """
            [3.5, 0.0, -0.0, 5e-324, 1.7976931348623157e308, 1.0 / 0.0, 0.0 / 0.0].each do |x|
              a = x.abs
              b = x.magnitude
              puts [a.equal?(x), b.equal?(x), a.equal?(x.abs), b.equal?(x.magnitude), a.equal?(b)].inspect
            end
            """, """
            [true, true, true, true, true]
            [true, true, true, true, true]
            [false, false, true, true, true]
            [false, false, false, false, false]
            [false, false, false, false, false]
            [false, false, false, false, false]
            [false, false, false, false, false]
            """ + "\n"),
        ("lookup", """
            def read_abs(x)
              x.abs
            end
            def read_magnitude(x)
              x.magnitude
            end
            x = -2.5
            class Numeric
              def abs; :ancestor_abs; end
              def magnitude; :ancestor_magnitude; end
            end
            class Float
              def -@; raise "negation"; end
              def <(other); raise "comparison"; end
              def to_f; raise "conversion"; end
            end
            puts [read_abs(x), read_magnitude(x)].inspect
            class Float
              def abs; :new_abs; end
            end
            module WrappedMagnitude
              def magnitude; [:wrap, super]; end
            end
            Float.prepend(WrappedMagnitude)
            puts [read_abs(x), read_magnitude(x)].inspect
            class Float
              def magnitude; :new_magnitude; end
            end
            puts [read_abs(x), read_magnitude(x)].inspect
            """, """
            [2.5, 2.5]
            [:new_abs, [:wrap, 2.5]]
            [:new_abs, [:wrap, :new_magnitude]]
            """ + "\n"),
        ("arguments", """
            x = -2.0
            puts x.abs(**{}) { raise "yield" }, x.magnitude(**{}) { raise "yield" }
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
            def attempt(x, short)
              if short
                x.abs(1, k: 2) { :callee }
              else
                x.magnitude(k: 2) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            attempt(x, true) { :caller }
            attempt(x, false)
            """, """
            2.0
            2.0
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
