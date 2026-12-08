using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericAbsTests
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
        ("coerce", """
            class ViaFloat < Numeric
              def <(zero); true; end
              def to_f; puts :convert; -2.25; end
              private :to_f
            end
            n = ViaFloat.new
            puts [n.abs, n.magnitude, -n].inspect
            module AroundDifference
              def -(other)
                puts [self, other].inspect
                super
              end
            end
            Float.prepend(AroundDifference)
            puts n.abs
            class Float
              def -(other); :replaced; end
            end
            puts n.magnitude
            class Difference
              def initialize(value); @value = value; end
              def -(other); puts :subtract; @value.equal?(other); end
              private :-
            end
            class ViaPair < Numeric
              def initialize(pair); @pair = pair; end
              def <(zero); true; end
              def coerce(zero); puts [:coerce, zero].inspect; @pair; end
              private :coerce
            end
            obj = Object.new
            puts ViaPair.new([Difference.new(obj), obj]).abs
            puts ViaPair.new([3, -0.5]).abs
            puts ViaPair.new([3, -8]).magnitude
            [nil, false, [1], [1,2,3]].each do |invalid|
              begin
                ViaPair.new(invalid).abs
              rescue TypeError => e
                puts [e.class, e.message, e.message.encoding.name].inspect
              end
            end
            """, """
            convert
            convert
            convert
            [2.25, 2.25, 2.25]
            convert
            [0.0, -2.25]
            2.25
            convert
            [0.0, -2.25]
            replaced
            [:coerce, 0]
            subtract
            true
            [:coerce, 0]
            3.5
            [:coerce, 0]
            11
            [:coerce, 0]
            [TypeError, "coerce must return [x, y]", "ASCII-8BIT"]
            [:coerce, 0]
            [TypeError, "coerce must return [x, y]", "ASCII-8BIT"]
            [:coerce, 0]
            [TypeError, "coerce must return [x, y]", "ASCII-8BIT"]
            [:coerce, 0]
            [TypeError, "coerce must return [x, y]", "ASCII-8BIT"]
            """ + "\n"),
        ("conversion", """
            class ViaDefault < Numeric
              def <(zero); true; end
            end
            class TypeError
              def initialize(text)
                puts [text, text.encoding.name].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("initialized")
              end
            end
            def observe(n)
              begin
                n.coerce(0) { :coercion }
              rescue TypeError => error
                puts error.message
              end
              begin
                n.abs { :absolute_value }
              rescue TypeError => error
                puts error.message
              end
            end
            v = ViaDefault.new
            observe(v)
            class ViaDefault
              def to_f; nil; end
              private :to_f
            end
            observe(v)
            class ViaDefault
              def to_f; -6.5; end
              private :to_f
            end
            puts v.magnitude
            """, """
            ["can't convert ViaDefault into Float", "ASCII-8BIT"]
            coercion
            initialized
            ["can't convert ViaDefault into Float", "ASCII-8BIT"]
            absent
            initialized
            ["can't convert ViaDefault to Float (ViaDefault#to_f gives NilClass)", "ASCII-8BIT"]
            coercion
            initialized
            ["can't convert ViaDefault to Float (ViaDefault#to_f gives NilClass)", "ASCII-8BIT"]
            absent
            initialized
            6.5
            """ + "\n"),
        ("difference", """
            big = 2 ** 80
            puts [1.5 - 2, 1.5 - big, 3 - 0.5, (big - 0).equal?(big), big - 1].inspect
            puts 1.0 / (-0.0 - 0)
            class Operand
              def coerce(x)
                puts [:coerce, x].inspect
                [LeftSide.new, self]
              end
              private :coerce
            end
            class LeftSide
              def -(rhs)
                puts rhs.class
                :answer
              end
              private :-
            end
            o = Operand.new
            puts 1.5 - o
            puts 2 - o
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name, yield].inspect
                super("changed")
              end
            end
            begin
              2.0.-(1, k: 3) { :callee }
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            [-0.5, -1.2089258196146292e+24, 2.5, false, 1208925819614629174706175]
            -Infinity
            [:coerce, 1.5]
            Operand
            answer
            [:coerce, 2]
            Operand
            answer
            ["wrong number of arguments (given 2, expected 1)", "ASCII-8BIT", :callee]
            changed
            """ + "\n"),
        ("dispatch", """
            class Sign < Numeric
              def initialize(flag, result)
                @flag = flag
                @result = result
              end
              def <(zero)
                puts [:compare, zero].inspect
                @flag
              end
              def -@
                puts :negate
                @result
              end
              private :<
              private :-@
            end
            result = Object.new
            [false, nil, 0, true, []].each do |flag|
              n = Sign.new(flag, result)
              puts n.abs { raise "yield" }.equal?(flag ? result : n)
              puts n.magnitude.equal?(flag ? result : n)
            end
            class Sign
              def abs; :replacement; end
            end
            puts [Sign.new(true, :negated).magnitude, Sign.new(true, :negated).abs].inspect
            class Numeric
              def abs; :ancestor; end
              def magnitude; :ancestor; end
            end
            puts [(-6).abs, (-6.5).magnitude].inspect
            """, """
            [:compare, 0]
            true
            [:compare, 0]
            true
            [:compare, 0]
            true
            [:compare, 0]
            true
            [:compare, 0]
            negate
            true
            [:compare, 0]
            negate
            true
            [:compare, 0]
            negate
            true
            [:compare, 0]
            negate
            true
            [:compare, 0]
            negate
            true
            [:compare, 0]
            negate
            true
            [:compare, 0]
            negate
            [:negated, :replacement]
            [6, 6.5]
            """ + "\n"),
        ("errors", """
            class Callbacks < Numeric
              def respond_to?(name, priv)
                puts [name, priv].inspect
                return false if name == :<
                raise "unexpected query"
              end
              def <(zero); raise "unexpected comparison"; end
            end
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("observed")
              end
            end
            def invoke(which)
              n = Callbacks.new
              if which == :arity
                n.magnitude(1, k: 2) { :callee }
              else
                n.abs(**{}) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invoke(:arity) { :caller }
            invoke(:comparison) { :caller }
            class Fault < Numeric
              def <(other); raise "comparison failed"; end
              def -@; raise "negation failed"; end
            end
            n = Fault.new
            begin
              n.magnitude
            rescue RuntimeError => e
              puts e.message
            end
            class Fault
              def <(other); true; end
            end
            begin
              n.abs
            rescue RuntimeError => e
              puts e.message
            end
            class Fault
              def -@; :recovered; end
            end
            puts n.abs
            """, """
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            callee
            observed
            [:<, true]
            ["comparison of Callbacks with 0 failed", "ASCII-8BIT"]
            callee
            observed
            comparison failed
            negation failed
            recovered
            """ + "\n"),
        ("inherited", """
            class Plain < Numeric; end
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("initialized")
              end
            end
            v = Plain.new
            begin
              v.<(0) { :comparison }
            rescue ArgumentError => error
              puts error.message
            end
            begin
              v.abs { :absolute_value }
            rescue ArgumentError => error
              puts error.message
            end
            class Signed < Numeric
              def <=>(other); puts [:compare, other].inspect; -1; end
              private :<=>
              def -@; :negative; end
            end
            puts Signed.new.magnitude
            [2, 0.5, v].each do |x|
              begin
                x.>(Object.new) { :relation }
              rescue ArgumentError => error
                puts error.message
              end
            end
            """, """
            ["comparison of Plain with 0 failed", "ASCII-8BIT"]
            comparison
            initialized
            ["comparison of Plain with 0 failed", "ASCII-8BIT"]
            absent
            initialized
            [:compare, 0]
            negative
            ["comparison of Integer with Object failed", "ASCII-8BIT"]
            relation
            initialized
            ["comparison of Float with Object failed", "ASCII-8BIT"]
            relation
            initialized
            ["comparison of Plain with Object failed", "ASCII-8BIT"]
            relation
            initialized
            """ + "\n"),
        ("reentrant", """
            class LoopNumber < Numeric
              def initialize(cross); @cross = cross; @count = 0; end
              def <(zero); :yes; end
              def to_s; "loop"; end
              def -@
                @count += 1
                puts [:negate, @count].inspect
                return :recovered if @count > 2
                @cross ? magnitude : abs
              end
            end
            class NameError
              def initialize(message, name)
                puts [message, message.encoding.name, name].inspect
                super(message)
              end
            end
            [false, true].each do |cross|
              n = LoopNumber.new(cross)
              3.times do
                begin
                  puts n.abs
                rescue NameError => e
                  puts e.message
                end
              end
            end
            class PairLoop < Numeric
              def coerce(value); [$left, $right]; end
            end
            class Left
              def -(other); puts :subtract; -PairLoop.new; end
              def to_s; "left"; end
            end
            class Right
              def to_s; "right"; end
            end
            $left = Left.new
            $right = Right.new
            begin
              -PairLoop.new
            rescue NameError => e
              puts e.message
            end
            class Left
              def -(other); :finished; end
            end
            puts(-PairLoop.new)
            """, """
            [:negate, 1]
            ["-loop", "ASCII-8BIT", :-@]
            -loop
            [:negate, 2]
            ["-loop", "ASCII-8BIT", :-@]
            -loop
            [:negate, 3]
            recovered
            [:negate, 1]
            [:negate, 2]
            ["-loop", "ASCII-8BIT", :-@]
            -loop
            [:negate, 3]
            recovered
            [:negate, 4]
            recovered
            subtract
            ["left-right", "ASCII-8BIT", :-]
            left-right
            finished
            """ + "\n")
    ];
}
