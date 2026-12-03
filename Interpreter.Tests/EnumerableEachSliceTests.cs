using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableEachSliceTests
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
        ("packing", """
            class SliceEntries
              include Enumerable

              def each
                puts 'each before'
                puts(yield)
                puts(yield $entry, 9)
                puts(yield **{})
                puts(yield **$keywords)
                puts(yield $entry)
                puts 'each after'
                :source_return
              end

              private :each
            end

            $entry = [11, 12]
            $keywords = {k: $entry}
            slices = []
            source = SliceEntries.new
            returned = source.each_slice(2) do |slice|
              puts 'block'
              slices << slice
              :block_return
            end
            puts returned.equal?(source)
            puts slices.length, slices[0][0].nil?, slices[0][1][0].equal?($entry), slices[0][1][1]
            puts slices[1][0].nil?, slices[1][1][:k].equal?($entry), slices[1][1].equal?($keywords)
            puts slices[2].length, slices[2][0].equal?($entry), slices[0].equal?(slices[1])
            slices[0].clear
            puts slices[1].length

            array = [1, 2, 3]
            seen = []
            puts array.each_slice(2) { |a, b| seen << [a, b] }.equal?(array)
            puts seen == [[1, 2], [3, nil]]
            hash = {a: 1, b: 2, c: 3}
            seen = []
            puts hash.each_slice(2) { |slice| seen << slice }.equal?(hash)
            puts seen == [[[:a, 1], [:b, 2]], [[:c, 3]]]
            """, """
            each before

            block
            block_return

            block
            block_return

            each after
            block
            true
            3
            true
            true
            9
            true
            true
            false
            1
            true
            false
            2
            true
            true
            true
            true
            """ + "\n"),
        ("clamp", """
            class SliceClamp
              include Enumerable
              def size
                puts 'size'
                $reported
              end
              def each
                puts 'each'
                yield 1
                yield 2
                yield 3
                yield 4
                :done
              end
              private :size
              private :each
            end

            source = SliceClamp.new
            [1, 0, -1, 1.0, 9223372036854775808, nil].each do |reported|
              $reported = reported
              lengths = []
              source.each_slice(3) { |slice| lengths << slice.length }
              puts lengths
              puts '-'
            end

            $reported = 0
            seen = []
            source.each_slice(1152921504606846976) { |slice| seen << slice.length }
            puts seen
            $reported = -1
            enum = source.each_slice(1152921504606846976)
            puts enum.size
            begin
              enum.each { raise 'block never runs' }
            rescue ArgumentError => error
              puts error.message
            end

            class SliceSizeHook
              include Enumerable
              def respond_to?(name, priv)
                puts name, priv
                false
              end
              def size
                raise 'size should be suppressed'
              end
              def each
                yield 8
                yield 9
              end
              private :each
            end

            source = SliceSizeHook.new
            puts source.each_slice(2).size.nil?
            source.each_slice(2) { |slice| puts slice.length }

            class SliceLateSize
              include Enumerable
              def respond_to?(name, priv)
                if $install_size
                  $install_size = false
                  class << self
                    def size
                      puts 'late size'
                      1
                    end
                    private :size
                  end
                end
                true
              end
              def each
                yield 11
                yield 12
              end
            end

            $install_size = true
            source = SliceLateSize.new
            puts source.each_slice(3).size
            source.each_slice(3) { |slice| puts slice.length }

            class SliceMissing
              include Enumerable
              def respond_to_missing?(name, priv)
                puts 'optional lookup', name, priv
                true
              end
              def method_missing(name)
                puts 'missing call', name
                if name == :each
                  yield 17
                  yield 18
                  :ignored
                else
                  1
                end
              end
              private :respond_to_missing?
              private :method_missing
            end

            source = SliceMissing.new
            puts source.each_slice(3).size
            source.each_slice(3) { |slice| puts slice.length }
            """, """
            size
            each
            1
            1
            1
            1
            -
            size
            each
            4
            -
            size
            each
            3
            1
            -
            size
            each
            3
            1
            -
            size
            each
            3
            1
            -
            size
            each
            3
            1
            -
            size
            each
            4
            size
            0
            size
            array size too big
            size
            true
            true
            size
            true
            2
            late size
            1
            late size
            1
            1
            optional lookup
            size
            true
            missing call
            size
            1
            optional lookup
            size
            true
            missing call
            size
            missing call
            each
            1
            1
            """ + "\n"),
        ("sizing", """
            class SliceCount
              def to_int
                puts 'to_int'
                $count
              end
              private :to_int
            end

            class SliceSizeSource
              include Enumerable
              def size
                puts 'size'
                $size
              end
              def each
                puts 'each'
                yield 1
                yield 2
                yield 3
              end
              private :size
              private :each
            end

            count = SliceCount.new
            source = SliceSizeSource.new
            $count = 0
            begin
              source.each_slice(count)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.each_slice
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.each_slice(9223372036854775808)
            rescue RangeError => error
              puts error.message
            end

            $count = 3
            enum = source.each_slice(count)
            puts 'created', enum.class, enum.each.equal?(enum)
            copy = enum.each(4)
            puts copy.size.nil?
            begin
              copy.each { raise 'block never runs' }
            rescue ArgumentError => error
              puts error.message
            end

            $size = -7
            puts enum.size
            $size = 9223372036854775811
            puts enum.size
            $size = nil
            puts enum.size.nil?
            $size = 6.75
            puts enum.size
            $size = -6.75
            puts enum.size
            $size = 1.0 / 0.0
            puts enum.size
            $size = -1.0 / 0.0
            puts enum.size
            $size = 0.0 / 0.0
            begin
              enum.size
            rescue FloatDomainError => error
              puts error.message
            end
            $size = 0
            $count = 0
            begin
              enum.size
            rescue ArgumentError => error
              puts error.message
            end

            class SliceCustomSize
              def +(addend)
                puts 'plus', addend
                $division_receiver
              end
              private :+
            end

            class SliceDivision
              def div(divisor)
                puts 'div', divisor
                :custom_size
              end
              private :div
            end

            $division_receiver = SliceDivision.new
            $size = SliceCustomSize.new
            $count = 2
            puts enum.size
            $division_receiver = -5
            puts enum.size
            $size = 5
            array = []
            puts enum.each { |slice| array << slice.length }.equal?(source)
            puts array

            class << source
              def each_slice(value)
                puts 'replacement', value.equal?($original_count)
                yield 88
                :replacement_return
              end
              private :each_slice
            end
            $original_count = count
            puts enum.each { |value| puts value }
            puts source.respond_to?(:each_slice)
            """, """
            to_int
            invalid slice size
            wrong number of arguments (given 0, expected 1)
            bignum too big to convert into `long'
            to_int
            created
            Enumerator
            true
            true
            wrong number of arguments (given 2, expected 1)
            to_int
            size
            -2
            to_int
            size
            3074457345618258604
            to_int
            size
            true
            to_int
            size
            2
            to_int
            size
            -2
            to_int
            size
            Infinity
            to_int
            size
            -Infinity
            to_int
            size
            NaN
            to_int
            invalid slice size
            to_int
            size
            plus
            1
            div
            2
            custom_size
            to_int
            size
            plus
            1
            -3
            to_int
            size
            each
            true
            2
            1
            replacement
            true
            88
            replacement_return
            false
            """ + "\n"),
        ("control", """
            class SliceRetained
              include Enumerable

              def each
                $slice_callback = ->(entry) { yield entry }
                puts 'each before'
                puts((yield 1).nil?)
                puts 'each after'
              ensure
                puts 'each ensure'
              end
              private :each
            end

            source = SliceRetained.new
            seen = []
            source.each_slice(2) do |slice|
              seen << slice
              :saved_result
            end
            first = seen[0]
            puts seen.length, first.length
            puts $slice_callback.call(2)
            puts seen.length, first.length, first.equal?(seen[1])
            puts $slice_callback.call(3).nil?, first.length

            source.each_slice(2) do |first, second|
              puts first, second.nil?
              :destructured
            end
            puts $slice_callback.call(2)
            puts $slice_callback.call(3).nil?
            puts $slice_callback.call(4)

            class SliceControl
              include Enumerable

              def each
                puts 'each before'
                puts(yield 1)
                puts(yield 2)
                puts(yield 3)
                puts 'each after'
              ensure
                puts 'each ensure'
              end
            end

            source = SliceControl.new
            puts source.each_slice(2) { break :full_break }
            puts source.each_slice(4) { break :tail_break }
            begin
              source.each_slice(2) { raise 'full error' }
            rescue RuntimeError => error
              puts error.message
            end
            def slice_return(source)
              source.each_slice(4) { return :tail_return }
              :unexpected
            end
            puts slice_return(source)

            again = false
            source.each_slice(2) do |a, b|
              puts a, b.nil?
              unless again
                again = true
                redo
              end
              next :next_result
            end
            """, """
            each before
            true
            each after
            each ensure
            1
            1
            saved_result
            2
            2
            true
            true
            2
            each before
            true
            each after
            each ensure
            1
            true
            1
            false
            destructured
            true
            3
            false
            destructured
            each before

            each ensure
            full_break
            each before



            each after
            each ensure
            tail_break
            each before

            each ensure
            full error
            each before



            each after
            each ensure
            tail_return
            each before

            1
            false
            1
            false
            next_result

            each after
            each ensure
            3
            true
            """ + "\n"),
        ("numeric_hooks", """
            class SliceNumericSize
              include Enumerable
              def size
                $size
              end
            end

            enum = SliceNumericSize.new.each_slice(3)
            class Integer
              def +(other)
                raise 'integer plus must be native'
              end
              def div(other)
                raise 'integer div must be native'
              end
            end
            $size = -7
            puts enum.size

            class SliceFloor
              def floor
                puts 'floor'
                :floored
              end
              private :floor
            end

            class Float
              def infinite?
                puts 'infinite hook'
                $infinite
              end
              def +(offset)
                puts 'float plus', offset
                self
              end
              def /(divisor)
                puts 'float quotient', divisor
                $quotient
              end
              private :infinite?
              private :+
              private :/
            end

            class Integer
              def ==(other)
                puts 'equals', self, other
                $zero
              end
            end

            $size = 3.25
            $infinite = true
            puts enum.size.equal?($size)
            $infinite = false
            $zero = false
            $quotient = SliceFloor.new
            puts enum.size
            $quotient = -4
            puts enum.size
            $zero = true
            begin
              enum.size
            rescue ZeroDivisionError => error
              puts error.message
            end

            class Float
              def div(divisor)
                puts 'float div', divisor
                :float_division
              end
              private :div
            end
            puts enum.size
            """, """
            -2
            infinite hook
            true
            infinite hook
            float plus
            2
            equals
            0
            3
            float quotient
            3
            floor
            floored
            infinite hook
            float plus
            2
            equals
            0
            3
            float quotient
            3
            -4
            infinite hook
            float plus
            2
            equals
            0
            3
            divided by 0
            infinite hook
            float plus
            2
            float div
            3
            float_division
            """ + "\n"),
        ("keyword_replay", """
            class Hash
              def to_int
                puts 'hash conversion', self[:k]
                self[:k]
              end
              private :to_int
            end

            class SliceKeywordSource
              include Enumerable
              def size
                4
              end
            end
            source = SliceKeywordSource.new
            keyword = source.each_slice(k: 2)
            positional = source.each_slice({k: 2})
            puts keyword.size, positional.size
            begin
              source.each_slice(**{})
            rescue ArgumentError => error
              puts error.message
            end

            class << source
              def each_slice(k:)
                yield k
                :replayed
              end
              private :each_slice
            end
            puts keyword.each { |value| puts value }
            begin
              positional.each { raise 'block never runs' }
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            hash conversion
            2
            hash conversion
            2
            hash conversion
            2
            hash conversion
            2
            2
            2
            wrong number of arguments (given 0, expected 1)
            2
            replayed
            wrong number of arguments (given 1, expected 0; required keyword: k)
            """ + "\n"),
        ("numeric_successor", """
            class SliceSuccessorQuotient < Numeric
              def to_f
                puts "quotient to_f"
                -2.25
              end
              private :to_f
              def method_missing(name)
                puts "unexpected fallback", name
                :missing
              end
              private :method_missing
            end
            class SliceSuccessorSize < Numeric
              def +(delta)
                puts "size plus", delta
                self
              end
              def /(divisor)
                puts "size slash", divisor
                SliceSuccessorQuotient.new
              end
              private :+
              private :/
            end
            class SliceSuccessorReceiver
              include Enumerable
              def size
                SliceSuccessorSize.new
              end
            end
            puts SliceSuccessorReceiver.new.each_slice(3).size
            """, """
            size plus
            2
            size slash
            3
            quotient to_f
            -3
            """ + "\n"),
        ("numeric_reentry", """
            class SliceRecursiveSize < Numeric
              def +(delta)
                self
              end
              def /(divisor)
                puts "divide"
                $slice_recursion.size
              end
              def to_s
                "recursive size"
              end
              private :+
              private :/
            end
            class SliceRecursiveReceiver
              include Enumerable
              def size
                $slice_size
              end
            end
            $slice_size = SliceRecursiveSize.new
            $slice_recursion = SliceRecursiveReceiver.new.each_slice(3)
            begin
              $slice_recursion.size
            rescue NameError => error
              puts error.class, error.message
            end
            """, """
            divide
            NameError
            recursive size/3
            """ + "\n"),
    ];
}
