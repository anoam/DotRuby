using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerToFTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(output == expected, $"Unexpected output for {name}:\n{output}");
    }

    public static IEnumerable<object[]> WarningCases() => NumericNativeCases.Expand(
    [
        ("nil", WarningSource, QuietOutput),
        ("false", WarningSource, QuietOutput),
        ("true", WarningSource, VerboseOutput)
    ]);

    [Theory]
    [MemberData(nameof(WarningCases))]
    public void UsesCurrentWarningHook(string verbose, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits, runtime =>
        {
            // The native oracle sets $VERBOSE through -W0/-W1/-W2. Ruby assignments to this
            // special global are unsupported, so seed the same runtime table as ArraySumTests.
            using var seed = runtime.PrepareBytecode("$verbose_seed = " + verbose, useJson: json);
            seed.Execute();
            var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals",
                BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
            globals["$VERBOSE"] = globals["$verbose_seed"];
        });
        Assert.Equal(expected, output);
    }

    private const string WarningSource = """
        class << Warning
          def warn(message)
            puts [message.end_with?("warning: Integer out of Float range\n"), message.encoding.name].inspect
            raise "warning failed" if $interrupt
            Integer.prepend(Replacement)
            :ignored
          end
        end
        module Replacement
          def to_f; :replaced; end
        end
        threshold = 2**1024 - 2**970
        puts (threshold - 1).to_f.finite?
        $interrupt = true
        begin
          puts threshold.to_f.infinite?
        rescue RuntimeError => e
          puts e.message
        end
        $interrupt = false
        puts (-threshold).to_f.infinite?
        puts 1.to_f
        """;

    private const string QuietOutput = """
        true
        1
        -1
        1.0
        """ + "\n";

    private const string VerboseOutput = """
        true
        [true, "ASCII-8BIT"]
        warning failed
        [true, "ASCII-8BIT"]
        -1
        replaced
        """ + "\n";

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("rounding", """
            unit = 2**64
            spec_inputs = [[0, 0.0], [-500, -500.0], [9_641_278, 9641278.0],
                           [unit + 0x4000_0aa0_0bb0_0000, 23_058_441_774_644_068_352.0],
                           [unit + 0x8000_0000_0000_0ccc, 27_670_116_110_564_330_700.0],
                           [-(unit + 99), -18_446_744_073_709_551_715.0], [10**308, 1.0e308]]
            puts spec_inputs.map { |n, expected| n.to_f.eql?(expected) }.inspect
            puts [(1.0 / 0.to_f).infinite?, 0.to_f.class].inspect
            [54, 80].each do |power|
              base = 2**power
              step = 2**(power - 52)
              half = step / 2
              ties = [[half - 1, 0], [half, 0], [half + 1, step],
                      [step + half - 1, step], [step + half, step + step], [step + half + 1, step + step]]
              puts ties.map { |offset, rounded|
                n = base + offset
                expected = base + rounded
                n.to_f == expected && (-n).to_f == -expected
              }.inspect
            end
            """, """
            [true, true, true, true, true, true, true]
            [1, Float]
            [true, true, true, true, true, true]
            [true, true, true, true, true, true]
            """ + "\n"),
        ("max", """
            limit = 2**1024
            max_finite = limit - 2**971
            midpoint = limit - 2**970
            class << Warning
              def warn(message); raise "unexpected warning"; end
            end
            puts [max_finite.to_f == max_finite, (midpoint - 1).to_f == max_finite,
                  (-(midpoint - 1)).to_f == -max_finite].inspect
            puts [midpoint, midpoint + 1, limit, -midpoint, -(midpoint + 1), -limit].map { |n| n.to_f.infinite? }.inspect
            """, """
            [true, true, true]
            [1, 1, 1, -1, -1, -1]
            """ + "\n"),
        ("lookup", """
            def convert(value)
              value.to_f
            end
            class Numeric
              def to_f; :ancestor; end
            end
            puts [convert(Numeric.new), convert(4)].inspect
            module Wrapper
              def to_f; [:super, super]; end
            end
            Integer.prepend(Wrapper)
            puts convert(-5).inspect
            class Integer
              def to_f; :replacement; end
            end
            puts convert(2**80).inspect
            puts [4 + 0.5, 0.5 + 4, 4 - 0.5, 0.5 - 4, [4, 0.5].sum].inspect
            puts [0.5.coerce(4), 4.coerce(0.5)].inspect
            class Other < Numeric
              def to_f; puts :converted; 6.5; end
              private :to_f
            end
            puts 4.coerce(Other.new).inspect
            """, """
            [:ancestor, 4.0]
            [:super, -5.0]
            [:super, :replacement]
            [4.5, 4.5, 3.5, -3.5, 4.5]
            [[4.0, 0.5], [0.5, 4.0]]
            converted
            [6.5, 4.0]
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("observed")
              end
            end
            def bind(value, mode)
              case mode
              when :pos
                value.to_f(1) { :callee }
              when :kw
                value.to_f(key: 1) { :callee }
              when :mixed
                value.to_f(1, key: 1) { :callee }
              else
                puts value.to_f(**{}) { raise "unexpected yield" }
              end
            rescue ArgumentError => error
              puts error.message
            end
            bind(7, :empty)
            bind(7, :pos) { :caller }
            bind(2**64, :kw)
            bind(2**64, :mixed) { :caller }
            """, """
            7.0
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            callee
            observed
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            callee
            observed
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            callee
            observed
            """ + "\n")
    ];
}
