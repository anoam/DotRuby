using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeCountTests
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
        ("size", """
            def show_count
              puts yield
            rescue TypeError => error
              puts error.class, error.message
            rescue ArgumentError => error
              puts error.class, error.message
            end

            puts 1.integer?, 100000000000000000000.integer?, 1.0.integer?
            show_count { 1.integer?(1) }
            show_count { 1.0.integer?(value: 1) }

            puts (1..3).count, (1...3).count, (3...3).count, (4..1).count
            puts (-100000000000000000000..100000000000000000000).count
            puts (1..3.2).count, (1...3.2).count
            show_count { (1.0..3).count }
            puts ('a'..'c').count, (:a..:c).count

            class Range
              def begin
                raise 'called public begin'
              end
              def end
                raise 'called public end'
              end
              def size
                raise 'called public size'
              end
              def each
                raise 'called each'
              end
              private :size
              private :each
            end

            class Integer
              def integer?
                raise 'called Integer#integer?'
              end
            end

            puts (1..3.2).count, (100000000000000000000..100000000000000000002).count
            puts ('a'..).count, (..'c').count, (nil..nil).count
            """, """
            true
            true
            false
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            3
            2
            0
            0
            200000000000000000001
            3
            3
            TypeError
            can't iterate from Float
            3
            3
            3
            3
            Infinity
            Infinity
            Infinity
            """ + "\n"),
        ("predicate", """
            class Range
              def each
                puts :current_each
                yield :a
                yield :b
                yield :a
              end
              private :each

              def size
                raise 'called public size'
              end
            end

            puts (1.0..3).count

            class Float
              def integer?
                puts :private_truthy
                0
              end
              private :integer?
            end

            puts (1.0..5).count, (1..3.2).count
            puts (1.0..).count, (..3.2).count

            class Float
              def integer?
                puts :inherited_default
                super
              end
              private :integer?
            end

            puts (1.0..5).count

            class String
              def integer?
                puts :truthy_but_nonnumeric
                true
              end
              private :integer?
            end

            puts ('a'..'d').count

            class Float
              def respond_to?(name, include_private)
                puts :declined, name, include_private
                false
              end

              def integer?
                raise 'called declined integer?'
              end
            end

            puts (1.0..5).count
            """, """
            current_each
            3
            private_truthy
            5
            3
            Infinity
            Infinity
            inherited_default
            current_each
            3
            truthy_but_nonnumeric
            current_each
            3
            declined
            integer?
            true
            current_each
            3
            """ + "\n"),
        ("optional-hook", """
            class RangeCountEndpoint
              def <=>(other)
                0
              end

              def respond_to_missing?(name, include_private)
                puts :missing_query, name, include_private
                name == :integer?
              end

              def method_missing(name, *arguments)
                puts :missing_predicate, name, arguments.length
                :truthy
              end

              private :respond_to_missing?
              private :method_missing
            end

            class Range
              def each
                yield :fallback
              end
            end

            endpoint = RangeCountEndpoint.new
            puts (endpoint..endpoint).count

            class RangeCountEndpoint
              def respond_to_missing?(name, include_private)
                puts :deny_missing, name, include_private
                false
              end
            end

            puts (endpoint..endpoint).count

            class RangeCountEndpoint
              def integer?
                raise 'integer? failed'
              end
              private :integer?
            end

            begin
              (endpoint..endpoint).count
            rescue RuntimeError => error
              puts error.class, error.message
            end
            """, """
            missing_query
            integer?
            true
            missing_predicate
            integer?
            0
            1
            deny_missing
            integer?
            true
            1
            RuntimeError
            integer? failed
            """ + "\n"),
        ("super", """
            class Range
              def each
                puts :enumerable_each
                yield :a
                yield :b
                yield :a
              end
              private :each
            end

            puts (1..).count(:a), (..3).count { |x| x == :a }
            begin
              (1..3).count(1, 2)
            rescue ArgumentError => error
              puts error.class, error.message
            end

            module RangeCountIncluded
              def count(*args, **keywords)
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
              rescue LocalJumpError
                :included_result
              end
              private :count
            end

            module RangeCountPrepended
              def count(*args, **keywords)
                puts :prepended
                super
              end
            end

            class Range
              include RangeCountIncluded
              prepend RangeCountPrepended
            end

            range = (1..3)
            puts range.count(**{})
            puts range.count(value: 2)
            puts range.count(value: 4) { |arg| arg }
            puts range.count(2) { |arg| arg }
            puts range.count { |arg| arg }
            puts range.count(1, 2)

            module RangeCountIncluded
              def count(*args)
                puts :current_replacement, args.length
                yield :replacement_yield
              end
              private :count
            end

            puts range.count { |arg| arg }
            """, """
            enumerable_each
            enumerable_each
            2
            2
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            prepended
            3
            prepended
            included
            1
            0
            Hash
            2
            included_result
            prepended
            included
            1
            0
            Hash
            4
            ancestor_yield
            prepended
            included
            1
            0
            Integer
            2
            ancestor_yield
            prepended
            included
            0
            0
            ancestor_yield
            prepended
            included
            2
            0
            Integer
            1
            included_result
            prepended
            current_replacement
            0
            replacement_yield
            """ + "\n"),
    ];
}
