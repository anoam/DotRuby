using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatArgumentTests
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
        ("dispatch", """
            class Numeric
              def arg; :numeric; end
              def phase; :numeric; end
            end
            puts 1.0.arg(**{}) { raise "unexpected block" }, (-0.0).phase
            class Float
              def phase; :float; end
            end
            puts (-1.0).arg, (-0.0).angle, (-2.0).phase
            class ArgumentError
              def initialize(text)
                puts text.encoding.name, yield
                super(text)
              end
            end
            def check
              1.0.angle(1, k: 2) { :inner }
            rescue ArgumentError => error
              puts error.message
            end
            check { :outer }
            """, """
            0
            3.141592653589793
            3.141592653589793
            3.141592653589793
            float
            ASCII-8BIT
            inner
            wrong number of arguments (given 2, expected 0)
            """ + "\n"),
        ("lookup", """
            module Warning
              class << self
                def warn(*args); end
              end
            end
            module Other
              PI = :other
            end
            original = Math
            puts (-0.0).angle.equal?(Math::PI)
            module Math
              PI = []
            end
            Math = Other
            puts (-0.0).arg.equal?(original::PI), (-1.5).angle.equal?(original::PI)
            puts (-Float::INFINITY).phase.equal?(original::PI), (-1).arg, 0.0.phase
            class Float
              def arg; super; end
            end
            puts (-0.0).arg, (-1.5).arg, (-1.5).phase.equal?(original::PI)
            """, """
            true
            true
            true
            true
            3.141592653589793
            0
            0
            3.141592653589793
            true
            """ + "\n"),
        ("signs", """
            class Float
              def <(v); raise "unexpected comparison"; end
              def negative?; raise "unexpected predicate"; end
              def nan?; raise "unexpected predicate"; end
            end
            [0.0, -0.0, 0.25, -0.25, Float::INFINITY, -Float::INFINITY].each do |v|
              puts [v.arg, v.angle, v.phase, v.arg.class].inspect
            end
            [Float::NAN, -Float::NAN].each do |v|
              puts v.arg.equal?(v), v.angle.equal?(v), v.phase.equal?(v)
            end
            """, """
            [0, 0, 0, Integer]
            [3.141592653589793, 3.141592653589793, 3.141592653589793, Float]
            [0, 0, 0, Integer]
            [3.141592653589793, 3.141592653589793, 3.141592653589793, Float]
            [0, 0, 0, Integer]
            [3.141592653589793, 3.141592653589793, 3.141592653589793, Float]
            true
            true
            true
            true
            true
            true
            """ + "\n")
    ];
}
