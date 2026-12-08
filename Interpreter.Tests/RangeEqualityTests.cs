using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeEqualityTests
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RangeSubclassStorageAndUndefinedEndpointMethod(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        RubyObject Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            return code.Execute();
        }

        // Exercise the existing native subclass representation and undef entry.
        var subClass = Run("class Subrange < Range; end; Subrange");
        var endpointClass = Run("""
            class MissingEnd
              def method_missing(name, argument)
                puts name, argument
                :truth
              end
            end
            MissingEnd
            """);
        var seed = Run("$seed = (3..)");
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var entry = typeof(RubyModule).GetMethod("FindOwnMethod", Internal)!.Invoke(seed.Class, ["=="]);
        Assert.NotNull(entry);
        Assert.Equal(1, entry.GetType().GetProperty("Arity", Internal)!.GetValue(entry));

        typeof(RubyModule).GetMethod("UndefineMethod", Internal)!.Invoke(endpointClass, ["=="]);
        var rangeType = seed.GetType();
        var ctor = rangeType.GetConstructors(Internal | BindingFlags.Public).Single();
        var start = rangeType.GetProperty("Start")!.GetValue(seed);
        var end = rangeType.GetProperty("End")!.GetValue(seed);
        var right = ctor.Invoke([subClass, start, end, false]);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Internal)!.GetValue(runtime)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit")!;
        globals["$right"] = wrap.Invoke(null, [right]);
        Run("left = (MissingEnd.new..); puts left == $right, $right == (3.0..), (3.0..) == $right");
        Assert.Equal("==\n3\ntrue\ntrue\ntrue\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("callbacks", """
            class Boundary
              def initialize(name, result)
                @name = name
                @result = result
              end
              def label; @name; end
              def <=>(other); 0; end
              def ==(other)
                puts @name, other.label
                @result
              end
              private :==
            end
            class Range
              def begin; raise 'begin accessor'; end
              def end; raise 'end accessor'; end
              def exclude_end?; raise 'flag accessor'; end
            end
            first = Boundary.new(:left_begin, 0)
            last = Boundary.new(:left_end, '')
            other = Boundary.new(:right_begin, false)..Boundary.new(:right_end, nil)
            puts((first..last) == other)
            puts((first...last) == other)
            puts(other == (first..last))
            puts((Boundary.new(:nil_start, nil)..last) == other)
            puts((first..last) == (first..last))
            class SwitchBegin
              def <=>(other); 0; end
              def ==(other)
                class << $last
                  def ==(other)
                    puts :new_end, other.label
                    true
                  end
                  private :==
                end
                true
              end
            end
            $last = Boundary.new(:stale_end, false)
            puts((SwitchBegin.new..$last) == other)
            """, """
            left_begin
            right_begin
            left_end
            right_end
            true
            left_begin
            right_begin
            left_end
            right_end
            false
            right_begin
            left_begin
            false
            nil_start
            right_begin
            false
            true
            new_end
            right_end
            true
            """ + "\n"),
        ("cycles", """
            class RecursiveBoundary
              def initialize(label); @label = label; end
              def <=>(other); 0; end
              def ==(other)
                puts @label
                if @label == :left
                  puts :same_pair, $left == $right
                  puts :reverse_pair, $right == $left
                  puts :other_pair, $left == $third unless other.equal?($third_start)
                  raise 'boundary failed' if $fail
                end
                true
              end
              private :==
            end
            $third_start = RecursiveBoundary.new(:third)
            $left = (RecursiveBoundary.new(:left)..1)
            $right = (RecursiveBoundary.new(:right)..2)
            $third = ($third_start..1)
            $fail = true
            begin
              puts($left == $right)
            rescue RuntimeError => e
              puts e.message
            end
            $fail = false
            puts :again, $left == $right
            """, """
            left
            same_pair
            true
            right
            reverse_pair
            false
            left
            same_pair
            true
            right
            reverse_pair
            false
            boundary failed
            left
            same_pair
            true
            right
            reverse_pair
            false
            left
            same_pair
            true
            right
            reverse_pair
            false
            other_pair
            true
            again
            false
            """ + "\n"),
        ("entry", """
            r = (1..2)
            def compare(left, right); left == right; end
            puts compare(r, (1..2.0))
            puts(r.==((1..2), **{}) { raise 'block' })
            puts(r.==(k: 1) { raise 'block' })
            begin
              r.==(**{})
            rescue ArgumentError => error
              puts error.message
            end
            begin
              r.==((1..2), k: 3)
            rescue ArgumentError => error
              puts error.message
            end
            module Wrapper
              def ==(other)
                puts :wrapper
                super
              end
            end
            class Range; prepend Wrapper; end
            puts compare(r, (1..2))
            class Range
              def ==(other)
                :replacement
              end
            end
            puts compare(r, (1..2))
            """, """
            true
            true
            false
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            wrapper
            true
            wrapper
            replacement
            """ + "\n"),
        ("nested", """
            left = 1
            right = 2
            i = 0
            while i < 20000
              left = (left..)
              right = (right..)
              i += 1
            end
            begin
              puts left == right
            rescue SystemStackError
              puts :stack_limit
            end
            puts((1..2) == (1..2.0))
            """, """
            stack_limit
            true
            """ + "\n"),
        ("values", """
            class PretendRange
              def begin; raise 'duck begin'; end
              def end; raise 'duck end'; end
              def exclude_end?; raise 'duck flag'; end
              def ==(other); raise 'reversed'; end
            end
            r = (1..2)
            puts r == r, r == (1..2.0), r == (1...2), r == (1..3)
            puts r == PretendRange.new, r == nil
            puts((..2) == (..2.0), (1...) == (1.0...), (nil..nil) == (nil...nil))
            puts((9007199254740993..) == (9007199254740992.0..))
            a = (1.25..)
            b = (1.25 / 1..)
            class Float
              def ==(other); raise 'unexpected float comparison'; end
            end
            puts a == b
            """, """
            true
            true
            false
            false
            false
            false
            true
            true
            false
            false
            true
            """ + "\n"),
    ];
}
