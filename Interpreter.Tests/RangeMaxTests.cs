using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeMaxTests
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
            def show_max
              puts(yield)
            rescue ArgumentError => error
              puts error.class, error.message
            rescue RuntimeError => error
              puts error.class, error.message
            end

            class MaximumEndpoint
              def <=>(other)
                -1
              end
            end

            class MaximumSign
              def >(zero)
                puts :greater, zero
                false
              end
              private :>

              def <(zero)
                puts :less, zero
                $maximum_less
              end
              private :<
            end

            left = MaximumEndpoint.new
            right = MaximumEndpoint.new
            other = MaximumEndpoint.new
            range = (left..right)
            separate_range = (left..other)
            beginless = (..right)
            $maximum_right = right
            text = ('b'..'e')
            text_end = text.end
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

            show_max { [(1..3).max, (8..8).max] }
            show_max { [(8...8).max.nil?, (4..1).max.nil?, ('f'..'d').max.nil?] }
            show_max { [text.max.equal?(text_end), mixed.max, (:a..:c).max] }
            show_max { [(..3).max(**{}), beginless.max.equal?(right)] }

            class MaximumEndpoint
              def <=>(other)
                puts :current_compare, other.equal?($maximum_right)
                $maximum_sign
              end
              private :<=>
            end

            $maximum_sign = -100000000000000000000
            show_max { range.max.equal?(right) }
            $maximum_sign = 0
            show_max { range.max.equal?(right) }
            $maximum_sign = 1
            show_max { range.max.nil? }
            $maximum_sign = nil
            show_max { range.max }
            $maximum_sign = MaximumSign.new
            $maximum_less = true
            show_max { range.max.equal?(right) }
            $maximum_less = false
            show_max { separate_range.max.equal?(other) }

            class MaximumEndpoint
              def <=>(other)
                raise 'comparison failed'
              end
              private :<=>
            end

            show_max { range.max }
            show_max { beginless.max.equal?(right) }
            """, """
            3
            8
            true
            true
            true
            true
            3
            c
            3
            true
            current_compare
            true
            true
            current_compare
            true
            true
            current_compare
            true
            true
            current_compare
            true
            ArgumentError
            comparison of MaximumEndpoint with MaximumEndpoint failed
            current_compare
            true
            greater
            0
            less
            0
            true
            current_compare
            false
            greater
            0
            less
            0
            true
            RuntimeError
            comparison failed
            true
            """ + "\n"),
        ("exclusive", """
            def show_max
              puts(yield)
            rescue TypeError => error
              puts error.class, error.message
            rescue RuntimeError => error
              puts error.class, error.message
            end

            class MaximumNumber < Numeric
            end

            class MaximumStart
              def <=>(other)
                -1
              end
            end

            custom_numeric_end = (MaximumStart.new...MaximumNumber.new)
            noninteger_begin = (MaximumStart.new...5)
            class Range
              def each
                raise 'called each'
              end
              private :each
            end

            show_max { (9...3.2).max.nil? }
            show_max { (3.0...3.0).max }
            show_max { (3.0...3).max.nil? }
            show_max { (2.5...3).max }
            show_max { (...3.0).max }
            show_max { (...3).max }
            show_max { custom_numeric_end.max }
            show_max { noninteger_begin.max }

            module MaximumMinus
              def -(rhs)
                puts :current_minus, rhs
                super + 7
              end
              private :-
            end

            class Integer
              prepend MaximumMinus
            end

            show_max { (1...3).max }
            show_max { (1...4611686018427387903).max }
            show_max { (1...4611686018427387904).max }
            show_max { (-4611686018427387905...-4611686018427387904).max }
            show_max { (-4611686018427387906...-4611686018427387905).max }
            """, """
            true
            TypeError
            cannot exclude non Integer end value
            true
            TypeError
            cannot exclude end value with non Integer begin value
            TypeError
            cannot exclude non Integer end value
            TypeError
            cannot exclude end value with non Integer begin value
            TypeError
            cannot exclude non Integer end value
            TypeError
            cannot exclude end value with non Integer begin value
            2
            4611686018427387902
            current_minus
            1
            4611686018427387910
            -4611686018427387905
            current_minus
            1
            -4611686018427387899
            """ + "\n"),
        ("counted", """
            def show_entries(values)
              puts values.class, values.length, values
            end

            range = (1..4)
            show_entries(range.max(2))
            show_entries(range.max(2) { |left, right| right <=> left })
            show_entries((3...5).max(9))
            show_entries((:a..:c).max(2))
            show_entries((8...8).max(2))
            puts range.max(nil)
            puts range.max(nil) { |left, right| right <=> left }
            puts range.max { |left, right| break :block_exit }
            puts ('9'...'12').max, (:a...:d).max

            class MaximumCount
              def to_int
                puts :count_converted
                2
              end
              private :to_int
            end

            class Range
              def each
                puts :current_each
                begin
                  yield 11, 12
                  yield 4, 99
                  yield 15, 1
                ensure
                  puts :each_ensure
                end
              end
              private :each
            end

            selected = range.max(MaximumCount.new) { |left, right| left[0] <=> right[0] }
            puts selected.class, selected.length, selected[0].length, selected[0], selected[1]
            empty = range.max(0)
            puts empty.length, empty.equal?(range.max(0))
            """, """
            Array
            2
            4
            3
            Array
            2
            1
            2
            Array
            2
            4
            3
            Array
            2
            c
            b
            Array
            0
            4
            1
            block_exit
            9
            c
            count_converted
            current_each
            each_ensure
            Array
            2
            2
            15
            1
            11
            12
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
            rescue RuntimeError => error
              puts error.class, error.message
            end

            class MaximumGuardCount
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

            show_guard { (1..).max(1, 2) }
            show_guard { (1...).max(MaximumGuardCount.new) { raise 'called block' } }
            show_guard { (nil..nil).max(value: 2) { raise 'called block' } }
            show_guard { (..3).max(1, 2) }
            show_guard { (..3).max(MaximumGuardCount.new) }
            show_guard { (..3).max { raise 'called block' } }
            show_guard { (...'c').max }
            show_guard { (1..3).max(1, 2) }
            show_guard { (1..3).max(1, 2) { raise 'called block' } }
            show_guard { (1..3).max(value: 2) }
            show_guard { (1..3).max(-1) }
            show_guard { (1..3).max(1152921504606846976) }
            """, """
            RangeError
            cannot get the maximum of endless range
            RangeError
            cannot get the maximum of endless range
            RangeError
            cannot get the maximum of endless range
            RangeError
            cannot get the maximum of beginless range with custom comparison method
            RangeError
            cannot get the maximum of beginless range with custom comparison method
            RangeError
            cannot get the maximum of beginless range with custom comparison method
            RangeError
            cannot get the maximum of beginless range with custom comparison method
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            TypeError
            no implicit conversion of Hash into Integer
            ArgumentError
            negative size (-1)
            ArgumentError
            array size too big
            """ + "\n"),
        ("super", """
            def show_super
              puts(yield)
            rescue ArgumentError => error
              puts error.class, error.message
            rescue RuntimeError => error
              puts error.class, error.message
            rescue LocalJumpError => error
              puts error.class, error.message
            end

            module MaximumIncluded
              def max(*args, **keywords)
                puts :included, args.length, keywords.length
                if args.length > 0
                  first = args[0]
                  puts first.class
                  if first.class == Hash
                    puts first[:value]
                  else
                    puts first.nil?
                  end
                end
                yield :ancestor_yield
              end
              private :max
            end

            module MaximumPrepended
              def max(*args, **keywords)
                puts :prepended
                super
              end
            end

            class Range
              include MaximumIncluded
              prepend MaximumPrepended
            end

            range = (1..3)
            show_super { range.max(**{}) }
            show_super { range.max(**{}) { |arg| arg } }
            show_super { range.max(value: 2) { |arg| arg } }
            show_super { range.max(3, value: 4) { |arg| arg } }
            show_super { range.max(8, 9) { |arg| arg } }
            show_super { range.max { |arg| break arg } }

            module MaximumIncluded
              def max(*args, **keywords)
                puts :included_unblocked, args.length, keywords.length
                if args.length > 0
                  puts args[0].nil?
                end
                :ancestor_max
              end
              private :max
            end

            show_super { range.max(nil) }
            show_super { (:a...:c).max }

            module MaximumIncluded
              def max(required)
                puts :replacement, required
                yield required
              end
              private :max
            end

            show_super { range.max(4) { |arg| arg } }
            show_super { range.max { |arg| arg } }
            show_super { (:a...:c).max }
            """, """
            prepended
            3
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
            false
            ancestor_yield
            prepended
            included
            2
            0
            Integer
            false
            ancestor_yield
            prepended
            included
            0
            0
            ancestor_yield
            prepended
            included_unblocked
            1
            0
            true
            ancestor_max
            prepended
            included_unblocked
            0
            0
            ancestor_max
            prepended
            replacement
            4
            4
            prepended
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            prepended
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            """ + "\n"),
    ];
}
