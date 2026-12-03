using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeMinTests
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
        ("scalar", """
            def show_min
              puts(yield)
            rescue ArgumentError => error
              puts error.class, error.message
            rescue RuntimeError => error
              puts error.class, error.message
            end

            class MinimumEndpoint
              def <=>(other)
                -1
              end
            end

            left = MinimumEndpoint.new
            right = MinimumEndpoint.new
            $minimum_right = right
            ascending = (left..right)
            exclusive = (left...right)
            endless = (left..)
            text = ('b'..'e')
            text_start = text.begin
            mixed = (2.5..3)
            class Range
              def begin
                raise 'called public begin'
              end
              def end
                raise 'called public end'
              end
              def exclude_end?
                raise 'called public exclude_end?'
              end
              def each
                raise 'called each'
              end
              private :each
            end

            puts (1..3).min, (2...4).min, (8..8).min
            puts (8...8).min.nil?, (4..1).min.nil?, ('f'..'d').min.nil?
            puts text.min.equal?(text_start), mixed.min, (:a..:c).min
            puts (7..).min(**{}), endless.min.equal?(left)

            class MinimumEndpoint
              def <=>(other)
                puts :current_compare, other.equal?($minimum_right)
                $minimum_sign
              end
              private :<=>
            end

            $minimum_sign = -100000000000000000000
            puts ascending.min.equal?(left)
            $minimum_sign = 0
            puts ascending.min.equal?(left), exclusive.min.nil?
            $minimum_sign = 1
            puts ascending.min.nil?
            $minimum_sign = nil
            show_min { ascending.min }

            class MinimumEndpoint
              def <=>(other)
                raise 'comparison failed'
              end
              private :<=>
            end

            show_min { ascending.min }
            puts endless.min.equal?(left)
            """, """
            1
            2
            8
            true
            true
            true
            true
            2.5
            a
            7
            true
            current_compare
            true
            true
            current_compare
            true
            current_compare
            true
            true
            true
            current_compare
            true
            true
            current_compare
            true
            ArgumentError
            comparison of MinimumEndpoint with MinimumEndpoint failed
            RuntimeError
            comparison failed
            true
            """ + "\n"),
        ("counted", """
            def show_prefix(values)
              puts values.class, values.length, values
            end

            show_prefix((7..11).min(2))
            show_prefix(('9'..'12').min(2))
            show_prefix((:a..:c).min(2))
            show_prefix((3...5).min(9))
            show_prefix((8...8).min(2))

            class Range
              def first(count)
                raise 'called public first'
              end
              def each
                puts :current_each
                begin
                  yield 11, 12
                  yield 4
                  yield 15
                  puts :past_third
                  yield 1
                ensure
                  puts :each_ensure
                end
              end
              private :each
            end

            class MinimumCount
              def to_int
                $minimum_conversions = $minimum_conversions + 1
                puts :count_converted, $minimum_conversions
                $minimum_conversions
              end
              private :to_int
            end

            $minimum_conversions = 0
            show_prefix((1..3).min(MinimumCount.new))

            class Range
              private :first
            end

            show_prefix((1..).min(1))
            empty = (1..3).min(0)
            puts empty.length, empty.equal?((1..3).min(0))
            """, """
            Array
            2
            7
            8
            Array
            2
            9
            10
            Array
            2
            a
            b
            Array
            2
            3
            4
            Array
            0
            count_converted
            1
            current_each
            count_converted
            2
            each_ensure
            Array
            2
            11
            4
            current_each
            each_ensure
            Array
            1
            11
            current_each
            each_ensure
            current_each
            each_ensure
            0
            false
            """ + "\n"),
        ("guards", """
            def show_guard
              puts(yield)
            rescue RangeError => error
              puts error.class, error.message
            rescue ArgumentError => error
              puts error.class, error.message
            rescue TypeError => error
              puts error.class, error.message
            end

            class MinimumGuardCount
              def to_int
                raise 'called to_int'
              end
              private :to_int
            end

            class Range
              def each
                raise 'called each'
              end
              private :each
            end

            show_guard { (..3).min }
            show_guard { (..3).min(1, 2) }
            show_guard { (..3).min(MinimumGuardCount.new) }
            show_guard { (nil..nil).min(value: 2) { raise 'called block' } }
            show_guard { (1..).min(1, 2) { raise 'called block' } }
            show_guard { (1...).min(MinimumGuardCount.new) { raise 'called block' } }
            show_guard { (1..3).min(1, 2) }
            show_guard { (1..3).min(nil) }
            show_guard { (1..3).min(value: 2) }
            show_guard { (1..3).min(-1) }
            show_guard { (1..3).min(1152921504606846976) }
            """, """
            RangeError
            cannot get the minimum of beginless range
            RangeError
            cannot get the minimum of beginless range
            RangeError
            cannot get the minimum of beginless range
            RangeError
            cannot get the minimum of beginless range
            RangeError
            cannot get the minimum of endless range with custom comparison method
            RangeError
            cannot get the minimum of endless range with custom comparison method
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            TypeError
            no implicit conversion from nil to integer
            TypeError
            no implicit conversion of Hash into Integer
            ArgumentError
            negative array size (or size too big)
            ArgumentError
            array size too big
            """ + "\n"),
        ("super", """
            def show_delegation
              puts(yield)
            rescue ArgumentError => error
              puts error.class, error.message
            end

            range = (1..3)
            puts range.min { |left, right| right <=> left }
            puts range.min(2) { |left, right| right <=> left }
            puts range.min(nil) { |left, right| right <=> left }
            puts range.min { |left, right| break :block_exit }
            show_delegation { range.min(1, 2) { -1 } }

            module MinimumIncluded
              def min(*args, **keywords)
                puts :included, args.length, keywords.length
                if args.length > 0
                  puts args[0].class
                  if args[0].class == Hash
                    puts args[0][:value]
                  else
                    puts args[0]
                  end
                end
                yield :ancestor_yield
              end
              private :min
            end

            module MinimumPrepended
              def min(*args, **keywords)
                puts :prepended
                super
              end
            end

            class Range
              include MinimumIncluded
              prepend MinimumPrepended
            end

            puts range.min(**{})
            puts range.min(**{}) { |arg| arg }
            puts range.min(value: 2) { |arg| arg }
            puts range.min(3, value: 4) { |arg| arg }
            puts range.min(8, 9) { |arg| arg }
            puts range.min { |arg| break arg }

            module MinimumIncluded
              def min(required)
                puts :replacement, required
                yield required
              end
              private :min
            end

            puts range.min(4) { |arg| arg }
            show_delegation { range.min { |arg| arg } }
            """, """
            3
            3
            2
            3
            block_exit
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            prepended
            1
            prepended
            included
            0
            0
            ancestor_yield
            prepended
            included
            1
            0
            Hash
            2
            ancestor_yield
            prepended
            included
            2
            0
            Integer
            3
            ancestor_yield
            prepended
            included
            2
            0
            Integer
            8
            ancestor_yield
            prepended
            included
            0
            0
            ancestor_yield
            prepended
            replacement
            4
            4
            prepended
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            """ + "\n"),
    ];
}
