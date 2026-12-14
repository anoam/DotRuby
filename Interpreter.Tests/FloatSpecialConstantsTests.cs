using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatSpecialConstantsTests
{
    [Theory]
    [InlineData("Float::NAN", 0x7ff8000000000000UL)]
    [InlineData("Float::INFINITY", 0x7ff0000000000000UL)]
    public void StoredBitsMatchPinnedNative(string source, ulong expected)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var value = Assert.IsType<RubyFloat>(runtime.Execute(source));
        Assert.Equal(expected, BitConverter.DoubleToUInt64Bits(value.Value));
        Assert.Same(value, runtime.Execute(source));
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
        ("special", """
            nan = Float::NAN
            inf = Float::INFINITY
            puts [nan.class, nan.nan?, nan.infinite?, nan.finite?, nan == nan].inspect
            puts [inf.class, inf.nan?, inf.infinite?, inf.positive?, inf.finite?].inspect
            puts [(-inf).infinite?, (-inf).negative?, inf == 1.0 / 0.0].inspect
            puts [nan.equal?(Float::NAN), inf.equal?(Float::INFINITY)].inspect
            """, """
            [Float, true, nil, false, false]
            [Float, false, 1, true, false]
            [-1, true, true]
            [true, true]
            """ + "\n"),
        ("inheritance", """
            class SpecialFloat < Float
            end
            puts SpecialFloat::NAN.equal?(Float::NAN)
            puts SpecialFloat::INFINITY.equal?(Float::INFINITY)
            class SpecialFloat
              NAN = :shadow
            end
            puts SpecialFloat::NAN, Float::NAN.nan?
            begin
              puts Numeric::INFINITY
            rescue NameError
              puts :missing
            end
            """, "true\ntrue\nshadow\ntrue\nmissing\n")
    ];
}
