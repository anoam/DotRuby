using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerBitLengthTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach (var json in new[] { false, true })
        foreach (var optimize in new[] { false, true })
        foreach (var optimizeExits in new[] { false, true })
        foreach (var (name, source, expected) in Fixtures)
            yield return [name, source, expected, json, optimize, optimizeExits];
    }

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = optimizeExits });
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.True(expected == output.ToString(), $"Unexpected output for {name}:\n{output}");
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("01-boundaries", """
            puts [0.bit_length, (-1).bit_length, 1.bit_length, (-2).bit_length].inspect
            [8, 31, 32, 62, 63, 64, 80, 128, 1000].each do |width|
              power = 2 ** width
              values = [power - 1, power, power + 1, -power - 1, -power, -power + 1]
              puts values.map { |n| n.bit_length }.inspect
            end
            """, """
            [0, 0, 1, 1]
            [8, 9, 9, 9, 8, 8]
            [31, 32, 32, 32, 31, 31]
            [32, 33, 33, 33, 32, 32]
            [62, 63, 63, 63, 62, 62]
            [63, 64, 64, 64, 63, 63]
            [64, 65, 65, 65, 64, 64]
            [80, 81, 81, 81, 80, 80]
            [128, 129, 129, 129, 128, 128]
            [1000, 1001, 1001, 1001, 1000, 1000]
            """ + "\n"),
        ("02-dispatch", """
            values = [128, -128, 2**100, -(2**100)]
            class Integer
              def ~; raise "complement called"; end
              def -@; raise "negation called"; end
              def -(other); raise "subtraction called"; end
              def <(other); raise "comparison called"; end
              def abs; raise "abs called"; end
            end
            def width(n)
              n.bit_length { raise "block called" }
            end
            puts values.map { |n| width(n) }.inspect
            class Integer
              def bit_length; :replacement; end
            end
            puts width(values[0]), width(values[2])
            """, """
            [8, 7, 101, 100]
            replacement
            replacement
            """ + "\n"),
        ("03-arity", """
            begin
              1.bit_length(:extra)
            rescue ArgumentError => error
              puts error.class, error.message, error.message.encoding.name
            end
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("custom")
              end
            end
            begin
              (2**80).bit_length(1, 2) { :forwarded }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              0.bit_length(key: 1)
            rescue ArgumentError => error
              puts error.message
            end
            puts((-1).bit_length(**{}) { raise "block called" })
            """, """
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            no block
            custom
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            custom
            0
            """ + "\n"),
        ("04-caller", """
            class ArgumentError
              def initialize(text)
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super(text)
              end
            end
            def checked(kind)
              case kind
              when :direct
                1.bit_length(1) { :callee }
              when :inside_block
                [1].each { |n| n.bit_length(1) { :callee } }
              when :inject
                [1, 2].inject(:bit_length)
              when :inject_block
                [1, 2].inject(1, :bit_length) { :inject_block }
              end
            rescue ArgumentError => error
              puts error.message
            end
            checked(:direct) { :caller }
            checked(:direct)
            checked(:inside_block) { :caller }
            checked(:inject) { :caller }
            checked(:inject_block) { :caller }
            module Measure
              def bit_length(extra)
                super(extra)
              end
            end
            Integer.prepend(Measure)
            begin
              1.bit_length(1) { :super_caller }
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            caller
            wrong number of arguments (given 1, expected 0)
            no block
            wrong number of arguments (given 1, expected 0)
            caller
            wrong number of arguments (given 1, expected 0)
            no block
            wrong number of arguments (given 1, expected 0)
            inject_block
            wrong number of arguments (given 1, expected 0)
            super_caller
            wrong number of arguments (given 1, expected 0)
            """ + "\n")
    ];
}
