using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatRealPowerTests
{
    public static IEnumerable<object[]> PowerCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(PowerCases))]
    public void MatchesPowerContract(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("powers", """
            odd = 2 ** 53 + 1
            huge = 10 ** 400
            class Integer
              def to_f; raise "to_f"; end
              def coerce(x); raise "Integer coerce"; end
            end
            class Float
              def *(x); raise "multiply"; end
              def coerce(x); raise "Float coerce"; end
            end
            puts (-2.5).**(2, **{}) { raise "block" }, (2.0 ** 0).class
            puts 4.0 ** -1, 16.0 ** 0.5, (-2.0) ** -3.0
            puts (2.0 ** -52 == Float::EPSILON), (2.0 ** -1022 == Float::MIN)
            puts ((2.0 ** -1074) > 0.0), (-1.0) ** odd, 0.5 ** huge, (2.0 ** huge).infinite?
            puts [(-0.0) ** 3, (-0.0) ** -3, (-0.0) ** 0.5, (-Float::INFINITY) ** -1.0].inspect
            puts (Float::MAX ** 2).infinite?, (-1.0) ** Float::INFINITY
            puts Float::NAN ** 0, (Float::NAN ** 2).nan?, (2.0 ** Float::NAN).nan?, 1.0 ** Float::NAN
            """, """
            6.25
            Float
            0.25
            4.0
            -0.125
            true
            true
            true
            1.0
            0.0
            1
            [-0.0, -Infinity, 0.0, -0.0]
            1
            1.0
            1.0
            true
            true
            1.0
            """ + "\n"),
        ("coercion", """
            class Exponent
              def coerce(x)
                yield
              rescue LocalJumpError
                [self, x]
              end
              private :coerce
              def **(x)
                yield
              rescue LocalJumpError
                [:power, x]
              end
              private :**
            end
            def power(x)
              puts 0.5.**(x) { raise "forwarded" }.inspect
            rescue RuntimeError => e
              puts e.message
            end
            x = Exponent.new
            power(x)
            class Exponent
              def **(x); raise "from **"; end
            end
            power(x)
            class Exponent
              def coerce(x); raise "from coerce"; end
            end
            power(x)
            class Exponent
              def coerce(x); [25.0, x]; end
            end
            power(x)
            class Float
              def **(x); :override; end
            end
            power(x)
            """, """
            [:power, 0.5]
            from **
            from coerce
            5.0
            :override
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(text)
                puts text.encoding.name, yield
                super(text)
              end
            end
            class TypeError
              def initialize(text)
                puts text.encoding.name, yield
                super(text)
              end
            end
            class Scalar
              def to_f; raise "to_f"; end
              class << self
                def to_s; "exponent"; end
              end
            end
            def check(*args)
              puts 3.0.**(*args) { :inner }
            rescue StandardError => e
              puts e.class, e.message
            end
            check { :outer }
            check(1, 2)
            check(nil)
            check(Scalar.new)
            class Scalar
              def coerce(x); [x]; end
            end
            check(Scalar.new)
            """, """
            ASCII-8BIT
            inner
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            inner
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            inner
            TypeError
            nil can't be coerced into Float
            ASCII-8BIT
            inner
            TypeError
            exponent can't be coerced into Float
            ASCII-8BIT
            inner
            TypeError
            coerce must return [x, y]
            """ + "\n"),
        ("complex results", """
            z = (-8.0).**(0.5) { raise }
            puts [z.class, z.frozen?, 1.0 / z.real, (z.imag - 2.8284271247461903).abs < 1e-14].inspect
            z = (-1.0) ** Float::NAN
            puts [z.class, z.real.nan?, z.imag.nan?].inspect
            [-0.5, -1.5].each do |exp|
              z = (-Float::INFINITY) ** exp
              puts [z.class, 1.0 / z.real, 1.0 / z.imag].inspect
            end
            """, """
            [Complex, true, Infinity, true]
            [Complex, true, true]
            [Complex, Infinity, -Infinity]
            [Complex, Infinity, Infinity]
            """ + "\n")
    ];
}
