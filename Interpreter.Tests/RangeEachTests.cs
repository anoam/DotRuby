using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeEachTests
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
        ("integers", """
            def show_range(range)
              seen = []
              result = range.each { |value| seen << value }
              puts result.equal?(range), seen.length
              seen.each { |value| puts value }
            end

            show_range(1..3)
            show_range(1...3)
            show_range(2..2)
            show_range(2...2)
            show_range(4..1)
            show_range(4611686018427387902..4611686018427387906)
            show_range(-4611686018427387906...-4611686018427387902)
            show_range(-4611686018427387902..-4611686018427387906)
            show_range(4611686018427387906..-4611686018427387906)
            show_range(0..-4611686018427387906)
            show_range(100000000000000000001...100000000000000000003)
            show_range(-100000000000000000003..-100000000000000000001)

            first = 100000000000000000000
            last = 100000000000000000001
            r = (first..last)
            r.each { |value| puts value.equal?(first), value.equal?(last) }
            r = (-4611686018427387905..)
            puts(r.each { |value| break value if value > -4611686018427387905 })
            r = (4611686018427387903...)
            puts(r.each { |value| break value if value > 4611686018427387903 })
            r = (first..)
            puts(r.each { |value| break value.equal?(first) })
            r = (first..1000000000000000000000000000000000000)
            puts(r.each { |value| break value.equal?(first) })

            fixed = (1..2)
            wide = (4611686018427387903..4611686018427387904)
            class Integer
              def +(other)
                raise 'integer walk sent +'
              end
              def <=>(other)
                raise 'integer walk sent <=>'
              end
              def succ
                raise 'integer walk sent succ'
              end
              def respond_to?(name)
                raise 'integer walk probed a method'
              end
            end
            fixed.each { |value| puts value.to_s }
            wide.each { |value| puts value.to_s }
            """, """
            true
            3
            1
            2
            3
            true
            2
            1
            2
            true
            1
            2
            true
            0
            true
            0
            true
            5
            4611686018427387902
            4611686018427387903
            4611686018427387904
            4611686018427387905
            4611686018427387906
            true
            4
            -4611686018427387906
            -4611686018427387905
            -4611686018427387904
            -4611686018427387903
            true
            0
            true
            0
            true
            0
            true
            2
            100000000000000000001
            100000000000000000002
            true
            3
            -100000000000000000003
            -100000000000000000002
            -100000000000000000001
            true
            false
            false
            false
            -4611686018427387904
            4611686018427387904
            true
            true
            1
            2
            4611686018427387903
            4611686018427387904
            """ + "\n"),
        ("mixed", """
            def show_mixed(range)
              puts :walk
              range.each { |value| puts value }
            end

            show_mixed(1..3.0)
            show_mixed(1...3.0)
            show_mixed(1..3.5)
            show_mixed(1..0.5)
            show_mixed(4611686018427387903..4611686018427387904.0)
            puts 4611686018427387903.succ
            puts -4611686018427387905.succ
            begin
              1.succ(:extra)
            rescue ArgumentError => error
              puts error.class, error.message
            end

            class Integer
              def +(other)
                raise 'native successor sent +'
              end
            end
            puts 2.succ
            show_mixed(1..3.0)

            module IntegerSuccessorTrace
              def succ
                puts :current_successor
                super
              end
            end
            class Integer
              prepend IntegerSuccessorTrace
            end
            puts 2.succ
            show_mixed(1..3.0)
            """, """
            walk
            1
            2
            3
            walk
            1
            2
            walk
            1
            2
            3
            walk
            walk
            4611686018427387903
            4611686018427387904
            4611686018427387904
            -4611686018427387904
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            3
            walk
            1
            2
            3
            current_successor
            3
            walk
            1
            current_successor
            2
            current_successor
            3
            """ + "\n"),
        ("discrete", """
            class WalkSign
              def >(zero)
                puts :sign_greater
                false
              end
              def <(zero)
                puts :sign_less
                true
              end
              private :>
              private :<
            end

            class WalkNode
              def initialize(value)
                @value = value
              end
              def value
                @value
              end
              def respond_to?(name, private_methods = false)
                puts :probe, name, private_methods
                name == :to_str || name == :succ
              end
              def to_str
                puts :to_str
                nil
              end
              def <=>(other)
                puts :compare, @value, other.value
                @value <=> other.value
              end
              def succ
                puts :succ, @value
                WalkNode.new(@value + 1)
              end
              private :respond_to?
              private :to_str
              private :<=>
              private :succ
            end

            first = WalkNode.new(1)
            last = WalkNode.new(3)
            r = (first..last)
            puts(r.each { |value| puts :yield, value.value, value.equal?(first), value.equal?(last) }.equal?(r))
            r = (first...last)
            r.each { |value| puts :exclusive, value.value }
            r = (last..first)
            r.each { |value| raise 'descending range yielded' }
            r = (first..)
            r.each do |value|
              puts :endless, value.value
              break if value.value == 2
            end

            first = WalkNode.new(1)
            second = WalkNode.new(2)
            r = (first..last)
            $next_walk_node = second
            class << first
              def succ
                puts :redefined_succ
                $next_walk_node
              end
              def <=>(other)
                WalkSign.new
              end
              private :succ
              private :<=>
            end
            class << second
              def <=>(other)
                puts :nil_comparison
                nil
              end
              private :<=>
            end
            r.each { |value| puts :before_nil, value.value }
            """, """
            compare
            1
            3
            probe
            to_str
            true
            to_str
            probe
            succ
            false
            compare
            1
            3
            yield
            1
            true
            false
            succ
            1
            compare
            2
            3
            yield
            2
            false
            false
            succ
            2
            compare
            3
            3
            yield
            3
            false
            false
            true
            compare
            1
            3
            probe
            to_str
            true
            to_str
            probe
            succ
            false
            compare
            1
            3
            exclusive
            1
            succ
            1
            compare
            2
            3
            exclusive
            2
            succ
            2
            compare
            3
            3
            compare
            3
            1
            probe
            to_str
            true
            to_str
            probe
            succ
            false
            compare
            3
            1
            probe
            to_str
            true
            to_str
            probe
            succ
            false
            endless
            1
            succ
            1
            endless
            2
            compare
            1
            3
            probe
            to_str
            true
            to_str
            probe
            succ
            false
            sign_greater
            sign_less
            before_nil
            1
            redefined_succ
            nil_comparison
            """ + "\n"),
        ("probes", """
            def report_iteration_error(range)
              begin
                range.each { |value| puts value }
              rescue TypeError => error
                puts error.class, error.message
              rescue ArgumentError => error
                puts error.class, error.message
              end
            end

            report_iteration_error(..4)
            report_iteration_error(1.0..3)
            report_iteration_error(1.0..)

            class PrivateWalk
              def succ
                raise 'private successor called without admission'
              end
              private :succ
            end
            report_iteration_error(PrivateWalk.new..)

            class MissingWalk
              def respond_to_missing?(name, allow_private)
                puts :missing_probe, name, allow_private
                name == :succ
              end
              def method_missing(name)
                puts :missing_call, name
                :sentinel
              end
              private :respond_to_missing?
              private :method_missing
            end
            first = MissingWalk.new
            r = (first..)
            puts(r.each { |value| break value if value == :sentinel })

            class RefusedWalk
              def respond_to?(name, include_private = false)
                puts :refused_probe, name, include_private
                false
              end
              def to_str
                raise 'refused to_str was called'
              end
              def succ
                raise 'refused succ was called'
              end
            end
            report_iteration_error(RefusedWalk.new..)

            class InvalidWalk
              def to_str
                puts :invalid_to_str
                :invalid
              end
              def succ
                raise 'invalid conversion reached succ'
              end
              private :to_str
            end
            report_iteration_error(InvalidWalk.new..)

            class TwoArgumentWalk
              def respond_to?(name, include_private)
                puts :two_argument_probe, name, include_private
                false
              end
              def succ
                raise 'two-argument probe reached succ'
              end
            end
            report_iteration_error(TwoArgumentWalk.new..)

            class Float
              def succ
                self + 1.0
              end
            end
            (1.0..2.0).each { |value| puts value }
            """, """
            TypeError
            can't iterate from NilClass
            TypeError
            can't iterate from Float
            TypeError
            can't iterate from Float
            TypeError
            can't iterate from PrivateWalk
            missing_probe
            to_str
            true
            missing_probe
            succ
            false
            missing_call
            succ
            sentinel
            refused_probe
            to_str
            true
            refused_probe
            succ
            false
            TypeError
            can't iterate from RefusedWalk
            invalid_to_str
            TypeError
            can't convert InvalidWalk to String (InvalidWalk#to_str gives Symbol)
            two_argument_probe
            to_str
            true
            ArgumentError
            wrong number of arguments (given 1, expected 2)
            1.0
            2.0
            """ + "\n"),
        ("enumerator", """
            range = (2..4)
            enumerator = range.each(**{})
            puts enumerator.class, enumerator.equal?(enumerator.each)
            puts enumerator.size, range.map.size
            copy = enumerator.each(:extra)
            puts copy.size.nil?
            begin
              range.each(1)
            rescue ArgumentError => error
              puts error.class, error.message
            end
            begin
              range.each(extra: true) { |value| raise 'argument error yielded' }
            rescue ArgumentError => error
              puts error.class, error.message
            end

            floating = (1.0..3.0).each
            puts floating.size
            begin
              floating.each { |value| raise 'float range yielded' }
            rescue TypeError => error
              puts error.class, error.message
            end
            open_range = (..4).each
            puts open_range.size
            object_range = (Object.new..).each
            puts object_range.size.nil?
            puts(range.each { |value| puts value }.equal?(range))

            class Range
              def size
                puts :public_size
                99
              end
              def begin
                raise 'range read public begin'
              end
              def end
                raise 'range read public end'
              end
              def exclude_end?
                raise 'range read public exclude_end?'
              end
            end
            puts enumerator.size, range.map.size
            puts(range.each { |value| puts value }.equal?(range))

            class Range
              def each(value = :default)
                puts :private_each, value
                yield value
                :replacement_result
              end
              private :each
            end
            puts enumerator.size
            puts(enumerator.each { |value| puts :replay, value })
            puts(copy.each { |value| puts :replay_copy, value })
            """, """
            Enumerator
            true
            3
            3
            true
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            3
            TypeError
            can't iterate from Float
            Infinity
            true
            2
            3
            4
            true
            public_size
            3
            99
            2
            3
            4
            true
            3
            private_each
            default
            replay
            default
            replacement_result
            private_each
            extra
            replay_copy
            extra
            replacement_result
            """ + "\n"),
        ("control", """
            range = (1..4)
            result = range.each do |value|
              begin
                puts :yield, value
                next if value == 1
                break :break_result if value == 2
              ensure
                puts :ensure, value
              end
            end
            puts result

            def leave_range(range)
              range.each do |value|
                begin
                  return value
                ensure
                  puts :return_ensure
                end
              end
              :unexpected
            end
            puts leave_range(9..)

            result = catch(:stop) do
              (1..).each do |value|
                begin
                  throw :stop, value
                ensure
                  puts :throw_ensure
                end
              end
            end
            puts result

            range = (2..3)
            puts(range.each do |outer|
              inner = (7..).each { |value| break value }
              puts outer, inner
            end.equal?(range))
            """, """
            yield
            1
            ensure
            1
            yield
            2
            ensure
            2
            break_result
            return_ensure
            9
            throw_ensure
            1
            2
            7
            3
            7
            true
            """ + "\n"),
    ];
}
