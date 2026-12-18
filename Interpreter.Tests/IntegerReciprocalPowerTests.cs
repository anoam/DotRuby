using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerReciprocalPowerTests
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
        ("signed", """
            wide = 2 ** 80
            [2, -3, -(2 ** 62), wide, -wide].each do |base|
              [-1, -2, -3].each do |n|
                v = base.**(n) { raise "unexpected yield" }
                puts [v.inspect, v.denominator.equal?(base)].inspect
              end
            end
            v = 2 ** -52
            puts v.class, v.frozen?, v.equal?(2 ** -52), v.inspect
            """, """
            ["(1/2)", true]
            ["(1/4)", false]
            ["(1/8)", false]
            ["(-1/3)", false]
            ["(1/9)", false]
            ["(-1/27)", false]
            ["(-1/4611686018427387904)", false]
            ["(1/21267647932558653966460912964485513216)", false]
            ["(-1/98079714615416886934934209737619787751599303819750539264)", false]
            ["(1/1208925819614629174706176)", true]
            ["(1/1461501637330902918203684832716283019655932542976)", false]
            ["(1/1766847064778384329583297500742918515827483896875618958121606201292619776)", false]
            ["(-1/1208925819614629174706176)", false]
            ["(1/1461501637330902918203684832716283019655932542976)", false]
            ["(-1/1766847064778384329583297500742918515827483896875618958121606201292619776)", false]
            Rational
            true
            false
            (1/4503599627370496)
            """ + "\n"),
        ("boundary", """
            module Warning
              class << self
                def warn(msg)
                  puts :warning
                end
              end
            end
            base = 2 ** 127
            puts (base ** -262144).denominator.bit_length
            puts (base ** -262145).class
            puts (2 ** -20000000).denominator.bit_length
            puts (2 ** -40000000).class
            """, """
            33292289
            warning
            Float
            20000001
            warning
            Float
            """ + "\n"),
        ("overflow", """
            module Warning
              class << self
                def warn(msg)
                  puts :warning
                end
              end
            end
            wide = 2 ** 80
            [-2, wide, -wide].each do |x|
              [-(2 ** 40) - 1, -(2 ** 53) - 1, -(2 ** 62), -wide].each do |n|
                v = x ** n
                puts [v.class, (1.0 / v).infinite?].inspect
              end
            end
            module Warning
              class << self
                def warn(msg)
                  raise "interrupted"
                end
              end
            end
            begin
              2 ** (-2 ** 40)
            rescue StandardError => e
              puts e.message
            end
            """, """
            warning
            [Float, 1]
            warning
            [Float, 1]
            warning
            [Float, 1]
            warning
            [Float, 1]
            warning
            [Float, 1]
            warning
            [Float, 1]
            warning
            [Float, 1]
            warning
            [Float, 1]
            warning
            [Float, -1]
            warning
            [Float, 1]
            warning
            [Float, 1]
            warning
            [Float, 1]
            interrupted
            """ + "\n"),
        ("dispatch", """
            def invoke(*args)
              puts (-3).**(*args) { :callee }.inspect
            rescue StandardError => e
              puts e.class, e.message
            end
            invoke
            invoke(-2, -3)
            module Kernel
              def Rational(a, b)
                raise "unexpected conversion"
              end
            end
            class Integer
              def *(other); raise "unexpected multiply"; end
              def /(other); raise "unexpected divide"; end
              def odd?; raise "unexpected parity"; end
            end
            invoke(-3)
            class Integer
              def **(n); yield; end
            end
            invoke(-3)
            """, """
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            (-1/27)
            :callee
            """ + "\n")
    ];
}
