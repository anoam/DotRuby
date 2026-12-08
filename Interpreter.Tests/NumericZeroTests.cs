using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericZeroTests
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
        ("zero", """
            class Measure < Numeric
              def initialize(answer)
                @answer = answer
              end
              def ==(other)
                puts [other.class, other].inspect
                begin
                  yield
                rescue LocalJumpError
                  puts :no_block
                end
                @answer
              end
              private :==
            end
            [nil, false, 0, [], Object.new].each do |answer|
              puts Measure.new(answer).zero?(**{}) { raise "forwarded block" }
            end
            class Measure
              def ==(other)
                raise "replacement"
              end
            end
            begin
              Measure.new(0).zero?
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            [Integer, 0]
            no_block
            false
            [Integer, 0]
            no_block
            false
            [Integer, 0]
            no_block
            true
            [Integer, 0]
            no_block
            true
            [Integer, 0]
            no_block
            true
            replacement
            """ + "\n"),
        ("super", """
            puts [0.zero?, 1.zero?, -0.0.zero?, 0.125.zero?].inspect
            class Integer
              def zero?; super; end
              def ==(other); puts :integer_equality; :yes; end
              private :==
            end
            class Float
              def zero?; super; end
              def ==(other); puts :float_equality; nil; end
              private :==
            end
            puts [0.zero?, 7.zero?, -0.0.zero?].inspect
            class Numeric
              def zero?; :ancestor; end
            end
            puts [0.zero?, 4.5.zero?].inspect
            """, """
            [true, false, true, false]
            integer_equality
            float_equality
            [true, true, false]
            [:ancestor, :ancestor]
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("observed")
              end
            end
            class Plain < Numeric; end
            class BadEqual < Numeric
              def ==; raise "entered equality"; end
            end
            class BadCompare < Numeric
              def <=>; raise "entered comparison"; end
            end
            class BadSign
              def >; raise "entered sign"; end
            end
            class BadSignMeasure < Numeric
              def <=>(other); BadSign.new; end
            end
            def invoke(which, value)
              if which == :zero
                value.zero?(:extra, key: 1) { :callee }
              elsif which == :equal
                value.==(**{}) { :callee }
              elsif which == :zero_callback
                value.zero? { :zero_block }
              else
                value.==(0) { :equal_block }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invoke(:zero, Plain.new) { :caller }
            invoke(:equal, Plain.new) { :caller }
            invoke(:equal, Plain.new)
            invoke(:zero_callback, BadEqual.new) { :caller }
            invoke(:callback, BadCompare.new) { :caller }
            invoke(:callback, BadSignMeasure.new) { :caller }
            """, """
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            callee
            observed
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            observed
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            zero_block
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            equal_block
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            equal_block
            observed
            """ + "\n"),
        ("recursion", """
            class Scale
              include Comparable
              def initialize(label)
                @label = label
                @fresh = true
              end
              def <=>(other)
                puts @label
                if @fresh
                  @fresh = false
                  begin
                    other == self
                    puts :after
                  rescue Exception
                    puts :rescued
                  ensure
                    puts [:ensure, @label].inspect
                  end
                end
                0
              end
            end
            a = Scale.new(:a)
            b = Scale.new(:b)
            puts a == b
            puts a == b
            class ReenterSign
              def initialize(owner); @owner = owner; end
              def >(zero); puts [:in_sign, @owner.zero?].inspect; nil; end
              def <(zero); false; end
            end
            class Reenter < Numeric
              def <=>(other)
                if @called
                  0
                else
                  @called = true
                  ReenterSign.new(self)
                end
              end
            end
            puts Reenter.new.zero?
            """, """
            a
            b
            [:ensure, :b]
            [:ensure, :a]
            false
            a
            true
            [:in_sign, true]
            true
            """ + "\n"),
        ("comparable", """
            class Sign
              def >(other); puts [:gt, other].inspect; nil; end
              def <(other); puts [:lt, other].inspect; false; end
              private :>
              private :<
            end
            class Measure < Numeric
              def initialize(sign); @sign = sign; end
              def <=>(other); puts [:cmp, other].inspect; @sign; end
              private :<=>
            end
            [nil, -1, 0, 0.0, 2**80, Sign.new].each do |sign|
              n = Measure.new(sign)
              puts [n == n, n.zero?].inspect
            end
            class OpenScale
              include Comparable
            end
            puts OpenScale.new == OpenScale.new
            class Measure
              def <=>(other); raise "compare failed"; end
            end
            begin
              Measure.new(0).zero?
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            [:cmp, 0]
            [true, false]
            [:cmp, 0]
            [true, false]
            [:cmp, 0]
            [true, true]
            [:cmp, 0]
            [true, true]
            [:cmp, 0]
            [true, false]
            [:cmp, 0]
            [:gt, 0]
            [:lt, 0]
            [true, true]
            false
            compare failed
            """ + "\n"),
        ("lookup", """
            $events = []
            class Marker < BasicObject
              def method_missing(name, other)
                $events << [name, other]
                false
              end
            end
            class Bare < BasicObject
              include ::Comparable
              def method_missing(name, other)
                $events << [name, other]
                ::Marker.new
              end
            end
            puts Bare.new == 0
            puts $events.inspect
            class Number < Numeric
            end
            module Comparable
              def ==(other); :new_equality; end
            end
            puts [Number.new.zero?, Number.new == 0, 0 == 1, 1 == 1.0, -0.0 == 0,
                  "a" == "b", :a == :b, [1] == [1]].inspect
            """, """
            true
            [[:<=>, 0], [:>, 0], [:<, 0]]
            [true, :new_equality, false, true, true, false, false, true]
            """ + "\n"),
        ("identities", """
            class RepeatedOperand
              include Comparable
              def initialize(first, second)
                @first = first
                @second = second
                @calls = 0
              end
              def compare
                self == @first
              end
              def <=>(other)
                @calls += 1
                puts @calls
                if @calls == 1
                  self == @second
                  puts :continued
                end
                0
              end
            end
            def boxed
              1.0 / 0.0
            end
            def large
              2 ** 80
            end
            puts RepeatedOperand.new(1.0 + 0.5, 1.0 + 0.5).compare
            puts RepeatedOperand.new(boxed, boxed).compare
            puts RepeatedOperand.new(large, large).compare
            b = boxed
            puts RepeatedOperand.new(b, b).compare
            """, """
            1
            false
            1
            2
            continued
            true
            1
            2
            continued
            true
            1
            false
            """ + "\n"),
        ("pairs", """
            class PairElement
              def initialize(owner); @owner = owner; end
              def ==(other)
                @owner.prepend(Comparable)
                puts [:during, @owner, $left == $right].inspect
                true
              end
              def <=>(other); 0; end
            end
            module ZeroCompare
              def <=>(other)
                puts :compared
                0
              end
            end
            class Hash; include ZeroCompare; end
            class Range; include ZeroCompare; end
            $left = {k: PairElement.new(Hash)}
            $right = {k: Object.new}
            puts $left == $right
            puts $left == $right
            $left = (PairElement.new(Range)..4)
            $right = (PairElement.new(Range)..4)
            puts $left == $right
            puts $left == $right
            class Scalar
              def ==(other)
                Integer.prepend(Comparable)
                puts [:during_integer_case, other == self].inspect
                true
              end
              def coerce(other); puts :coerced; [0, 0]; end
            end
            puts 1 === Scalar.new
            """, """
            [:during, Hash, false]
            true
            compared
            true
            [:during, Range, false]
            true
            compared
            true
            coerced
            [:during_integer_case, true]
            true
            """ + "\n")
    ];
}
