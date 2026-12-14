using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericAbs2Tests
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
        ("products", """
            puts 0.abs2, (-13).abs2(**{}) { raise "unused" }
            puts (-(2 ** 80)).abs2 == 2 ** 160
            puts [(-2.5).abs2, (-0.0).abs2, Float::MIN.abs2].inspect
            puts Float::MAX.abs2.infinite?, (-Float::INFINITY).abs2.infinite?, Float::NAN.abs2.nan?
            """, """
            0
            169
            true
            [6.25, 0.0, 0.0]
            1
            1
            true
            """ + "\n"),
        ("dispatch", """
            def square(value)
              value.abs2 { raise "forwarded" }
            end
            class Scalar < Numeric
              def abs; raise "unused"; end
              def *(other)
                puts :multiply, other.equal?(self)
                yield
              rescue LocalJumpError
                self
              end
              private :*
            end
            s = Scalar.new
            puts square(s).equal?(s), square(3), square(1.5)
            class Integer
              def *(other); [:integer, other.equal?(self)]; end
              private :*
            end
            class Float
              def *(other); [:float, other.equal?(self)]; end
            end
            puts square(3).inspect, square(1.5).inspect
            class Scalar
              def *(other); raise "product error"; end
            end
            begin
              square(s)
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            multiply
            true
            true
            9
            2.25
            [:integer, true]
            [:float, true]
            product error
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :no_block
                end
                super(text)
              end
            end
            class WrongProduct < Numeric
              def *; raise "unused"; end
            end
            def check(*args)
              WrongProduct.new.abs2(*args) { :inner }
            rescue ArgumentError => error
              puts error.message
            end
            check(42, k: 3) { :outer }
            check { :outer }
            """, """
            ASCII-8BIT
            inner
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            inner
            wrong number of arguments (given 1, expected 0)
            """ + "\n")
    ];
}
