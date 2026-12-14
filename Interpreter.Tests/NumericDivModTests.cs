using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericDivModTests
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
        ("pairs", """
            v = 2 ** 80
            root = Integer.sqrt(v)
            a = 13.divmod(5) { raise "unused" }
            b = 13.divmod(5)
            a[0] = :changed
            puts [a, b, a.equal?(b), 13.divmod(-5), (-13).divmod(5), (-13).divmod(-5), (-15).divmod(5)].inspect
            puts [(-(2**62)).divmod(-1), (-v).divmod(7), 7.divmod(-v), (-v).divmod(v+1)].inspect
            puts [v.divmod(1)[0].equal?(v), v.divmod(v+1)[1].equal?(v), v.divmod(2*v)[1].equal?(v)].inspect
            puts [root.divmod(v)[1].equal?(root), root.divmod(1)[0].equal?(2**40)].inspect
            puts [1.div(0.1), 1.divmod(0.1), 0.59.divmod(7.761021455128987e-11)[0]].inspect
            puts [11.divmod(2.445e-15)[0], (-11.0).divmod(2.445e-15)[0]].inspect
            puts [(2**64+55).divmod(4.5), 1.divmod(-Float::INFINITY), (-1.0).divmod(v)].inspect
            puts [1.0 / (-6).divmod(2.0)[1], 1.0 / (-0.0).divmod(3)[1], (-Float::MIN).divmod(2*Float::MIN)].inspect
            """, """
            [[:changed, 3], [2, 3], false, [-3, -2], [-3, 2], [2, -3], [-3, 0]]
            [[4611686018427387904, 0], [-172703688516375596386597, 3], [-1, -1208925819614629174706169], [-1, 1]]
            [false, false, true]
            [false, true]
            [10, [9, 0.09999999999999995], 7602092113]
            [4498977505112475, -4498977505112476]
            [[4099276460824344576, 2.5], [-1, -Infinity], [-1, 1.2089258196146292e+24]]
            [-Infinity, -Infinity, [0, -2.2250738585072014e-308]]
            """ + "\n"),
        ("dispatch", """
            class Pair
              def coerce(x)
                yield
              rescue LocalJumpError
                [self, x]
              end
              private :coerce
              def divmod(y)
                yield
              rescue LocalJumpError
                [:sent, y]
              end
              private :divmod
            end
            pair = Pair.new
            puts 7.divmod(pair) { raise "forwarded" }.inspect, 1.25.divmod(pair).inspect
            v = 2**80
            root = Integer.sqrt(v)
            class Integer
              def div(y); raise "unexpected div"; end
              def %(y); raise "unexpected percent"; end
            end
            class Float
              def %(y); raise "unexpected percent"; end
            end
            puts [7.divmod(-3), 7.divmod(2.5), 7.0.divmod(3)].inspect
            class Float
              def divmod(y); [:float, self, y]; end
            end
            puts [v.divmod(2.5), root.divmod(2.5), (2**40).divmod(2.5)].inspect
            class Float
              def coerce(x); [self, :coerced]; end
            end
            puts [v.divmod(2.5), 7.divmod(2.5)].inspect
            """, """
            [:sent, 7]
            [:sent, 1.25]
            [[-3, -2], [2, 2.0], [2, 1.0]]
            [[:float, 1.2089258196146292e+24, 2.5], [:float, 1099511627776.0, 2.5], [439804651110, 1.0]]
            [[:float, 2.5, :coerced], [2, 2.0]]
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            class FloatDomainError
              def initialize(text)
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super(text)
              end
            end
            def check
              puts yield
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check { 7.divmod { :empty } }
            check { 7.0.divmod(1, 2) { :extra } }
            check { 7.divmod(0) }
            check { 7.0.divmod(-0.0) }
            check { 7.divmod(Float::NAN) { :direct } }
            check { (2**80).divmod(Float::NAN) { :coerced } }
            check { (-Float::INFINITY).divmod(-2) { :infinite } }
            check { Float::INFINITY.divmod(Float::INFINITY) { :both } }
            check { 7.divmod(:value) }
            class Invalid
              def coerce(x); [x]; end
            end
            check { 7.0.divmod(Invalid.new) }
            class Invalid
              def coerce(x); raise "callback"; end
            end
            check { 7.divmod(Invalid.new) { raise "forwarded" } }
            """, """
            empty
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            extra
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            direct
            FloatDomainError
            NaN
            ASCII-8BIT
            absent
            FloatDomainError
            NaN
            ASCII-8BIT
            infinite
            FloatDomainError
            -Infinity
            ASCII-8BIT
            both
            FloatDomainError
            NaN
            ASCII-8BIT
            TypeError
            :value can't be coerced into Integer
            ASCII-8BIT
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            RuntimeError
            callback
            UTF-8
            """ + "\n")
    ];
}
