using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class EnumerableMembershipTests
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
            class MembershipEntries
              include Enumerable
              def each
                puts((yield **{}).nil?)
                puts((yield $payload).nil?)
                puts((yield $payload, **{}).nil?)
                puts((yield $empty).nil?)
                puts((yield k: $payload).nil?)
                puts((yield 7, **$keyword).nil?)
                puts((yield 1, 2).nil?)
                :ignored
              end
              private :each
            end

            $payload = [99]
            $empty = {}
            $keyword = {k: $payload}
            source = MembershipEntries.new
            puts source.include?(nil)
            puts source.member?($payload)
            puts source.include?($empty)
            puts source.member?(k: $payload)
            puts source.include?([7, $keyword])
            puts source.member?([1, 2])
            puts source.include?(:missing)

            class MembershipTupleEntries
              include Enumerable
              def each
                puts((yield $payload, 2, 3, 4).nil?)
                yield $payload, 2, 3, 4
              end
            end

            class Array
              def ==(other)
                puts length, self[0].equal?($payload), other.equal?($keyword)
                different = !equal?($previous)
                first = $previous.nil?
                $previous = self
                self << :mutation
                different && !first
              end
            end
            puts MembershipTupleEntries.new.member?($keyword), $previous.length
            """, """
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            true
            false
            4
            true
            true
            true
            4
            true
            true
            true
            5

            """),
        ("equality", """
            class MembershipQuery
              def ==(other)
                raise 'query received equality'
              end
            end

            class MembershipEntry
              def ==(other)
                puts 'left equality', other.equal?($query)
                class << self
                  def ==(other)
                    puts 'current equality', other.equal?($query)
                    0
                  end
                  private :==
                end
                false
              end
              private :==
            end

            class MembershipComparisonEntries
              include Enumerable
              def each
                entry = MembershipEntry.new
                puts((yield entry).nil?)
                yield entry
                raise 'continued after equality'
              end
            end

            class MembershipIdentityEntries
              include Enumerable
              def each
                yield $query
                raise 'continued after identity'
              end
            end

            $query = MembershipQuery.new
            puts MembershipComparisonEntries.new.include?($query)
            puts MembershipIdentityEntries.new.member?($query)

            class MembershipRaisingEntry
              def ==(other)
                raise 'equality failed'
              end
            end

            class MembershipRescueEntries
              include Enumerable
              def each
                begin
                  yield MembershipRaisingEntry.new
                rescue RuntimeError => error
                  puts error.message
                  yield 7
                end
              end
            end
            puts MembershipRescueEntries.new.include?(7)
            """, """
            left equality
            true
            true
            current equality
            true
            true
            true
            equality failed
            true

            """),
        ("lifetime", """
            class MembershipRetainedEntries
              include Enumerable
              def each
                $retained = ->(value) { yield value }
                begin
                  puts((yield :initial).nil?)
                rescue Exception
                  puts 'unexpected rescue'
                ensure
                  puts 'each ensure'
                  puts((yield :other).nil?)
                end
                :ignored
              end
            end

            def call_retained(value)
              puts $retained.call(value).nil?
            rescue LocalJumpError => error
              puts error.class, error.message
            end

            source = MembershipRetainedEntries.new
            puts source.include?(:initial)
            call_retained(:missing)
            call_retained(:initial)
            call_retained(:missing)
            puts source.member?(:late)
            call_retained(:missing)
            call_retained(:late)
            call_retained(:missing)

            class MembershipEnsuredEntries
              include Enumerable
              def each
                begin
                  begin
                    yield 3
                  ensure
                    puts 'inner ensure'
                    yield 3
                    raise 'membership stop returned'
                  end
                ensure
                  puts 'outer ensure'
                end
              end
            end
            puts MembershipEnsuredEntries.new.member?(3)
            """, """
            each ensure
            true
            true
            true
            LocalJumpError
            unexpected break
            true
            true
            each ensure
            true
            false
            true
            LocalJumpError
            unexpected break
            true
            inner ensure
            outer ensure
            true

            """),
        ("dispatch_owners", """
            class << Warning
              def warn(message)
                raise 'membership warned about its block'
              end
            end

            class MembershipMissing
              include Enumerable
              def method_missing(name, *args, **kwargs)
                return super unless name == :each
                puts name, args.length, kwargs.length
                yield 11
                raise 'continued missing each'
              end
              def size
                raise 'membership called size'
              end
              private :method_missing
            end

            source = MembershipMissing.new
            puts(source.include?(11) { raise 'membership called its block' })
            begin
              source.member?(**{})
            rescue ArgumentError => error
              puts error.message
            end
            begin
              source.include?(1, k: 3)
            rescue ArgumentError => error
              puts error.message
            end
            class << source
              def each
                puts 'private each'
                yield 12
              end
              private :each
            end
            puts source.member?(12, **{}), source.include?(11)

            class MembershipEmpty
              include Enumerable
              def each
                true
              end
            end
            puts MembershipEmpty.new.include?(nil), MembershipEmpty.new.member?(true)

            array = [1]
            class << array
              def each
                puts 'array each'
                yield 2
              end
            end
            puts array.include?(1), array.include?(2), array.member?(1), array.member?(2)

            hash = {key: 1}
            class << hash
              def each
                raise 'native hash membership called each'
              end
            end
            puts hash.include?(:key), hash.include?(1), hash.member?(:key), hash.member?([:key, 1])
            """, """
            each
            0
            0
            true
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            private each
            private each
            true
            false
            false
            false
            array each
            array each
            true
            false
            false
            true
            true
            false
            true
            false

            """),
    ];
}
