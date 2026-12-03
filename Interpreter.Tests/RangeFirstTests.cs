using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeFirstTests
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
            def show_prefix(values)
              puts values.class, values.length, values
            end

            range = ('b'..'a')
            stored = range.begin
            large = 100000000000000000001
            class Range
              def begin
                raise 'called public begin'
              end
              def take(count)
                raise 'called public take'
              end
            end
            module Enumerable
              def first(*args)
                raise 'called ancestor first'
              end
            end
            puts range.first { raise 'called scalar block' }
            puts range.first.equal?(stored), (large..large).first.equal?(large)
            puts (8...8).first, (4..2).first, (2.5..3.0).first, (6..).first(**{})
            show_prefix((2..4).first(2) { raise 'called counted block' })
            show_prefix((7..).first(3))
            show_prefix((3...5).first(9))
            show_prefix((8...8).first(2))
            show_prefix(('9'..'12').first(2))
            show_prefix((:a..:c).first(2))
            puts (1..3).first(0).equal?((1..3).first(0))
            """, """
            b
            true
            true
            8
            4
            2.5
            6
            Array
            2
            2
            3
            Array
            3
            7
            8
            9
            Array
            2
            3
            4
            Array
            0
            Array
            2
            9
            10
            Array
            2
            a
            b
            false
            """ + "\n"),
        ("guards", """
            def report_first
              puts(yield)
            rescue ArgumentError => error
              puts error.class, error.message
            rescue RangeError => error
              puts error.class, error.message
            rescue TypeError => error
              puts error.class, error.message
            end

            class FirstInvalidCount
              def to_int
                puts :invalid_count_was_converted
                "wrong type"
              end
              private :to_int
            end
            report_first { (2.5..3.0).first(0) }
            class Range
              def each
                puts :each_enter
                begin
                  yield :left
                  puts :each_after_one
                  yield :right
                ensure
                  puts :each_ensure
                end
              end
              private :each
            end
            report_first { (..4).first }
            report_first { (nil..nil).first(**{}) }
            report_first { (..4).first(FirstInvalidCount.new) }
            report_first { (..4).first(1, 2) }
            report_first { (..4).first(count: 2) }
            report_first { (1..4).first(1, 2) }
            report_first { (1..4).first(1, count: 2) }
            report_first { (1..4).first(count: 2) }
            report_first { (1..4).first(nil) }
            report_first { (1..4).first(-1) }
            report_first { (1..4).first(1152921504606846976) }
            report_first { (1..4).first(9223372036854775808) }
            report_first { (1..4).first(FirstInvalidCount.new) }
            report_first { (1..4).first(**{}) }
            report_first { (1..4).first(0.9).length }
            report_first { (1..4).first(1.9, **{}) }
            """, """
            TypeError
            can't iterate from Float
            RangeError
            cannot get the first element of beginless range
            RangeError
            cannot get the first element of beginless range
            RangeError
            cannot get the first element of beginless range
            RangeError
            cannot get the first element of beginless range
            RangeError
            cannot get the first element of beginless range
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            TypeError
            no implicit conversion of Hash into Integer
            TypeError
            no implicit conversion from nil to integer
            ArgumentError
            negative array size (or size too big)
            ArgumentError
            array size too big
            RangeError
            bignum too big to convert into `long'
            invalid_count_was_converted
            TypeError
            can't convert FirstInvalidCount to Integer (FirstInvalidCount#to_int gives String)
            1
            each_enter
            each_ensure
            0
            each_enter
            each_after_one
            each_ensure
            left
            """ + "\n"),
        ("callback", """
            class FirstRequested
              def initialize
                @used = false
              end
              def to_int
                if @used
                  puts :callback_conversion
                  2
                else
                  @used = true
                  puts :capacity_conversion
                  1
                end
              end
              private :to_int
            end
            class Range
              def each
                puts :each_enter
                begin
                  puts(yield(8, 9).nil?)
                  puts(yield(value: 2).nil?)
                  yield(**{})
                  puts :each_after_three
                rescue Exception
                  puts :each_rescued
                ensure
                  puts :each_ensure
                end
              end
              private :each
            end
            values = (1..4).first(FirstRequested.new)
            puts values.length, values[0], values[1][:value]
            puts (1..4).first(0).length

            $first_entry = [7]
            $first_keyword_value = [9]
            $first_keywords = {value: $first_keyword_value}
            class Range
              def each
                yield $first_entry, :extra
                yield(**{})
                yield(**$first_keywords)
                yield :tail, **$first_keywords
                yield
                :ignored_return
              end
              private :each
            end
            values = (1..4).first(6)
            puts values.length, values[0].equal?($first_entry), values[1].nil?
            puts values[2].equal?($first_keywords), values[2][:value].equal?($first_keyword_value)
            puts values[3], values[4].nil?

            class Range
              def each
                puts :each_without_yield
                :ignored_return
              end
              private :each
            end
            puts (1..4).first(FirstRequested.new).length

            class FirstRetryCount
              def initialize
                @calls = 0
              end
              def to_int
                @calls += 1
                puts :retry_conversion, @calls
                if @calls == 3
                  1
                else
                  0
                end
              end
              private :to_int
            end
            class Range
              def each
                begin
                  yield :initial_stop
                  puts :each_after_stop
                ensure
                  puts :retry_ensure
                  puts(yield(:from_unwind).nil?)
                end
              end
              private :each
            end
            values = (1..4).first(FirstRetryCount.new)
            puts values.length, values[0]
            """, """
            capacity_conversion
            each_enter
            callback_conversion
            true
            true
            each_ensure
            2
            8
            2
            each_enter
            each_ensure
            0
            5
            true
            true
            false
            true
            tail
            true
            capacity_conversion
            each_without_yield
            0
            retry_conversion
            1
            retry_conversion
            2
            retry_ensure
            retry_conversion
            3
            true
            1
            from_unwind
            """ + "\n"),
        ("live-order", """
            module FirstReplacedCount
              def to_int
                puts :new_conversion
                1
              end
              private :to_int
            end
            module FirstCurrentTraversal
              def each
                puts :new_each
                begin
                  puts(yield(:accepted, :discarded).nil?)
                  puts :before_stopping_yield
                  yield :stopping
                  puts :after_stopping_yield
                ensure
                  puts :ensure_before_yield
                  yield :from_ensure
                  puts :ensure_after_yield
                end
              end
              private :each
            end
            class FirstLiveCount
              def to_int
                puts :old_conversion
                FirstLiveCount.prepend(FirstReplacedCount)
                Range.prepend(FirstCurrentTraversal)
                0
              end
              private :to_int
            end
            class Range
              def each
                raise 'used old each'
              end
              private :each
            end
            values = (1..4).first(FirstLiveCount.new)
            puts values.length, values[0]
            """, """
            old_conversion
            new_each
            new_conversion
            true
            before_stopping_yield
            ensure_before_yield
            1
            accepted
            """ + "\n"),
    ];
}
