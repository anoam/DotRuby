using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeOverlapTests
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

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadsStoredRangeSubclassSlots(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        RubyObject Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            return code.Execute();
        }

        Run("""
            class Subrange < Range
              def begin; raise 'begin'; end
              def end; raise 'end'; end
              def exclude_end?; raise 'exclude_end?'; end
            end
            $subrange = Subrange.new(2, 5, true)
            """);
        Run("puts((0..2).overlap?($subrange), $subrange.overlap?(5..6), $subrange.overlap?($subrange))");
        Assert.Equal("true\nfalse\ntrue\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("beginless", """
            class Finish
              def <=>(other)
                puts :finish, other.class
                raise 'end comparison' if $raise
                $answer
              end
              private :<=>
            end
            left = (...Finish.new)
            right = (..Finish.new)
            all = (nil..nil)
            $answer = false
            puts left.overlap?(right), left.overlap?(all)
            $answer = nil
            puts left.overlap?(right)
            $raise = true
            begin
              left.overlap?(right)
            rescue RuntimeError => e
              puts e.message
            end
            class NilClass
              def <=>(other); puts :nil_end, other.class; false; end
              private :<=>
            end
            puts all.overlap?(right), all.overlap?(all)
            """, """
            finish
            Finish
            finish
            NilClass
            true
            true
            finish
            Finish
            false
            finish
            Finish
            end comparison
            nil_end
            Finish
            nil_end
            NilClass
            true
            true
            """ + "\n"),
        ("bounds", """
            class Range
              def begin; raise 'reader'; end
              def end; raise 'reader'; end
              def exclude_end?; raise 'reader'; end
              def each; raise 'each'; end
              def cover?(value); raise 'cover'; end
            end
            puts((0..2).overlap?(2..4), (0...2).overlap?(2..4))
            puts((2..4).overlap?(0..2), (2..4).overlap?(0...2))
            puts((4..1).overlap?(0..5), (0..5).overlap?(4..1))
            puts((2...2).overlap?(0..4), (0..4).overlap?(2...2))
            puts((2..2).overlap?(2..2), ('a'..'e').overlap?('b'...'c'))
            puts((0..1).overlap?('a'..'b'), (1..).overlap?('a'..))
            puts((1..).overlap?(...1), (..1).overlap?(1..))
            puts((nil..nil).overlap?(1..), (nil..nil).overlap?(..1))
            puts((..1).overlap?(nil..nil), (nil...nil).overlap?(nil..nil))
            puts((4..1).overlap?(..0), (..4).overlap?(4..1))
            """, """
            true
            false
            true
            false
            false
            false
            false
            false
            true
            true
            false
            false
            false
            true
            true
            false
            false
            true
            false
            false
            """ + "\n"),
        ("control-block", """
            module EntryInitializer
              def initialize(text)
                puts self.class
                begin
                  yield :initializer
                rescue LocalJumpError
                  puts :absent
                end
                puts :finishing
                super(text)
              end
            end
            ArgumentError.prepend(EntryInitializer)
            TypeError.prepend(EntryInitializer)
            range = (0..1)
            puts(range.overlap?(nil) { |tag| puts tag; break :type_break })
            puts(range.overlap? { |tag| puts tag; break :arity_break })
            begin
              range.overlap?(nil, nil) { raise 'block error' }
            rescue RuntimeError => e
              puts e.message
            end
            begin
              range.overlap?(nil)
            rescue TypeError => e
              puts e.message
            end
            class Edge
              def <=>(other)
                begin
                  yield
                rescue LocalJumpError
                  puts :compare_without_block
                end
                0
              end
            end
            puts((Edge.new..).overlap?(Edge.new..) { raise 'comparison block' })
            """, """
            TypeError
            initializer
            type_break
            ArgumentError
            initializer
            arity_break
            ArgumentError
            block error
            TypeError
            absent
            finishing
            wrong argument type NilClass (expected Range)
            compare_without_block
            true
            """ + "\n"),
        ("current", """
            module NewEdge
              def <=>(other)
                puts :replacement, @name, other.name
                -1
              end
              private :<=>
            end
            class Edge
              def initialize(name); @name = name; end
              def name; @name; end
              def <=>(other)
                if $install
                  puts :install, @name, other.name
                  Edge.prepend(NewEdge)
                end
                -1
              end
            end
            left = (Edge.new(:a)..Edge.new(:b))
            right = (Edge.new(:c)..Edge.new(:d))
            $install = true
            puts left.overlap?(right) { raise 'block' }
            """, """
            install
            a
            d
            replacement
            c
            b
            replacement
            a
            c
            replacement
            a
            b
            replacement
            c
            d
            true
            """ + "\n"),
        ("entry", """
            class Pretender
              def class; raise 'class'; end
              def is_a?(type); raise 'is_a?'; end
              def to_range; raise 'to_range'; end
            end
            range = (0..1)
            [nil, false, 1, Pretender.new, Range].each do |other|
              begin
                range.overlap?(other)
              rescue TypeError => e
                puts e.message
              end
            end
            begin
              range.overlap?
            rescue ArgumentError => e
              puts e.message
            end
            begin
              range.overlap?(nil, nil)
            rescue ArgumentError => e
              puts e.message
            end
            begin
              range.overlap?(bad: true)
            rescue TypeError => e
              puts e.message
            end
            puts range.overlap?(range, **{}) { raise 'block' }
            """, """
            wrong argument type NilClass (expected Range)
            wrong argument type FalseClass (expected Range)
            wrong argument type Integer (expected Range)
            wrong argument type Pretender (expected Range)
            wrong argument type Class (expected Range)
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            wrong argument type Hash (expected Range)
            true
            """ + "\n"),
        ("error-messages", """
            module Labels
              class È; end
            end
            def capture(expected)
              yield
            rescue ArgumentError, TypeError => error
              text = error.message
              puts error.class, text.encoding.name, text.bytes == expected.bytes
              puts text.equal?(error.message)
              text << "!"
              puts error.message == (expected + "!")
            end
            range = (0..1)
            capture("wrong number of arguments (given 0, expected 1)") { range.overlap? }
            capture("wrong argument type NilClass (expected Range)") { range.overlap?(nil) }
            capture("wrong argument type Labels::È (expected Range)") { range.overlap?(Labels::È.new) }
            $replacement = "\xFF".force_encoding("UTF-8")
            [TypeError, ArgumentError].each do |type|
              e = type.new($replacement)
              puts e.message.equal?($replacement), e.message.bytes.join(",")
            end
            class TypeError
              def initialize(original)
                puts :type_init, original.encoding.name
                super($replacement)
              end
              private :initialize
            end
            class ArgumentError
              def initialize(original)
                puts :arity_init, original.encoding.name
                original << "?"
                super(original)
              end
            end
            begin
              range.overlap?(nil)
            rescue TypeError => error
              puts error.message.equal?($replacement), error.message.bytes.join(",")
            end
            capture("wrong number of arguments (given 2, expected 1)?") { range.overlap?(range, k: 1) }
            """, """
            ArgumentError
            ASCII-8BIT
            true
            true
            true
            TypeError
            ASCII-8BIT
            true
            true
            true
            TypeError
            UTF-8
            true
            true
            true
            true
            255
            true
            255
            type_init
            ASCII-8BIT
            true
            255
            arity_init
            ASCII-8BIT
            ArgumentError
            ASCII-8BIT
            true
            true
            true
            """ + "\n"),
        ("order", """
            class Edge
              def initialize(name); @name = name; end
              def name; @name; end
              def <=>(other)
                return 0 unless $enabled
                puts "#{@name}/#{other.name}"
                result = $steps.shift
                raise 'comparison' if result == :raise
                result
              end
              private :<=>
            end
            a = Edge.new(:a)
            b = Edge.new(:b)
            c = Edge.new(:c)
            d = Edge.new(:d)
            left = (a..b)
            right = (c...d)
            $enabled = true
            def run(left, right, steps)
              $steps = steps
              puts left.overlap?(right)
            rescue RuntimeError => e
              puts e.message
            end
            run(left, right, [0])
            run(left, right, [-1, nil])
            run(left, right, [-1, 0, nil])
            run(left, right, [-1, 0, 0, :raise])
            run(left, right, [-1, -1, 1, 1, :raise])
            run(left, right, [-1, -1, 1, -1, 0])
            run(left, right, [-1, -1, -1, 0, -1])
            run(left, right, [-1, -1, 1, -1, :raise])
            run(left, left, [-1, -1, 0])
            """, """
            a/d
            false
            a/d
            c/b
            false
            a/d
            c/b
            a/c
            false
            a/d
            c/b
            a/c
            true
            a/d
            c/b
            a/c
            a/b
            false
            a/d
            c/b
            a/c
            a/b
            c/d
            false
            a/d
            c/b
            a/c
            a/b
            c/d
            true
            a/d
            c/b
            a/c
            a/b
            c/d
            comparison
            a/b
            a/b
            a/a
            true
            """ + "\n"),
        ("recursive", """
            class Edge
              def <=>(other); $left.overlap?($right); end
            end
            $left = (Edge.new..)
            $right = (Edge.new..)
            begin
              $left.overlap?($right)
            rescue SystemStackError => e
              puts e.class
            end
            puts((0..1).overlap?(1..2))
            """, """
            SystemStackError
            true
            """ + "\n"),
        ("signs", """
            class Marker
              def >(zero); puts :greater, zero; $positive; end
              def <(zero); puts :less, zero; raise 'less' if $fail; $negative; end
              private :>
              private :<
            end
            class Edge
              def <=>(other); puts :compare; $result; end
              private :<=>
            end
            left = (Edge.new..)
            right = (Edge.new..)
            $result = Marker.new
            $positive = :yes
            puts left.overlap?(right)
            $positive = false
            $negative = :yes
            puts left.overlap?(right)
            $negative = nil
            puts left.overlap?(right)
            $fail = true
            begin
              left.overlap?(right)
            rescue RuntimeError => e
              puts e.message
            end
            $result = false
            begin
              left.overlap?(right)
            rescue NoMethodError => e
              puts e.class
            end
            class Integer
              def >(zero); raise 'integer >'; end
              def <(zero); raise 'integer <'; end
            end
            $result = 9999999999999999999999
            puts left.overlap?(right)
            $result = -9999999999999999999999
            puts left.overlap?(right)
            """, """
            compare
            greater
            0
            true
            compare
            greater
            0
            less
            0
            true
            compare
            greater
            0
            less
            0
            true
            compare
            greater
            0
            less
            0
            less
            compare
            NoMethodError
            compare
            true
            compare
            true
            """ + "\n"),
    ];
}
