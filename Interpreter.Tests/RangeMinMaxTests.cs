using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeMinMaxTests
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
    [InlineData(false)]
    [InlineData(true)]
    public void OwnZeroArityMethodUsesMissingHooksAndPropagatesErrors(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        RubyObject Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            return code.Execute();
        }

        var range = Run("$r = (1..3)");
        var enumerable = Run("Enumerable");
        // Use the existing method table to cover native undef entries.
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var method = typeof(RubyModule).GetMethod("FindOwnMethod", Internal)!.Invoke(range.Class, ["minmax"]);
        Assert.NotNull(method);
        Assert.Equal(0, method.GetType().GetProperty("Arity", Internal)!.GetValue(method));
        var undefine = typeof(RubyModule).GetMethod("UndefineMethod", Internal)!;
        undefine.Invoke(range.Class, ["max"]);
        undefine.Invoke(range.Class, ["min"]);
        AssertMissing("$r.minmax", "max", "undefined method");

        Run("""
            class Range
              def method_missing(name, *args)
                puts :hook, name, args.length
                begin
                  yield
                rescue LocalJumpError
                  puts :no_block
                end
                return :from_max if name == :max
                super
              end
              private :method_missing
            end
            """);
        AssertMissing("$r.minmax", "min", "undefined method");
        Assert.Equal("hook\nmax\n0\nno_block\nhook\nmin\n0\nno_block\n", output.ToString());
        undefine.Invoke(range.Class, ["method_missing"]);
        AssertMissing("$r.minmax", "max", "undefined method");

        undefine.Invoke(enumerable, ["minmax"]);
        AssertMissing("$r.minmax { raise 'unexpected block' }", "minmax", "super: no superclass method");
        Run("""
            class Range
              def method_missing(name, *args)
                puts :hook, name, args.length
                yield :from_hook
              end
              private :method_missing
            end
            """);
        output.GetStringBuilder().Clear();
        Run("puts($r.minmax { |value| break value })");
        Assert.Equal("hook\nminmax\n0\nfrom_hook\n", output.ToString());

        void AssertMissing(string source, string name, string reason)
        {
            var raised = Assert.Throws<RubyRaisedException>(() => { Run(source); });
            var error = Assert.IsType<RubyNameError>(raised.Error);
            Assert.Equal("NoMethodError", error.Class.Name);
            Assert.Equal($"{reason} `{name}' for an instance of Range", error.Message);
            Assert.Equal(name, error.Name);
            Assert.Same(range, error.Receiver);
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("scalar", """
            def report
              puts(yield)
            rescue RangeError => error
              puts error.class, error.message
            rescue TypeError => error
              puts error.class, error.message
            end

            r = (1..4)
            left = r.minmax
            right = r.minmax(**{})
            puts left.class, left.length, left, left.equal?(right)
            left << :mutated
            puts right.length
            puts (1...4).minmax
            puts (4..1).minmax == [nil, nil], (3...3).minmax == [nil, nil]
            puts ('a'...'d').minmax, (:a...:d).minmax
            report { (1.0...4.5).minmax }
            report { (..4).minmax }
            report { (1..).minmax }
            report { (nil..nil).minmax }
            """, """
            Array
            2
            1
            4
            false
            2
            1
            3
            true
            true
            a
            c
            a
            c
            TypeError
            cannot exclude non Integer end value
            RangeError
            cannot get the minimum of beginless range
            RangeError
            cannot get the maximum of endless range
            RangeError
            cannot get the maximum of endless range
            """ + "\n"),
        ("live", """
            class Payload
            end
            $low = Payload.new
            $high = Payload.new
            module LatestLow
              def min
                puts :current_min
                $low
              end
              private :min
            end
            class Range
              def min
                raise 'stale min'
              end
              def max
                puts :private_max
                Range.prepend(LatestLow)
                $high
              end
              private :max
              def each
                raise 'each called'
              end
              private :each
            end
            range = (nil..nil)
            pair = range.minmax
            puts pair.class, pair.length, pair[0].equal?($low), pair[1].equal?($high)
            class Range
              def max
                puts :raising_max
                raise 'max failed'
              end
            end
            begin
              range.minmax
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            private_max
            current_min
            Array
            2
            true
            true
            raising_max
            max failed
            """ + "\n"),
        ("pair", """
            $marks = []
            class Range
              def max
                $marks << :max
                $marks
              end
              def min
                $marks << :min
                $marks
              end
            end
            r = (1..2)
            a = r.minmax
            b = r.minmax
            a << :third
            a << :fourth
            puts a.class, a.length, b.length, a[0].equal?($marks), b[1].equal?(a[0]), $marks
            class Range
              def min
                begin
                  raise 'minimum failed'
                ensure
                  puts :min_ensure
                end
              end
            end
            begin
              r.minmax
            rescue RuntimeError => e
              puts e.message, $marks
            end
            """, """
            Array
            4
            2
            true
            true
            max
            min
            max
            min
            min_ensure
            minimum failed
            max
            min
            max
            min
            max
            """ + "\n"),
        ("block", """
            r = (1..4)
            puts(r.minmax { |left, right| right <=> left })
            puts((1..).minmax { |left, right| break :stopped })
            begin
              (..4).minmax { |left, right| raise 'unexpected comparison' }
            rescue TypeError => e
              puts e.class, e.message
            end
            module IncludedExtrema
              def minmax(*args, **kw)
                puts :included, args.length, kw.length
                begin
                  yield :left, :right
                ensure
                  puts :finish
                end
              end
              private :minmax
            end
            module PrependedExtrema
              def minmax(*args, **kw)
                puts :wrapper
                super
              end
            end
            class Range
              include IncludedExtrema
              prepend PrependedExtrema
              def min
                raise 'unexpected min'
              end
              def max
                raise 'unexpected max'
              end
              def each
                raise 'unexpected each'
              end
            end
            puts((nil..nil).minmax(**{}) { |left, right| puts left, right; :result })
            puts(r.minmax { |left, right| break :break_result })
            begin
              r.minmax { |left, right| raise 'block failed' }
            rescue RuntimeError => e
              puts e.message
            end
            module IncludedExtrema
              def minmax
                puts :replacement
                yield 11, 12
              end
              private :minmax
            end
            puts(r.minmax { |left, right| left + right })
            """, """
            4
            1
            stopped
            TypeError
            can't iterate from NilClass
            wrapper
            included
            0
            0
            left
            right
            finish
            result
            wrapper
            included
            0
            0
            finish
            break_result
            wrapper
            included
            0
            0
            finish
            block failed
            wrapper
            replacement
            23
            """ + "\n"),
        ("arity", """
            class Range
              def min
                raise 'min called'
              end
              def max
                raise 'max called'
              end
              def each
                raise 'each called'
              end
            end
            def bad
              yield
            rescue ArgumentError => error
              puts error.class, error.message
            end
            r = (nil..nil)
            bad { r.minmax(nil) }
            bad { r.minmax({}) }
            bad { r.minmax(k: 9) }
            bad { r.minmax(2, **{}) { :ignored } }
            bad { r.minmax(2, k: 9) { :ignored } }
            """, """
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 2, expected 0)
            """ + "\n"),
    ];
}
