using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericPositiveTests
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
        ("integers", """
            low = -(2 ** 62)
            high = 2 ** 62 - 1
            values = [low - 1, low, -1, 0, 1, high, high + 1]
            class Integer
              def respond_to?(name, priv)
                puts [:question, name, priv].inspect
                true
              end
              private :>
            end
            def signs(values)
              values.map { |value| value.positive?(**{}) { raise "unexpected yield" } }
            end
            puts signs(values).inspect
            module IntegerRelation
              def >(other)
                puts [:compare, other].inspect
                super ? :above : :below_or_equal
              end
              private :>
            end
            Integer.prepend(IntegerRelation)
            puts signs([low - 1, 1, high + 1]).inspect
            class Integer
              def >(other); nil; end
            end
            puts signs([high + 1]).inspect
            """, """
            [false, false, false, false, true, true, true]
            [:question, :>, true]
            [:compare, 0]
            [:question, :>, true]
            [:compare, 0]
            [:question, :>, true]
            [:compare, 0]
            [:below_or_equal, :above, :above]
            [:question, :>, true]
            [:compare, 0]
            [:below_or_equal]
            """ + "\n"),
        ("dispatch", """
            class Sign < Numeric
              def initialize(result); @result = result; end
              def >(other)
                begin
                  yield
                rescue LocalJumpError
                  puts [:compare, other].inspect
                end
                @result
              end
              private :>
            end
            [nil, false, 0, Object.new].each do |result|
              puts Sign.new(result).positive? { raise "operator received block" }.equal?(result)
            end
            class Signed < Numeric
              def <=>(other); puts [:three_way, other].inspect; -1; end
              private :<=>
            end
            puts Signed.new.positive?
            module TraceSign
              def positive?; [:wrapper, super]; end
            end
            Numeric.prepend(TraceSign)
            puts [1.positive?, 0.25.positive?].inspect
            class Float
              def positive?; super; end
              def >(other); [:float_compare, other]; end
            end
            puts 0.25.positive?.inspect
            """, """
            [:compare, 0]
            true
            [:compare, 0]
            true
            [:compare, 0]
            true
            [:compare, 0]
            true
            [:three_way, 0]
            false
            [[:wrapper, true], true]
            [:wrapper, [:float_compare, 0]]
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
            class Rejected < Numeric
              def respond_to?(name); puts name; false; end
              def >(other); raise "unexpected comparison"; end
            end
            class Unbound < Numeric
              def >(other, extra); raise "unexpected comparison"; end
            end
            def observe(n, mode)
              case mode
              when :mixed
                n.positive?(:extra, key: 1) { :callee }
              when :keywords
                n.positive?(key: 1) { :callee }
              else
                n.positive?(**{}) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            observe(1, :mixed) { :caller }
            observe(0, :keywords)
            observe(Rejected.new, :checked) { :caller }
            observe(Unbound.new, :checked) { :caller }
            observe(Numeric.new, :checked) { :caller }
            """, """
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            callee
            observed
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            callee
            observed
            >
            ["comparison of Rejected with 0 failed", "ASCII-8BIT"]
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
            module CurrentRelation
              def >(n)
                puts [:current, n].inspect
                raise "callback failure" if $fail_once
                :current
              end
              private :>
            end
            class Moving < Numeric
              def respond_to?(name, priv)
                puts [name, priv].inspect
                Moving.prepend(CurrentRelation)
                true
              end
              def >(other); :previous; end
            end
            m = Moving.new
            $fail_once = true
            begin
              m.positive?
            rescue RuntimeError => e
              puts e.message
            end
            $fail_once = false
            puts m.positive?
            class Recursive < Numeric
              def >(other)
                return :inner if @inside
                @inside = true
                begin
                  [:outer, positive?]
                ensure
                  @inside = false
                end
              end
            end
            r = Recursive.new
            puts r.positive?.inspect
            class Recursive
              def >(other); positive?; end
            end
            begin
              r.positive?
            rescue SystemStackError => e
              puts e.class
            end
            class Recursive
              def >(other); :recovered; end
            end
            puts r.positive?
            """, """
            [:>, true]
            [:current, 0]
            callback failure
            [:>, true]
            [:current, 0]
            current
            [:outer, :inner]
            SystemStackError
            recovered
            """ + "\n")
    ];
}
