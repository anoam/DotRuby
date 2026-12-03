using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableFirstTests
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
            class FirstSource
              include Enumerable
              def initialize(values)
                @values = values
              end
              def each(*args)
                raise 'unexpected each arguments' unless args.empty?
                yield(*@values)
                raise 'first did not stop'
              end
              private :each
            end

            class FirstEmpty
              include Enumerable
              def each
                :ignored
              end
            end

            payload = [12]
            hash = {entry: payload}
            puts FirstEmpty.new.first.nil?, FirstSource.new([]).first.nil?
            puts FirstSource.new([false]).first.equal?(false), FirstSource.new([hash]).first.equal?(hash)
            source = FirstSource.new([nil, payload, 3, 4])
            tuple = source.first { raise 'user block called' }
            puts tuple.class, tuple.length, tuple[0].nil?, tuple[1].equal?(payload), tuple.equal?(source.first)

            class << source
              def each
                yield **{}
                raise 'first did not stop on empty keyword yield'
              end
              private :each
            end
            puts source.first(**{}).nil?
            class << source
              def each
                yield 11, **$keyword
              end
              private :each
            end
            $keyword = hash
            tuple = source.first
            puts tuple.length, tuple[0], tuple[1].equal?(hash), tuple[1][:entry].equal?(payload)
            """, """
            true
            true
            true
            true
            Array
            4
            true
            true
            false
            true
            2
            11
            false
            true

            """),
        ("dispatch_count", """
            class FirstMissing
              include Enumerable
              def method_missing(name, *args)
                return super unless name == :each
                puts name, args.length
                yield 12
                yield 13
              end
              def take(n)
                raise 'first called take'
              end
              private :method_missing
              private :take
            end

            class FirstCount
              def to_int
                puts 'convert'
                class << $source
                  def each
                    yield 1, 2
                    yield 3
                  end
                  private :each
                end
                1
              end
              private :to_int
            end

            $source = FirstMissing.new
            puts $source.first, $source.first(3) { raise 'user block called' }
            empty = $source.first(0)
            puts empty.class, empty.length, empty.equal?($source.first(0))
            begin
              $source.first(-1)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              $source.first(1152921504606846976)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              $source.first(0, 0)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              $source.first(count: 0)
            rescue TypeError => error
              puts error.message
            end
            prefix = $source.first(FirstCount.new)
            puts prefix.length, prefix[0].length, prefix[0][1]

            array = [10, 11]
            class << array
              def each
                raise 'Array first called each'
              end
            end
            puts array.first, array.first(1)
            begin
              array.first(-1)
            rescue ArgumentError => error
              puts error.message
            end

            hash = {a: array}
            puts hash.first[0], hash.first(1)[0][1].equal?(array)
            """, """
            each
            0
            each
            0
            12
            12
            13
            Array
            0
            false
            attempt to take negative size
            array size too big
            wrong number of arguments (given 2, expected 0..1)
            no implicit conversion of Hash into Integer
            convert
            1
            2
            2
            10
            10
            negative array size
            a
            true

            """),
        ("lifetime", """
            class FirstEnsured
              include Enumerable
              def each
                $later = ->(value) { yield value }
                begin
                  yield :initial
                  puts 'continued first'
                rescue Exception
                  puts 'rescued first'
                ensure
                  puts 'each ensure'
                  result = yield :ensured
                  puts 'ensure callback returned nil', result.nil?
                end
              end
            end

            class FirstIncomplete
              include Enumerable
              def each
                $incomplete = ->(value) { yield value }
                yield :sole
              end
            end

            source = FirstEnsured.new
            puts source.first
            begin
              $later.call(:expired)
            rescue LocalJumpError => error
              puts error.class, error.message
            end
            prefix = source.first(1)
            puts prefix.length, prefix[0], prefix[1]
            puts $later.call(:extra).nil?, prefix.length, prefix[2]

            partial = FirstIncomplete.new.first(2)
            begin
              $incomplete.call(:threshold)
            rescue LocalJumpError => error
              puts error.message, partial.length, partial[1]
            end
            puts $incomplete.call(:past_threshold).nil?, partial.length, partial[2]
            """, """
            each ensure
            ensured
            LocalJumpError
            unexpected break
            each ensure
            ensure callback returned nil
            true
            2
            initial
            ensured
            true
            3
            extra
            unexpected break
            2
            threshold
            true
            3
            past_threshold

            """),
    ];
}
