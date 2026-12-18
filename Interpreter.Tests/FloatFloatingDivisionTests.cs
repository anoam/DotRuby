using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatFloatingDivisionTests
{
    [Theory]
    [InlineData("0.0 / 0.0")]
    [InlineData("(-0.0).quo(-0.0)")]
    [InlineData("0.0.fdiv(0)")]
    public void ZeroOverZeroReturnsTheNativeQuietNaN(string source)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var value = Assert.IsType<RubyFloat>(runtime.Execute(source));
        Assert.Equal(0x7ff8000000000000UL, BitConverter.DoubleToUInt64Bits(value.Value));
    }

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
        ("dispatch", """
            class Operand
              def coerce(x)
                puts x
                [self, :coerced]
              end
              def /(value)
                yield
              rescue LocalJumpError
                value
              end
              private :coerce
              private :/
            end
            puts 4.5.quo(Operand.new) { raise }, 6.0.fdiv(Operand.new) { raise }
            class Float
              def /(other)
                yield
              rescue LocalJumpError
                [self, other]
              end
              private :/
            end
            puts 3.5.quo(:first) { raise }.inspect, 4.0.fdiv(:second) { raise }.inspect
            class Float
              def quo(x); yield x; end
            end
            puts 1.0.quo(:new) { |x| x }, 1.0.fdiv(2).inspect
            """, """
            4.5
            6.0
            coerced
            coerced
            [3.5, :first]
            [4.0, :second]
            new
            [1.0, 2]
            """ + "\n"),
        ("errors", """
            class Broken
              def coerce(x); [x]; end
            end
            class Failure
              def coerce(x); raise "callback"; end
            end
            [nil, Broken.new, Failure.new].each do |other|
              begin
                2.0.quo(other)
              rescue => e
                puts e.class, e.message
              end
            end
            begin
              1.0.fdiv
            rescue ArgumentError => e
              puts e.message
            end
            begin
              1.0.quo(1, 2)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            TypeError
            nil can't be coerced into Float
            TypeError
            coerce must return [x, y]
            RuntimeError
            callback
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("quotients", """
            puts 8.9.quo(7) == 1.2714285714285716
            puts 8.9.fdiv(9999999999999 ** 9) == 8.900000000008011e-117
            puts 2827.22.quo(872.111111) == 3.2418116961704433
            puts 74620.09.fdiv(Rational(2, 3)) == 111930.135
            puts 1.5.quo(Rational(3, 4)) { raise }.class
            puts 3.0.fdiv(2) { raise } == 1.5
            [0, 0.0, -0.0, Rational(0)].each do |z|
              puts [1.0.quo(z).infinite?, (-1.0).fdiv(z).infinite?, 0.0.fdiv(z).nan?].inspect
            end
            puts (1.0 / 1.0.quo(-Float::INFINITY)).infinite?
            puts (1.0 / (-0.0).fdiv(-2)).infinite?, 2.0.quo(Float::NAN).nan?
            """, """
            true
            true
            true
            true
            Float
            true
            [1, -1, true]
            [1, -1, true]
            [-1, 1, true]
            [1, -1, true]
            -1
            1
            true
            """ + "\n"),
        ("recursion", """
            class Divisor
              def to_s; "d"; end
              def divide(x)
                puts :divide
                return :retry if @done
                if @entered
                  @done = true
                  return x.quo(self)
                end
                @entered = true
                x.fdiv(self)
              end
            end
            class Float
              def /(other); other.divide(self); end
            end
            d = Divisor.new
            begin
              puts 3.0.quo(d)
            rescue NameError => e
              puts e.class, e.message, e.message.encoding.name
            end
            puts 3.0.quo(d)
            """, """
            divide
            divide
            NameError
            3.0/d
            ASCII-8BIT
            divide
            retry
            """ + "\n")
    ];
}
