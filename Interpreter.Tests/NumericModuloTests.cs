using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericModuloTests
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
        ("numbers", """
            v = 2 ** 80
            w = -v
            root = Integer.sqrt(v)
            puts [(-13).modulo(5), 13 % -5, (-13) % -5, (-15).modulo(5), 7 % -v, v.modulo(-7)].inspect
            puts [(v % (v + 1)).equal?(v), v.modulo(v + 2**64).equal?(v), (w % (2*w)).equal?(w)].inspect
            puts [w.modulo(2*v), (v % (v*v)).equal?(v), (root % v).equal?(root), root.modulo(v).equal?(2**40)].inspect
            puts [13 % 2.5, 1.modulo(0.1), v.modulo(-2.5), 1.25 % v, 4.2.modulo(-Float::INFINITY)].inspect
            puts [Float::INFINITY % 1, 3.modulo(Float::NAN), 1.0 / (-6).modulo(2.0), 1.0 / (-0.0 % 3)].inspect
            puts [(-Float::MIN).modulo(2.0 * Float::MIN), 7 / -3, 7 / 2.5, 7 / 0.0].inspect
            """, """
            [2, -2, -3, 0, -1208925819614629174706169, -3]
            [false, true, true]
            [1208925819614629174706176, true, false, true]
            [0.5, 0.09999999999999995, -1.5, 1.25, -Infinity]
            [NaN, NaN, -Infinity, -Infinity]
            [-2.2250738585072014e-308, -3, 2.8, Infinity]
            """ + "\n"),
        ("dispatch", """
            class Pair
              def coerce(x)
                yield
              rescue LocalJumpError
                [self, x]
              end
              private :coerce
              def %(x)
                yield
              rescue LocalJumpError
                [:percent, x]
              end
              private :%
            end
            pair = Pair.new
            puts 5.modulo(pair) { raise "forwarded" }.inspect, (1.5 % pair).inspect
            v = 2 ** 80
            root = Integer.sqrt(v)
            class Integer
              def %(x); :integer; end
            end
            class Float
              def %(x); [:float, self, x]; end
            end
            puts [13.modulo(5), 13.modulo(2.5), 13.0.modulo(5), 13 % 5, 13.0 % 5].inspect
            puts [v.modulo(2.5), root.modulo(2.5), (2**40).modulo(2.5)].inspect
            class Float
              def coerce(x); [x, 7]; end
            end
            puts [v.modulo(2.5), 13.modulo(2.5), 13.0.modulo(5)].inspect
            """, """
            [:percent, 5]
            [:percent, 1.5]
            [3, 0.5, 3.0, :integer, [:float, 13.0, 5]]
            [[:float, 1.2089258196146292e+24, 2.5], [:float, 1099511627776.0, 2.5], 1.0]
            [:integer, 0.5, 3.0]
            """ + "\n"),
        ("errors", """
            class ZeroDivisionError
              def initialize(text)
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super(text)
              end
            end
            class ArgumentError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            def check
              puts yield
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check { 7.modulo { :empty } }
            check { 7.0.%(1, 2) { :extra } }
            check { 7.%(0) { :integer } }
            check { 7.0.modulo(-0.0) { :float } }
            check { (2**80).modulo(0.0) { :coerced } }
            check { 7.0.modulo(:value) }
            class Invalid
              def coerce(x); [x]; end
            end
            check { 7 % Invalid.new }
            class Invalid
              def coerce(x); raise "callback"; end
            end
            check { 7.modulo(Invalid.new) }
            """, """
            empty
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            extra
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            integer
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            float
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            absent
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            TypeError
            :value can't be coerced into Float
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
