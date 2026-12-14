using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class MathRealConstantsTests
{
    [Theory]
    [InlineData("Math::PI", 0x400921fb54442d18UL)]
    [InlineData("Math::E", 0x4005bf0a8b145769UL)]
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
        ("inclusion", """
            class Angles
              include Math
              def values
                [PI, E]
              end
            end
            puts Angles::PI.equal?(Math::PI), Angles::E.equal?(Math::E)
            puts Angles.new.values
            class Angles
              PI = :local
            end
            puts Angles.new.values, Math::PI
            """, """
            true
            true
            3.141592653589793
            2.718281828459045
            local
            2.718281828459045
            3.141592653589793
            """ + "\n"),
        ("values", """
            e = Math::E
            pi = Math::PI
            puts e.class, pi.class, e, pi
            puts defined?(Math::PI), defined?(Math::E)
            puts pi.equal?(Math::PI), e.equal?(Math::E)
            puts defined?(PI).nil?, defined?(E).nil?
            begin
              Integer.sqrt(-1)
            rescue Math::DomainError => error
              puts error.class, error.is_a?(StandardError)
            end
            """, """
            Float
            Float
            2.718281828459045
            3.141592653589793
            constant
            constant
            true
            true
            true
            true
            Math::DomainError
            true
            """ + "\n")
    ];
}
