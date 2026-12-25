using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeEqlTests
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
    public void NativeOwnersAndMissingEndpointOnRangeSubclass(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        RubyObject Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            return code.Execute();
        }

        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var ownMethod = typeof(RubyModule).GetMethod("FindOwnMethod", Internal)!;
        foreach (var owner in new[] { "Kernel", "Numeric", "Float", "Proc", "Array", "Hash", "Range" })
        {
            var entry = ownMethod.Invoke(Run(owner), ["eql?"]);
            Assert.NotNull(entry);
            var arity = (int)entry.GetType().GetProperty("Arity", Internal)!.GetValue(entry)!;
            Assert.Equal(1, arity);
            output.WriteLine(arity);
        }
        Assert.Null(ownMethod.Invoke(Run("Integer"), ["eql?"]));

        var subClass = Run("class Subrange < Range; end; Subrange");
        var endpointClass = Run("""
            class MissingEnd
              def method_missing(name, other)
                puts name, other
                true
              end
            end
            MissingEnd
            """);
        // The Ruby allocator and undef syntax are outside the current VM subset.
        typeof(RubyModule).GetMethod("UndefineMethod", Internal)!.Invoke(endpointClass, ["eql?"]);
        var seed = Run("$seed = (3..)");
        var rangeType = seed.GetType();
        var ctor = rangeType.GetConstructors(Internal | BindingFlags.Public).Single();
        var right = ctor.Invoke([subClass, rangeType.GetProperty("Start")!.GetValue(seed),
            rangeType.GetProperty("End")!.GetValue(seed), false]);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Internal)!.GetValue(runtime)!;
        globals["$right"] = globals["$seed"]!.GetType().GetMethod("op_Implicit")!.Invoke(null, [right]);
        Run("puts((MissingEnd.new..).eql?($right), $right.eql?(3..), (3.0..).eql?($right))");
        Assert.Equal("1\n1\n1\n1\n1\n1\n1\neql?\n3\ntrue\ntrue\nfalse\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EqualityOperatorVisibilityInvalidationPersistsAfterRestore(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var setup = runtime.PrepareBytecode("class Integer; def eql?(other); puts :integer_eql; true; end; end; Integer", useJson: json);
        var integer = setup.Execute();
        using var comparison = runtime.PrepareBytecode("puts((2..).eql?(3..))", useJson: json);
        comparison.Execute();

        // The VM has the visibility API, but the Ruby-level public method is missing.
        var setVisibility = typeof(RubyModule).GetMethod("SetMethodVisibility", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var visibilityType = setVisibility.GetParameters()[1].ParameterType;
        foreach (var visibility in new[] { "Public", "Private", "Public" })
        {
            Assert.True((bool)setVisibility.Invoke(integer, ["==", Enum.Parse(visibilityType, visibility)])!);
            comparison.Execute();
        }
        Assert.Equal("false\nfalse\ninteger_eql\ntrue\ninteger_eql\ntrue\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("callbacks", """
            class Edge
              def initialize(name, result); @name = name; @result = result; end
              def name; @name; end
              def <=>(other); 0; end
              def eql?(other)
                puts @name, other.name
                @result
              end
              private :eql?
            end
            a = Edge.new(:first, 0)
            b = Edge.new(:last, '')
            r = a..b
            t = Edge.new(:rightfirst, nil)..Edge.new(:rightlast, false)
            puts r.eql?(r), r.eql?(a..b), r.eql?(t), (a...b).eql?(t), t.eql?(r)
            class Switch
              def <=>(other); 0; end
              def eql?(other)
                class << $ending
                  def eql?(other); puts :new_end; :truth; end
                  private :eql?
                end
                true
              end
            end
            $ending = b
            puts((Switch.new..b).eql?(t))
            class Bare < BasicObject
              def method_missing(name, other)
                $calls << name
                other
              end
            end
            $calls = []
            puts((Bare.new..).eql?(1..), (Bare.new..).eql?(false..))
            puts $calls
            """, """
            first
            rightfirst
            last
            rightlast
            first
            rightfirst
            last
            rightlast
            rightfirst
            first
            true
            true
            true
            false
            false
            new_end
            true
            true
            false
            eql?
            eql?
            """ + "\n"),
        ("closures", """
            lambdas = []
            blocks = []
            i = 0
            while i < 2
              lambdas << -> { raise 'called' }
              blocks << Hash.new { raise 'called' }.default_proc
              i += 1
            end
            def make_lambda; -> { 1 }; end
            def make_block; Hash.new { 1 }.default_proc; end
            puts lambdas[0].equal?(lambdas[1]), blocks[0].equal?(blocks[1])
            puts((lambdas[0]..).eql?(lambdas[1]..), (blocks[0]..).eql?(blocks[1]..))
            puts((lambdas[0]..).eql?(blocks[0]..), (make_lambda..).eql?(make_lambda..), (make_block..).eql?(make_block..))
            """, """
            false
            false
            true
            true
            false
            false
            false
            """ + "\n"),
        ("containers", """
            a = []
            b = []
            a << {v: a}
            b << {v: b}
            puts((a..).eql?(b..), ([{v: [1]}]..).eql?([{v: [1.0]}]..), ([{v: [1]}]..).eql?([{v: [1]}]..))
            class T
              def eql?(other)
                puts :mutating
                $right.pop
                true
              end
            end
            $right = [1, 2]
            puts(([T.new, nil]..).eql?($right..), $right.length)
            class Duck
              def respond_to?(name); puts name; true; end
              def to_ary; raise 'conversion'; end
              def to_hash; raise 'conversion'; end
              def eql?(other); puts :reverse; true; end
              private :eql?
            end
            d = Duck.new
            puts(([]..).eql?(d..), ({}..).eql?(d..))
            class Refuse
              def eql?(other); puts :distinct_slot; false; end
            end
            q = Refuse.new
            whole = [q, q, q, q, q, :a, :b]
            puts((whole[0,6]..).eql?(whole[0,6]..), (whole[0,6]..).eql?(whole[1,6]..))
            """, """
            true
            false
            true
            mutating
            true
            1
            to_hash
            reverse
            false
            true
            distinct_slot
            true
            false
            """ + "\n"),
        ("deep", """
            left = 1
            right = 2
            i = 0
            while i < 20000
              left = [({x: (left..)}..)]
              right = [({x: (right..)}..)]
              i += 1
              puts((left..).eql?(right..)) if i == 256
            end
            begin
              puts((left..).eql?(right..))
            rescue SystemStackError
              puts :stack_error
            end
            puts((1..2).eql?(1..2))
            """, """
            false
            stack_error
            true
            """ + "\n"),
        ("gates", """
            class Lookalike
              def begin; raise 'accessed begin'; end
              def eql?(other); raise 'reversed'; end
            end
            class Range
              def begin; raise 'read begin'; end
              def end; raise 'read end'; end
              def exclude_end?; raise 'read flag'; end
            end
            def compare(a, b); a.eql?(b); end
            r = (1..2)
            puts compare(r, r), compare(r, (1..2)), compare(r, (1..2.0)), compare(r, (1...2))
            puts compare(r, Lookalike.new), compare(r, nil), compare(r, (2..2)), r == (1..2.0)
            puts((..2).eql?(..2), (..2).eql?(..2.0), (1...).eql?(1..), (nil..nil).eql?(nil..nil))
            puts r.eql?((1..2), **{}) { raise 'block' }, r.eql?(k: 1)
            begin
              r.eql?(**{})
            rescue ArgumentError => error
              puts error.message
            end
            begin
              r.eql?((1..2), k: 3)
            rescue ArgumentError => error
              puts error.message
            end
            module Wrapper
              def eql?(other); puts :wrapper; super; end
            end
            class Range; prepend Wrapper; end
            puts compare(r, (1..2))
            class Range
              def eql?(other); :replaced; end
            end
            puts compare(r, (1..2))
            """, """
            true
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
            true
            true
            false
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            wrapper
            true
            wrapper
            replaced
            """ + "\n"),
        ("operators", """
            class String; def eql?(other); puts :string_eql; true; end; end
            class Integer; def eql?(other); puts :integer_eql; true; end; end
            class Float; def eql?(other); puts :float_eql; true; end; end
            class Symbol; def eql?(other); puts :symbol_eql; true; end; end
            def compare
              puts((2..).eql?(3..), (2..).eql?(4.0..), (2.5..).eql?(3.5..), (2.5..).eql?(-0.0..))
              puts((-0.0..).eql?(2.5..), ('a'..).eql?('b'..), (:a..).eql?(:b..))
            end
            compare
            puts 2.eql?(3), 2.5.eql?(3.5), 'a'.eql?('b'), :a.eql?(:b)
            class Integer; private :==; end
            class Float; def ==(other); false; end; end
            module Change; def ==(other); false; end; end
            class String; prepend Change; end
            class Symbol; def ==(other); false; end; end
            compare
            """, """
            integer_eql
            float_eql
            false
            true
            false
            true
            false
            false
            false
            integer_eql
            float_eql
            string_eql
            symbol_eql
            true
            true
            true
            true
            integer_eql
            integer_eql
            float_eql
            float_eql
            true
            true
            true
            true
            float_eql
            string_eql
            symbol_eql
            true
            true
            true
            """ + "\n"),
        ("primitives", """
            a = Object.new
            b = Object.new
            class << a; def ==(x); raise 'not eql'; end; end
            puts((a..).eql?(a..), (a..).eql?(b..), (nil..nil).eql?(true..))
            i = 4611686018427387905
            j = i + 0
            class Integer
              def ==(other); puts :integer_eq; true; end
            end
            puts((1..).eql?(2..), (1..).eql?(2.0..), (i..).eql?(j..), (i..).eql?(j+1..), (i..).eql?(1..))
            class N < Numeric
              def ==(other); puts other.class; true; end
              private :==
            end
            class M < Numeric; end
            n = N.new
            puts((n..).eql?(M.new..), (n..).eql?(Object.new..), (n..).eql?([]..), (n..).eql?(false..))
            class Float; def ==(other); puts :float_eq; true; end; end
            puts((1.0..).eql?(2.0..), (1.0..).eql?(2..), (-0.0..).eql?(0.0..))
            class Float; def eql?(other); super; end; end
            puts((1.0..).eql?(2.0..), (1.0..).eql?(2..))
            """, """
            true
            false
            false
            integer_eq
            true
            false
            true
            false
            false
            M
            Object
            true
            true
            false
            false
            false
            false
            true
            float_eq
            true
            false
            """ + "\n"),
        ("recursion", """
            class Edge
              def initialize(name); @name = name; end
              def <=>(other); 0; end
              def ==(other)
                puts :equal
                $left.eql?($right)
              end
              def eql?(other)
                puts @name
                if @name == :left
                  puts $left.eql?($right), $left == $right
                  puts $right.eql?($left)
                  puts $left.eql?($third) unless other.equal?($extra)
                  raise 'retry me' if $fail
                end
                true
              end
            end
            $extra = Edge.new(:third)
            $left = Edge.new(:left)..1
            $right = Edge.new(:right)..2
            $third = $extra..1
            $fail = true
            begin
              puts $left.eql?($right)
            rescue RuntimeError => e
              puts e.message
            end
            $fail = false
            puts $left.eql?($right)
            """, """
            left
            equal
            true
            false
            right
            false
            left
            equal
            true
            false
            right
            false
            retry me
            left
            equal
            true
            false
            right
            false
            left
            equal
            true
            false
            right
            false
            true
            false
            """ + "\n"),
    ];
}
