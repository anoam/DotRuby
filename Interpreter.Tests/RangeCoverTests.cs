using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeCoverTests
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
    public void RangeSubclassOperandUsesStoredBoundsAndCurrentMaximum(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        RubyObject Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            return code.Execute();
        }

        Run("""
            class Inner < Range
              def max; puts :subrange_max; 2; end
              private :max
              def begin; raise 'reader'; end
              def end; raise 'reader'; end
              def exclude_end?; raise 'reader'; end
            end
            $inner = Inner.new(1, 4, true)
            """);
        Run("puts((1..2).cover?($inner), (1..2) === $inner, $inner.cover?(1..2))");
        Assert.Equal("subrange_max\ntrue\nfalse\ntrue\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("bounds", """
            def check(outer, *inners)
              puts inners.map { |inner| outer.cover?(inner) }.join(' ')
            end
            check(1..3, 1...4, 1...5, 1..3, 3..3, 3...3, 3..2, 0..2, 1...3.5, 1.5..2.5)
            check(1...3, 1...3, 1..3, 1..2, 3...4)
            check('a'..'e', 'b'..'d', 'a'...'f', 'c'...'g', 1..2)
            check(..3, ..3, ...4, 1.., nil..nil)
            check(1.., 2.., 2..., ..3, nil..nil)
            check(nil...nil, 2.., 2..., ..3, ...3, nil..nil)
            class Range
              def begin; raise 'begin'; end
              def end; raise 'end'; end
              def exclude_end?; raise 'excl'; end
            end
            puts((2..4).cover?(2...5), (2..4) === (2...5), (nil..nil) === (2..4))
            puts((2..4).cover?(2.5), (2...4) === 4, ('a'..'e').cover?('b'))
            puts((1..2).cover?(1..2, **{}) { raise 'block' }, (1..2).cover?(k: 1))
            begin
              (1..2).cover?(**{})
            rescue ArgumentError => error
              puts error.message
            end
            begin
              (1..2).cover?(1..2, k: 1)
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            true false true true false false false false true
            true false true false
            true true false false
            true false false false
            true true false false
            false true true true false
            true
            false
            true
            true
            false
            true
            true
            false
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("comparisons", """
            class Mark
              def initialize(n); @n = n; end
              def >(zero); $trace << "gt#{zero}"; @n > 0 ? :yes : false; end
              def <(zero); $trace << "lt#{zero}"; @n < 0 ? :yes : nil; end
              private :>
              private :<
            end
            class Edge
              def initialize(n); @n = n; end
              def n; @n; end
              def <=>(other)
                return 0 unless $on
                $trace << "#{@n}:#{other.n}"
                return nil if @n == $at
                Mark.new(@n <=> other.n)
              end
              private :<=>
            end
            def report(value)
              puts [$trace.join('/'), value].join(' ')
              $trace.clear
            end
            $trace = []
            a = Edge.new(1)
            b = Edge.new(2)
            c = Edge.new(3)
            d = Edge.new(4)
            outer = a..d
            inner = b...c
            empty = c...c
            unbounded = (b..)
            $on = true
            report outer.cover?(inner)
            report outer.cover?(empty)
            report outer.cover?(unbounded)
            $at = 4
            report outer.cover?(inner)
            $at = 2
            report outer.cover?(inner)
            $at = 1
            report outer.cover?(inner)
            $at = nil
            report outer.cover?(b)
            report(outer === b)
            class Integer
              def <=>(other); $trace << "integer"; super; end
            end
            report((1..).cover?(2))
            report((1..) === 2)
            report((1..) === (2..))
            """, """
            2:3/gt0/lt0/1:2/gt0/lt0/2:4/gt0/lt0/4:3/gt0 true
            3:3/gt0/lt0 false
             false
            2:3/gt0/lt0/1:2/gt0/lt0/2:4/gt0/lt0/4:3 false
            2:3 false
            2:3/gt0/lt0/1:2 false
            1:2/gt0/lt0/2:4/gt0/lt0 true
            1:2/gt0/lt0/2:4/gt0/lt0 true
            integer false
            integer false
            integer false
            """ + "\n"),
        ("fallback", """
            class CoverType < TypeError; end
            class Edge
              def initialize(name); @name = name; end
              def <=>(other)
                return 0 unless $run
                $trace << "#{@name}:#{other}"
                if @name == :outer_end
                  if other == :maximum
                    raise TypeError, 'after max' if $mode == :compare_type
                    return nil if $mode == :unordered
                    return 0
                  end
                  raise TypeError, 'before max' if $mode == :before
                  return -1
                end
                -1
              end
            end
            outer = (..Edge.new(:outer_end))
            inner = (...:inner_end)
            class Range
              def max
                $trace << "max"
                begin
                  yield
                rescue LocalJumpError
                  $trace << "no_block"
                end
                raise CoverType if $mode == :type
                raise RuntimeError, 'from max' if $mode == :other
                return nil if $mode == :nil
                :maximum
              end
              private :max
            end
            $run = true
            [:ok, :type, :other, :nil, :unordered, :compare_type, :before].each do |m|
              $mode = m
              $trace = []
              begin
                result = outer.cover?(inner) { raise 'forwarded block' }
                puts [$trace.join('/'), result].join(' ')
              rescue StandardError => e
                puts [$trace.join('/'), e.class, e.message].join(' ')
              end
            end
            """, """
            outer_end:inner_end/max/no_block/outer_end:maximum true
            outer_end:inner_end/max/no_block false
            outer_end:inner_end/max/no_block RuntimeError from max
            outer_end:inner_end/max/no_block false
            outer_end:inner_end/max/no_block/outer_end:maximum true
            outer_end:inner_end/max/no_block/outer_end:maximum TypeError after max
            outer_end:inner_end TypeError before max
            """ + "\n"),
        ("open", """
            outer = (1..)
            exclusive = (1...)
            inner = (2..)
            finite = (2..4)
            class NilClass
              def <=>(other)
                puts :nil_comparison, other.class
                $sign
              end
              private :<=>
            end
            $sign = 0
            puts outer.cover?(inner), exclusive.cover?(inner), exclusive.cover?(finite)
            $sign = nil
            puts outer.cover?(inner), exclusive.cover?(inner), exclusive.cover?(finite)
            $sign = -1
            class Range
              def max; puts :open_max; 42; end
              private :max
            end
            puts outer.cover?(2...), outer.cover?(2...4), exclusive.cover?(2...)
            """, """
            nil_comparison
            NilClass
            nil_comparison
            NilClass
            nil_comparison
            Integer
            true
            false
            false
            nil_comparison
            NilClass
            nil_comparison
            NilClass
            nil_comparison
            Integer
            true
            true
            true
            nil_comparison
            NilClass
            open_max
            nil_comparison
            Integer
            nil_comparison
            Integer
            open_max
            nil_comparison
            Integer
            nil_comparison
            NilClass
            false
            false
            false
            """ + "\n"),
        ("lookup", """
            module Replacement
              def max; puts :replacement; :right; end
              private :max
            end
            class Edge
              def <=>(other)
                if other == :right
                  puts :final
                  0
                else
                  puts :install
                  Range.prepend(Replacement)
                  -1
                end
              end
            end
            class Range
              def max; raise 'old max'; end
            end
            puts((..Edge.new).cover?(...:bound))
            """, """
            install
            replacement
            final
            true
            """ + "\n"),
        ("scalar", """
            left = (1..)
            right = (..'z')
            puts left.cover?(2), left === 2, right.cover?('c'), right === 'c'
            class Mark
              def >(zero); puts :greater, zero; false; end
              def <(zero); puts :less, zero; :yes; end
              private :>
              private :<
            end
            class Integer
              def <=>(other); puts :integer_cmp, other.class; Mark.new; end
              private :<=>
            end
            class String
              def <=>(other); puts :string_cmp, self, other; Mark.new; end
              private :<=>
            end
            puts left.cover?(2), left === 2, right.cover?('c'), right === 'c'
            puts(left === (2..))
            """, """
            true
            true
            true
            true
            integer_cmp
            Integer
            greater
            0
            less
            0
            integer_cmp
            Integer
            greater
            0
            less
            0
            string_cmp
            c
            z
            greater
            0
            less
            0
            string_cmp
            c
            z
            greater
            0
            less
            0
            true
            true
            true
            true
            integer_cmp
            Range
            greater
            0
            less
            0
            true
            """ + "\n"),
    ];
}
