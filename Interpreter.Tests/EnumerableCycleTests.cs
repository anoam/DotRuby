using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableCycleTests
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
            class CyclePacking
              include Enumerable
              def each
                puts 'each'
                puts(yield)
                puts(yield $single)
                puts(yield :first, :second)
                puts(yield :clear, :rest)
                puts(yield :keep, :tuple)
                puts(yield **$empty)
                puts(yield :keyword, **$keyword)
              end
              private :each
            end

            $single = [:single, :entry]
            $empty = {}
            $keyword = {k: :value}
            seen = []
            source = CyclePacking.new
            returned = source.cycle(3) do |entry|
              seen << entry
              if seen.length == 3
                entry[0] = :shrunk
                entry.pop
              end
              if seen.length == 4
                entry.clear
              end
              if seen.length == 5
                entry[1] = :changed
                entry << :added
              end
              :ignored
            end
            puts returned.nil?, seen.length, seen[0].nil?, seen[5].nil?
            puts seen[1].equal?($single), seen[8].equal?($single), seen[15].equal?($single)
            puts seen[2].length, seen[9], seen[16], seen[10].nil?, seen[17].nil?
            puts seen[4].equal?(seen[11]), seen[4].equal?(seen[18]), seen[18].length, seen[18][1], seen[18][2]
            puts seen[6][0], seen[6][1][:k], seen[6][1].equal?($keyword), seen[6].equal?(seen[20])

            class CycleMultiBlock
              include Enumerable
              def each
                yield
                yield [:single, :array]
                yield :multiple, :values
              end
            end

            pairs = []
            CycleMultiBlock.new.cycle(2) { |a, b| pairs << [a, b] }
            puts pairs == [[nil, nil], [:single, :array], [:multiple, :values], [nil, nil], [:single, :array], [:multiple, :values]]
            """, """
            each







            true
            21
            true
            true
            true
            true
            true
            1
            shrunk
            shrunk
            true
            true
            true
            true
            3
            changed
            added
            keyword
            value
            false
            true
            true
            """ + "\n"),
        ("traversal", """
            class CycleTraversal
              include Enumerable
              def each
                puts 'each start'
                puts(yield 1)
                puts(yield 2)
                puts 'each end'
              ensure
                puts 'each ensure'
              end
              def size
                raise 'cycle traversal called size'
              end
            end
            class CycleNoEach
              include Enumerable
            end
            class CycleEmpty
              include Enumerable
              def each
                puts 'empty each'
              end
            end
            class CycleMissingEach
              include Enumerable
              def method_missing(name)
                puts name
                yield 11
              end
              private :method_missing
            end

            source = CycleTraversal.new
            puts CycleNoEach.new.cycle(0) { raise 'unexpected yield' }.nil?
            puts CycleNoEach.new.cycle(-22) { raise 'unexpected yield' }.nil?
            puts CycleEmpty.new.cycle { raise 'unexpected yield' }.nil?
            puts CycleEmpty.new.cycle(nil) { raise 'unexpected yield' }.nil?
            puts CycleMissingEach.new.cycle(2) { |entry| puts entry }.nil?
            seen = []
            puts source.cycle(2.8) { |entry| seen << entry }.nil?
            puts seen == [1, 2, 1, 2]
            puts source.cycle(8) { |entry| break :initial_break if entry == 2 }
            seen = []
            result = source.cycle do |entry|
              seen << entry
              break :endless if seen.length == 5
            end
            puts result, seen == [1, 2, 1, 2, 1]
            seen = []
            result = source.cycle(nil) do |entry|
              seen << entry
              break :explicit_nil if seen.length == 3
            end
            puts result, seen == [1, 2, 1]

            def cycle_return(source)
              source.cycle(2) { return :returned }
              :unexpected
            end
            puts cycle_return(source)
            begin
              source.cycle(2) { raise 'cycle block error' }
            rescue RuntimeError => error
              puts error.message
            end

            again = false
            source.cycle(2) do |entry|
              puts entry
              unless again
                again = true
                redo
              end
              next :next_result
            end
            """, """
            true
            true
            empty each
            true
            empty each
            true
            each
            11
            11
            true
            each start


            each end
            each ensure
            true
            true
            each start

            each ensure
            initial_break
            each start


            each end
            each ensure
            endless
            true
            each start


            each end
            each ensure
            explicit_nil
            true
            each start
            each ensure
            returned
            each start
            each ensure
            cycle block error
            each start
            1
            1

            2

            each end
            each ensure
            1
            2
            """ + "\n"),
        ("snapshot", """
            class CycleSnapshot
              include Enumerable
              def each
                $add_cycle_entry = ->(value) { yield value }
                yield :first
              end
            end

            seen = []
            puts CycleSnapshot.new.cycle(4) { |entry|
              seen << entry
              if seen.length == 2
                puts $add_cycle_entry.call(:added).nil?
              end
            }.nil?
            puts seen == [:first, :first, :added, :first, :first]
            puts $add_cycle_entry.call(:retained).nil?, seen[5]
            """, """
            true
            true
            true
            true
            retained
            """ + "\n"),
        ("size", """
            class CycleCount
              def to_int
                puts 'count'
                $count
              end
              private :to_int
            end
            class CycleSized
              include Enumerable
              def size
                puts 'size'
                $size
              end
              private :size
              def each
                puts 'each'
                yield 7
              end
            end

            source = CycleSized.new
            count = CycleCount.new
            deferred = source.cycle(count)
            missing_count = source.cycle('bad')
            puts deferred.class, deferred.each.equal?(deferred), missing_count.class
            begin
              source.cycle(1, 2)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              missing_count.size
            rescue TypeError => error
              puts error.message
            end
            begin
              missing_count.each { raise 'unexpected yield' }
            rescue TypeError => error
              puts error.message
            end
            $count = 9223372036854775808
            begin
              deferred.size
            rescue RangeError => error
              puts error.message
            end
            $count = :bad_conversion
            begin
              deferred.size
            rescue TypeError => error
              puts error.message
            end

            $count = 3
            [nil, 0, -4, 6, 9223372036854775811, 0.0, -0.0, 1.5, 1.0 / 0.0, 0.0 / 0.0].each do |size|
              $size = size
              value = deferred.size
              puts(value.nil? ? 'nil' : value)
            end
            $size = 2
            $count = 4611686018427387904
            puts deferred.size
            $count = 9223372036854775807
            puts deferred.size
            $size = 1.0 / 0.0
            $count = 4611686018427387904 + 4611686018427387903
            puts deferred.size

            $count = -2
            $size = nil
            puts deferred.size.nil?
            $size = 5.0
            puts deferred.size
            puts deferred.each { raise 'unexpected negative count yield' }.nil?
            $count = 2
            puts deferred.each { |entry| puts entry }.nil?

            [nil, 0, 0.0, false, 5].each do |size|
              $size = size
              value = source.cycle.size
              puts(value.nil? ? 'nil' : value)
              value = source.cycle(nil).size
              puts(value.nil? ? 'nil' : value)
            end
            """, """
            Enumerator
            true
            Enumerator
            wrong number of arguments (given 2, expected 0..1)
            no implicit conversion of String into Integer
            no implicit conversion of String into Integer
            count
            bignum too big to convert into `long'
            count
            can't convert CycleCount to Integer (CycleCount#to_int gives Symbol)
            count
            size
            nil
            count
            size
            0
            count
            size
            -12
            count
            size
            18
            count
            size
            27670116110564327433
            count
            size
            0.0
            count
            size
            -0.0
            count
            size
            4.5
            count
            size
            Infinity
            count
            size
            NaN
            count
            size
            -9223372036854775808
            count
            size
            -2
            count
            size
            -Infinity
            count
            size
            true
            count
            size
            0
            count
            true
            count
            each
            7
            7
            true
            size
            nil
            size
            nil
            size
            0
            size
            0
            size
            Infinity
            size
            Infinity
            size
            Infinity
            size
            Infinity
            size
            Infinity
            size
            Infinity
            """ + "\n"),
        ("dispatch", """
            class CycleMultiplier
              def *(amount)
                puts 'custom product', amount
                :custom_result
              end
              private :*
            end
            class CycleMissingMultiplier
              def method_missing(name, amount)
                puts name, amount
                :missing_result
              end
              private :method_missing
            end
            class CycleSizeHook
              include Enumerable
              def respond_to?(name, priv)
                puts name, priv
                if $install_size
                  $install_size = false
                  class << self
                    def size
                      $size
                    end
                    private :size
                  end
                  true
                else
                  $allows_size
                end
              end
            end

            source = CycleSizeHook.new
            size = source.cycle(2)
            $install_size = true
            $allows_size = true
            $size = CycleMultiplier.new
            puts size.size
            puts source.cycle(4611686018427387904).size
            $size = CycleMissingMultiplier.new
            puts size.size
            $size = 'ab'
            puts size.size
            $size = 5
            puts size.size
            class Integer
              def *(amount)
                puts 'integer override', self, amount
                :integer_result
              end
              private :*
            end
            puts size.size
            $size = 0
            puts size.size
            $size = 4611686018427387904
            puts size.size
            class Float
              def *(amount)
                puts 'float override', self, amount
                :float_result
              end
              private :*
            end
            $size = 0.0
            puts size.size
            $allows_size = false
            puts size.size.nil?
            """, """
            size
            true
            custom product
            2
            custom_result
            size
            true
            custom product
            -4611686018427387904
            custom_result
            size
            true
            *
            2
            missing_result
            size
            true
            abab
            size
            true
            10
            size
            true
            integer override
            5
            2
            integer_result
            size
            true
            0
            size
            true
            integer override
            4611686018427387904
            2
            integer_result
            size
            true
            float override
            0.0
            2
            float_result
            size
            true
            true
            """ + "\n"),
        ("replay", """
            class Hash
              def to_int
                puts 'hash conversion', self[:k]
                self[:k]
              end
              private :to_int
            end
            class CycleReplay
              include Enumerable
              def size
                puts 'size'
                4
              end
              def each
                yield 1
                yield 2
              end
            end

            source = CycleReplay.new
            keyword = source.cycle(k: 2)
            positional = source.cycle({k: 3})
            empty = source.cycle(**{})
            puts keyword.size, positional.size, empty.size
            copy = keyword.each(4)
            puts copy.size.nil?
            begin
              copy.each { raise 'unexpected yield' }
            rescue ArgumentError => error
              puts error.message
            end

            class << source
              def cycle(k:)
                yield k
                :new_cycle
              end
              private :cycle
            end
            puts keyword.each { |entry| puts entry }
            begin
              positional.each { raise 'unexpected yield' }
            rescue ArgumentError => error
              puts error.message
            end

            array = [1, 2]
            class << array
              def each
                raise 'Array cycle called each'
              end
              def size
                raise 'Array cycle called size'
              end
            end
            collected = []
            puts array.cycle(2) { |entry| collected << entry }.nil?
            puts collected == [1, 2, 1, 2], array.cycle(3).size
            puts [].cycle('bad').size

            hash = {a: 1, b: 2}
            entries = []
            puts hash.cycle(2) { |entry| entries << entry }.nil?
            puts entries == [[:a, 1], [:b, 2], [:a, 1], [:b, 2]], entries[0].equal?(entries[2]), hash.cycle(2).size
            """, """
            hash conversion
            2
            size
            hash conversion
            3
            size
            size
            8
            12
            Infinity
            true
            wrong number of arguments (given 2, expected 0..1)
            2
            new_cycle
            wrong number of arguments (given 1, expected 0; required keyword: k)
            true
            true
            6
            0
            true
            true
            true
            4
            """ + "\n"),
        ("numeric_owner", """
            class CycleShadowedSize
              include Enumerable
              def size
                $size
              end
            end

            source = CycleShadowedSize.new
            repeat = source.cycle(3)
            class Numeric
              def *(amount)
                puts 'Numeric override', amount
                :numeric
              end
            end
            class Object
              def *(amount)
                puts 'Object override', amount
                :object
              end
            end
            $size = Object.new
            puts repeat.size
            $size = 5
            puts repeat.size
            $size = 1.5
            puts repeat.size

            module CyclePrependedMultiplier
              def *(amount)
                puts 'prepended override', amount
                :prepended
              end
              private :*
            end
            class Float
              prepend CyclePrependedMultiplier
            end
            puts repeat.size
            """, """
            Object override
            3
            object
            15
            4.5
            prepended override
            3
            prepended
            """ + "\n"),
    ];
}
