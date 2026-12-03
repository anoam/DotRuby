using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeLastTests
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
        ("entry", """
            def show_tail(array)
              puts array.class, array.length, array
            end

            def tail_error
              yield
            rescue ArgumentError => error
              puts error.class, error.message
            rescue RangeError => error
              puts error.class, error.message
            rescue TypeError => error
              puts error.class, error.message
            end

            text = 'd'
            exclusive = ('a'...text)
            large = 100000000000000000001
            class Range
              def end
                raise 'called public end'
              end
            end
            puts exclusive.last { raise 'called scalar block' }
            puts exclusive.last(**{}).equal?(text), (1...large).last.equal?(large)
            puts (8...8).last, (5..2).last, (..6).last, (1.0..2.0).last
            show_tail((2..4).last(2) { raise 'called counted block' })
            show_tail((2...5).last(9223372036854775807))
            show_tail((10..large).last(2))
            show_tail((-100000000000000000003...-100000000000000000000).last(2))
            show_tail((-4611686018427387904..4611686018427387903).last(2))
            show_tail((1..3).last(0.9))
            show_tail((1..3).last(1.9, **{}))
            show_tail((2...2).last(nil, 7))
            show_tail((7..4).last(nil, 7))
            puts (1..3).last(0).equal?((1..3).last(0))
            tail_error { (1..).last }
            tail_error { (1..).last(1, 2) }
            tail_error { (1..3).last(1, 2) }
            tail_error { (1..3).last(count: 2) }
            tail_error { (1..3).last(-1) }
            tail_error { (1..3).last(9223372036854775808) }
            tail_error { (1..100000000000000000000).last(1152921504606846976) }
            """, """
            d
            true
            true
            8
            2
            6
            2.0
            Array
            2
            3
            4
            Array
            3
            2
            3
            4
            Array
            2
            100000000000000000000
            100000000000000000001
            Array
            2
            -100000000000000000002
            -100000000000000000001
            Array
            2
            4611686018427387902
            4611686018427387903
            Array
            0
            Array
            1
            3
            Array
            0
            Array
            0
            false
            RangeError
            cannot get the last element of endless range
            RangeError
            cannot get the last element of endless range
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            TypeError
            no implicit conversion of Hash into Integer
            ArgumentError
            negative array size
            RangeError
            bignum too big to convert into `long'
            ArgumentError
            array size too big
            """ + "\n"),
        ("integer-hook", """
            def report_tail
              puts yield
            rescue ArgumentError => error
              puts error.class, error.message
            rescue RangeError => error
              puts error.class, error.message
            end

            class IntegerTailCount
              def to_int
                puts :to_int
                2
              end
              private :to_int
            end

            module LiveTailLess
              def <(other)
                puts :integer_less, self, other
                if self == 4
                  :truthy
                elsif self == -2
                  nil
                elsif self == -99999999999999999998
                  false
                else
                  super
                end
              end
              private :<
            end
            Integer.prepend(LiveTailLess)

            count = IntegerTailCount.new
            report_tail { (3...3).last(count, 7).length }
            report_tail { (3..2).last(count, 7).length }
            report_tail { (3..6).last(count).length }
            report_tail { (3..3).last(count) }
            report_tail { (10..100000000000000000001).last(count) }
            report_tail { (4..1).last(count) }
            report_tail { (4..1).last(-1) }
            report_tail { (100000000000000000000..1).last(count) }

            class Integer
              def respond_to?(name, include_private)
                puts :integer_respond, name, include_private
                false
              end
            end
            report_tail { (2...2).last(count, 7).length == 0 }
            report_tail { (3..3).last(count) }
            """, """
            0
            0
            integer_less
            4
            0
            0
            integer_less
            1
            0
            to_int
            3
            integer_less
            99999999999999999992
            0
            to_int
            100000000000000000000
            100000000000000000001
            integer_less
            -2
            0
            to_int
            ArgumentError
            negative array size (or size too big)
            integer_less
            -2
            0
            ArgumentError
            negative array size
            integer_less
            -99999999999999999998
            0
            to_int
            RangeError
            bignum too big to convert into `long'
            true
            integer_respond
            <
            true
            ArgumentError
            comparison of Integer with 0 failed
            """ + "\n"),
        ("array-protocol", """
            def report_tail
              result = yield
              puts result.class if result.class == Array
              puts result
            rescue ArgumentError => error
              puts error.class, error.message
            rescue TypeError => error
              puts error.class, error.message
            end

            class FallbackTailCount
              def to_int
                puts :to_int
                $converted_tail << 99
                2
              end
              private :to_int
            end

            module PrivateTailConversion
              def to_ary
                puts :to_ary
                $converted_tail
              end
              private :to_ary
              def to_a
                puts :to_a
                $explicit_tail
              end
              private :to_a
            end
            Range.prepend(PrivateTailConversion)

            class Array
              def last(*arguments)
                raise 'called public Array last'
              end
            end

            $converted_tail = [5, 6]
            $explicit_tail = [7, 8, 9]
            report_tail { (1..3).last(1) }
            class Range
              private :each
            end
            report_tail { (1..3).last(1) }
            class Range
              def each
                raise 'array conversion should have been selected'
              end
              private :each
            end
            report_tail { (1..3).last(FallbackTailCount.new) { raise 'called fallback block' } }
            report_tail { (1..3).last(1, 2) }
            report_tail { (1..3).last(-1) }
            $converted_tail = nil
            report_tail { (1..3).last(2) }
            $explicit_tail = nil
            range = (1..3)
            report_tail { range.last(1)[0].equal?(range) }
            $explicit_tail = 'bad'
            report_tail { range.last(2) }
            $converted_tail = 7
            report_tail { range.last(FallbackTailCount.new, 2) }
            """, """
            Array
            3
            Array
            3
            to_ary
            to_int
            Array
            6
            99
            to_ary
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            to_ary
            ArgumentError
            negative array size
            to_ary
            to_a
            Array
            8
            9
            to_ary
            to_a
            true
            to_ary
            to_a
            TypeError
            can't convert Range to Array (Range#to_a gives String)
            to_ary
            TypeError
            can't convert Range to Array (Range#to_ary gives Integer)
            """ + "\n"),
        ("traversal", """
            def report_tail
              values = yield
              puts values.class, values.length, values
            rescue ArgumentError => error
              puts error.class, error.message
            rescue TypeError => error
              puts error.class, error.message
            end

            report_tail { ('a'...'d').last(2) }
            report_tail { (:a..:c).last(2) }
            report_tail { (2.5..3.0).last(nil, 2) }
            report_tail { (..4).last(1) }

            class MissingTailCount
              def respond_to_missing?(name, include_private)
                puts :respond_to_missing, name, include_private
                true
              end
              def method_missing(name, *arguments)
                puts :count_method_missing, name, arguments.length
                $tail_values.pop
                2
              end
            end

            class Range
              def each
                puts :private_each
                yield :a, :b
                yield
                yield :c
              end
              private :each
            end
            report_tail { (1..3).last(2) }
            report_tail { (1..3).last(0) }
            report_tail { (1..3).last(1, 2) }

            class Range
              def respond_to?(name, include_private)
                puts :range_respond, name, include_private
                true
              end
              def method_missing(name, *arguments)
                puts :range_method_missing, name, arguments.length
                $tail_values
              end
            end
            $tail_values = [4, 5, 6]
            report_tail { (1..3).last(MissingTailCount.new) }
            puts $tail_values.length
            """, """
            Array
            2
            b
            c
            Array
            2
            b
            c
            TypeError
            can't iterate from Float
            TypeError
            can't iterate from NilClass
            private_each
            Array
            2

            c
            private_each
            Array
            0
            private_each
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            range_respond
            to_ary
            true
            range_method_missing
            to_ary
            0
            respond_to_missing
            to_int
            true
            count_method_missing
            to_int
            0
            Array
            2
            4
            5
            2
            """ + "\n"),
    ];
}
