using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RangeToArrayTests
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
    public void PreparedCallsResolveCurrentAncestorMethods(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        Run(runtime, "$range_array_prepared = (2..3)", json);
        using var prepared = runtime.PrepareBytecode("""
            puts($range_array_prepared.to_a { :array_block })
            puts($range_array_prepared.entries { :entries_block })
            """, useJson: json);
        prepared.Execute();
        Assert.Equal("2\n3\n2\n3\n", output.ToString());
        output.GetStringBuilder().Clear();

        Run(runtime, """
            module Enumerable
              def to_a
                yield
              end
              private :to_a
            end
            module RangePreparedInclude
              def entries
                yield
              end
              private :entries
            end
            class Range
              include RangePreparedInclude
            end
            """, json);
        prepared.Execute();
        Assert.Equal("array_block\nentries_block\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OwnZeroArityEntriesPreserveNativeMissingSuper(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var range = Run(runtime, "$range_array_missing = (2..4)", json);
        var enumerable = Assert.IsType<RubyModule>(Run(runtime, "Enumerable", json));
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var findOwnMethod = typeof(RubyModule).GetMethod("FindOwnMethod", Internal)!;
        // Reflection exposes the actual method table and its existing undef
        // tombstones without adding Ruby-level method reflection or undef.
        foreach (var name in new[] { "to_a", "entries" })
        {
            var method = findOwnMethod.Invoke(range.Class, [name]);
            Assert.NotNull(method);
            Assert.Equal(0, Assert.IsType<int>(method.GetType().GetProperty("Arity", Internal)!.GetValue(method)));
        }

        var undefine = typeof(RubyModule).GetMethod("UndefineMethod", Internal)!;
        undefine.Invoke(enumerable, ["to_a"]);
        Run(runtime, """
            class Object
              def to_a
                raise 'lookup did not stop at the undefined Enumerable entry'
              end
            end
            """, json);
        AssertMissingToArray("$range_array_missing.to_a");
        Run(runtime, "puts $range_array_missing.entries", json);
        Assert.Equal("2\n3\n4\n", output.ToString());
        output.GetStringBuilder().Clear();

        undefine.Invoke(enumerable, ["entries"]);
        Run(runtime, """
            class Range
              def method_missing(name, *arguments)
                puts :custom_hook, name, arguments.length
                if name == :entries
                  return yield
                end
                puts(yield)
                super
              end
              private :method_missing
            end
            puts($range_array_missing.entries { :returned_block_value })
            """, json);
        AssertMissingToArray("$range_array_missing.to_a { :delegated_block }");
        Assert.Equal("custom_hook\nentries\n0\nreturned_block_value\ncustom_hook\nto_a\n0\ndelegated_block\n",
            output.ToString());

        void AssertMissingToArray(string source)
        {
            var raised = Assert.Throws<RubyRaisedException>(() => { Run(runtime, source, json); });
            var error = Assert.IsType<RubyNameError>(raised.Error);
            Assert.Equal("NoMethodError", error.Class.Name);
            Assert.Equal("super: no superclass method `to_a' for an instance of Range", error.Message);
            Assert.Equal("to_a", error.Name);
            Assert.Same(range, error.Receiver);
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DelegatedMissingSuperUsesLatestNestedProtocolReason(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var erasure = Assert.IsType<RubyModule>(Run(runtime, """
            module RangeMissingReasonErasure
              include Enumerable
            end
            RangeMissingReasonErasure
            """, json));
        var undefine = typeof(RubyModule).GetMethod("UndefineMethod", BindingFlags.Instance | BindingFlags.NonPublic)!;
        undefine.Invoke(erasure, ["to_a"]);
        undefine.Invoke(erasure, ["entries"]);

        Run(runtime, """
            class RangeMissingEachSide
              include Enumerable
              def method_missing(name, *arguments)
                puts :side, name, arguments.length
                yield 8
              end
              private :method_missing
            end

            $range_array_outer = (2..4)
            $range_array_inner = (10..12)
            class Range
              include RangeMissingReasonErasure
              def method_missing(name, *arguments)
                puts :range_hook, name, arguments.length
                if name == :entries
                  puts RangeMissingEachSide.new.to_a
                  return :inner_hook_return
                end
                if $range_array_nested
                  puts $range_array_inner.entries
                else
                  puts RangeMissingEachSide.new.to_a
                end
                super
              end
              private :method_missing
            end

            def report_range_missing_reason
              $range_array_outer.to_a
            rescue NoMethodError => error
              puts error.class, error.message
            end

            $range_array_nested = false
            report_range_missing_reason
            $range_array_nested = true
            report_range_missing_reason
            """, json);
        Assert.Equal("""
            range_hook
            to_a
            0
            side
            each
            0
            8
            NoMethodError
            undefined method `to_a' for an instance of Range
            range_hook
            to_a
            0
            range_hook
            entries
            0
            side
            each
            0
            8
            inner_hook_return
            NoMethodError
            undefined method `to_a' for an instance of Range
            """ + "\n", output.ToString());
    }

    private static RubyObject Run(RubyInterpreter runtime, string source, bool json)
    {
        using var code = runtime.PrepareBytecode(source, useJson: json);
        return code.Execute();
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("finite", """
            def show_array(values)
              puts values.class, values.length, values
            end

            range = (1..3)
            first = range.to_a { raise 'generic collection called the supplied block' }
            second = range.entries(**{}) { raise 'generic collection called the supplied block' }
            puts first.equal?(second), first == second
            show_array(first)
            show_array((1...3).entries)
            show_array((4..1).to_a)
            show_array(('9'..'12').entries)
            show_array((:x..:z).to_a)
            show_array((1..3.2).entries)
            show_array((4611686018427387903..4611686018427387905).to_a)
            large = 100000000000000000001
            puts (large..large).entries[0].equal?(large)

            class Range
              def to_a
                :overridden_to_a
              end
            end
            puts range.to_a
            show_array(range.entries)
            """, """
            false
            true
            Array
            3
            1
            2
            3
            Array
            2
            1
            2
            Array
            0
            Array
            4
            9
            10
            11
            12
            Array
            3
            x
            y
            z
            Array
            3
            1
            2
            3
            Array
            3
            4611686018427387903
            4611686018427387904
            4611686018427387905
            true
            overridden_to_a
            Array
            3
            1
            2
            3
            """ + "\n"),
        ("guards", """
            def report_conversion
              puts(yield)
            rescue ArgumentError => error
              puts error.class, error.message
            rescue RangeError => error
              puts error.class, error.message
            rescue TypeError => error
              puts error.class, error.message
            end

            report_conversion { (..4).entries }
            report_conversion { (1.0..3).to_a }

            class Range
              def each(*args)
                puts :current_each, args.length
                yield :from_each
              end
              private :each
              def end
                raise 'range called public end'
              end
            end

            report_conversion { (1..3).to_a(**{}) }
            report_conversion { (..3).entries }
            report_conversion { (1..).to_a }
            report_conversion { ('x'...).entries(**{}) }
            report_conversion { (nil..nil).entries }
            report_conversion { (1..).entries(1, 2) }
            report_conversion { (1..).to_a(extra: true) }
            report_conversion { (1..3).to_a({}) }
            report_conversion { (1..3).entries(1, extra: true) }
            """, """
            TypeError
            can't iterate from NilClass
            TypeError
            can't iterate from Float
            current_each
            0
            from_each
            current_each
            0
            from_each
            RangeError
            cannot convert endless range to an array
            RangeError
            cannot convert endless range to an array
            RangeError
            cannot convert endless range to an array
            ArgumentError
            wrong number of arguments (given 2, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 2, expected 0)
            """ + "\n"),
        ("pack", """
            $range_array_atom = [7]
            $range_array_keyword_value = [9]
            $range_array_keyword = {key: $range_array_keyword_value}

            class Range
              def each(value = :default)
                puts :each, value
                yield
                yield $range_array_atom, **{}
                yield :left, :right
                yield **{}
                yield **$range_array_keyword
                yield :tail, **$range_array_keyword
                :ignored_each_return
              end
              private :each
            end

            def show_range_pack(entries)
              puts entries.length, entries[0].nil?, entries[1].equal?($range_array_atom)
              puts entries[2].class, entries[2]
              puts entries[3].nil?, entries[4].equal?($range_array_keyword)
              puts entries[4][:key].equal?($range_array_keyword_value)
              puts entries[5].class, entries[5][0], entries[5][1][:key].equal?($range_array_keyword_value)
            end

            range = (1..3)
            first = range.to_a { raise 'supplied block was called' }
            second = range.entries(**{}) { raise 'supplied block was called' }
            show_range_pack(first)
            show_range_pack(second)
            puts first.equal?(second), first[2].equal?(second[2]), first[4].equal?(second[4])
            """, """
            each
            default
            each
            default
            6
            true
            true
            Array
            left
            right
            true
            false
            true
            Array
            tail
            true
            6
            true
            true
            Array
            left
            right
            true
            false
            true
            Array
            tail
            true
            false
            false
            false
            """ + "\n"),
        ("live-super", """
            range = (2..4)
            puts range.to_a
            puts range.entries

            module Enumerable
              def to_a
                puts :enumerable_to_a
                yield
              end
              private :to_a
              def entries
                puts :enumerable_entries
                yield
              end
              private :entries
            end
            puts(range.to_a { :array_block })
            puts(range.entries { :entries_block })

            module RangeArrayInclude
              def entries
                puts :included_entries
                super
              end
              private :entries
            end
            module RangeArrayPrepend
              def to_a
                puts :prepended_to_a
                super
              end
              def entries
                puts :prepended_entries
                super
              end
            end
            class Range
              include RangeArrayInclude
              prepend RangeArrayPrepend
            end
            puts(range.entries { :included_block })
            puts(range.to_a { :prepended_block })

            begin
              (1..).entries { raise 'endless called the supplied block' }
            rescue RangeError => error
              puts error.class, error.message
            end
            """, """
            2
            3
            4
            2
            3
            4
            enumerable_to_a
            array_block
            enumerable_entries
            entries_block
            prepended_entries
            included_entries
            enumerable_entries
            included_block
            prepended_to_a
            enumerable_to_a
            prepended_block
            prepended_entries
            RangeError
            cannot convert endless range to an array
            """ + "\n"),
    ];
}
