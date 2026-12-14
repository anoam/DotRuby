using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericNegativeTests
{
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
        ("integer", """
            low = -(2 ** 62)
            high = 2 ** 62 - 1
            values = [low - 1, low, -1, 0, 1, high, high + 1]
            class Integer
              private :<
              def respond_to?(name, priv)
                puts [name, priv].inspect
                true
              end
            end
            def signs(values)
              values.map { |value| value.negative?(**{}) { raise "unexpected yield" } }
            end
            puts signs(values).inspect
            module Less
              def <(other)
                puts [:compare, other].inspect
                super ? nil : 0
              end
              private :<
            end
            Integer.prepend(Less)
            puts signs([low - 1, 0, high + 1]).inspect
            class Integer
              def <(other); true; end
            end
            puts signs([high + 1]).inspect
            """, """
            [true, true, true, false, false, false, false]
            [:<, true]
            [:compare, 0]
            [:<, true]
            [:compare, 0]
            [:<, true]
            [:compare, 0]
            [false, true, true]
            [:<, true]
            [:compare, 0]
            [false]
            """ + "\n"),
        ("dispatch", """
            class Sign < Numeric
              def initialize(result); @result = result; end
              def <(n)
                begin
                  yield
                rescue LocalJumpError
                  puts [:compare, n].inspect
                end
                @result
              end
              private :<
              def -@; :negated; end
            end
            [nil, false, 0, Object.new].each do |result|
              n = Sign.new(result)
              puts [n.negative? { raise "operator received block" }, n.abs.equal?(n)].inspect
            end
            class Ordered < Numeric
              def <=>(n); puts [:three_way, n].inspect; -1; end
              private :<=>
            end
            puts Ordered.new.negative?
            module SignTrace
              def negative?; [:wrapper, super]; end
            end
            Numeric.prepend(SignTrace)
            class Float
              def <(n); puts [:float_compare, n].inspect; nil; end
            end
            puts [(-1).negative?, (-0.5).negative?].inspect
            class Float
              def negative?; super; end
            end
            puts (-0.5).negative?.inspect
            """, """
            [:compare, 0]
            [:compare, 0]
            [false, true]
            [:compare, 0]
            [:compare, 0]
            [false, true]
            [:compare, 0]
            [:compare, 0]
            [true, false]
            [:compare, 0]
            [:compare, 0]
            [true, false]
            [:three_way, 0]
            true
            [[:wrapper, true], true]
            [:float_compare, 0]
            [:wrapper, false]
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts [text, text.encoding.name].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("observed")
              end
            end
            class Denied < Numeric
              def respond_to?(name); puts name; false; end
              def <(n); raise "unexpected comparison"; end
            end
            class Unbound < Numeric
              def <(n, missing); raise "unexpected comparison"; end
            end
            def attempt(n, mode)
              case mode
              when :pos
                n.negative?(42) { :callee }
              when :kw
                n.negative?(key: 1) { :callee }
              when :both
                n.negative?(42, key: 1) { :callee }
              else
                n.negative?(**{}) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            attempt(0, :pos) { :caller }
            attempt(0, :kw)
            attempt(0, :both) { :caller }
            attempt(Denied.new, :checked) { :caller }
            attempt(Unbound.new, :checked) { :caller }
            attempt(Numeric.new, :checked) { :caller }
            """, """
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            callee
            observed
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            callee
            observed
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            callee
            observed
            <
            ["comparison of Denied with 0 failed", "ASCII-8BIT"]
            callee
            observed
            ["wrong number of arguments (given 1, expected 2)", "ASCII-8BIT"]
            callee
            observed
            ["comparison of Numeric with 0 failed", "ASCII-8BIT"]
            absent
            observed
            """ + "\n"),
        ("reentry", """
            module NewLess
              def <(n)
                puts [:new, n].inspect
                raise "comparison failed" if $fail_once
                nil
              end
              private :<
            end
            class Moving < Numeric
              def respond_to?(name, priv)
                puts [:query, name, priv].inspect
                Moving.prepend(NewLess)
                true
              end
              def <(n); true; end
            end
            m = Moving.new
            $fail_once = true
            begin
              m.negative?
            rescue RuntimeError => e
              puts e.message
            end
            $fail_once = false
            puts m.negative?
            class Recursive < Numeric
              def <(n)
                return 0 if @inside
                @inside = true
                begin
                  puts [:inner, negative?].inspect
                  false
                ensure
                  @inside = false
                end
              end
            end
            r = Recursive.new
            puts r.negative?
            class Recursive
              def <(n); negative?; end
            end
            begin
              r.negative?
            rescue SystemStackError => error
              puts error.class
            end
            class Recursive
              def <(n); :recovered; end
            end
            puts r.negative?
            """, """
            [:query, :<, true]
            [:new, 0]
            comparison failed
            [:query, :<, true]
            [:new, 0]
            false
            [:inner, true]
            false
            SystemStackError
            true
            """ + "\n")
    ];
}
