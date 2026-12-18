using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ImmutableValueFreezeTests
{
    [Fact]
    public void KernelOverridesStayInTheirRuntime()
    {
        var first = new RubyInterpreter(TextWriter.Null);
        var second = new RubyInterpreter(TextWriter.Null);
        first.Execute("""
            module Kernel
              def freeze
                :replacement
              end
              def frozen?
                false
              end
            end
            raise 'missing override' unless 1.freeze.equal?(:replacement) && !1.frozen?
            """);
        second.Execute("raise 'leaked override' unless 1.freeze.equal?(1) && 1.frozen?");
    }

    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("arity", """
            class ArgumentError
              def initialize(msg)
                puts yield
                super
              end
            end
            def wrong(x)
              begin
                x.freeze(:bad) { :inner }
              rescue ArgumentError => e
                puts e.message, e.message.encoding.name
              end
              begin
                x.frozen?([], 1) { :inner }
              rescue ArgumentError => e
                puts e.message, e.message.encoding.name
              end
            end
            wrong(nil) { :outer }
            wrong(2**90) { :outer }
            """, """
            inner
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            outer
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            inner
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            outer
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            """ + "\n"),
        ("dispatch", """
            def state(x)
              [x.frozen?, x.freeze.equal?(x), x.frozen?]
            end
            values = [:token, 1, "s", 1r, 2**85, false]
            puts values.map { |x| state(x) }.inspect
            class Integer
              def freeze
                :changed
              end
              def frozen?
                [:wrapped, super]
              end
            end
            puts values.map { |x| state(x) }.inspect
            module Kernel
              def freeze
                :kernel
              end
              def frozen?
                :predicate
              end
            end
            puts values.map { |x| state(x) }.inspect
            """, """
            [[true, true, true], [true, true, true], [false, true, true], [true, true, true], [true, true, true], [true, true, true]]
            [[true, true, true], [[:wrapped, true], false, [:wrapped, true]], [true, true, true], [true, true, true], [[:wrapped, true], false, [:wrapped, true]], [true, true, true]]
            [[:predicate, false, :predicate], [[:wrapped, :predicate], false, [:wrapped, :predicate]], [:predicate, true, :predicate], [:predicate, false, :predicate], [[:wrapped, :predicate], false, [:wrapped, :predicate]], [:predicate, false, :predicate]]
            """ + "\n"),
        ("float", """
            class Float
              def tag
                @mark = 42
              end
              def mark
                @mark
              end
              def frozen?
                false
              end
            end
            [0.125, -0.0, Float::NAN].each do |x|
              begin
                x.tag
              rescue FrozenError => e
                puts e.message, x.mark.nil?
              end
            end
            class Float
              def inspect
                "custom"
              end
            end
            begin
              Float::INFINITY.tag
            rescue FrozenError => e
              puts e.message, Float::INFINITY.mark.nil?
            end
            """, """
            can't modify frozen Float: 0.125
            true
            can't modify frozen Float: -0.0
            true
            can't modify frozen Float: NaN
            true
            can't modify frozen Float: custom
            true
            """ + "\n"),
        ("immutable", """
            values = [nil, true, false, 1, -(2**90), 0.125, -0.0, Float::NAN, :token, 2r, Rational(2, 3)]
            puts values.map { |x|
              x.respond_to?(:freeze) && x.respond_to?(:frozen?) && x.frozen? { raise } &&
                x.freeze { raise }.equal?(x) && x.freeze.equal?(x) && x.frozen?
            }.inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true, true]
            """ + "\n")
    ];
}
