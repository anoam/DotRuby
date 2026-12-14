using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatMachineConstantsTests
{
    [Theory]
    [InlineData("Float::MIN", 0x0010000000000000UL)]
    [InlineData("Float::MAX", 0x7fefffffffffffffUL)]
    [InlineData("Float::EPSILON", 0x3cb0000000000000UL)]
    public void StoredValueAndNeighborsMatchPinnedNative(string source, ulong bits)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var value = Assert.IsType<RubyFloat>(runtime.Execute(source));
        Assert.Same(value, runtime.Execute(source));
        Assert.Equal(bits, BitConverter.DoubleToUInt64Bits(value.Value));
        var previous = Assert.IsType<RubyFloat>(runtime.Execute(source + ".prev_float"));
        var next = Assert.IsType<RubyFloat>(runtime.Execute(source + ".next_float"));
        Assert.Equal(bits - 1, BitConverter.DoubleToUInt64Bits(previous.Value));
        Assert.Equal(bits + 1, BitConverter.DoubleToUInt64Bits(next.Value));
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
        ("model", """
            class MachineFloat < Float
            end
            values = [Float::RADIX, Float::MANT_DIG, Float::DIG, Float::MIN_EXP, Float::MAX_EXP, Float::MIN_10_EXP, Float::MAX_10_EXP]
            puts values.inspect
            puts values.map { |value| value.class }.inspect
            puts MachineFloat::RADIX, MachineFloat::MIN.equal?(Float::MIN)
            begin
              puts Float::ROUNDS
            rescue NameError
              puts :missing
            end
            """, """
            [2, 53, 15, -1021, 1024, -307, 308]
            [Integer, Integer, Integer, Integer, Integer, Integer, Integer]
            2
            true
            missing
            """ + "\n"),
        ("bounds", """
            min = Float::MIN
            max = Float::MAX
            eps = Float::EPSILON
            puts [min.class, max.class, eps.class].inspect
            puts [min.prev_float > 0.0, min.prev_float.next_float == min, min.next_float > min].inspect
            puts [max.finite?, max.prev_float < max, max.next_float == Float::INFINITY].inspect
            puts [1.0 + eps == 1.0.next_float, 1.0 + eps / 2.0 == 1.0].inspect
            """, """
            [Float, Float, Float]
            [true, true, true]
            [true, true, true]
            [true, true]
            """ + "\n")
    ];
}
