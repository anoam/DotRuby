using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalIntegerPowerTests
{
    [Fact]
    public void OverflowOfBothComponentsReturnsTheNativeQuietNaN()
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var value = Assert.IsType<RubyFloat>(runtime.Execute("Rational(-2, 3) ** (2 ** 40)"));
        Assert.Equal(0x7ff8000000000000UL, BitConverter.DoubleToUInt64Bits(value.Value));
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
        ("exact", """
            x = Rational(3, -4)
            puts (x ** -3).inspect, (x ** -4).inspect, (x ** 0).inspect, (x ** 4).inspect
            n = 2 ** 80
            puts (Rational(3, -n) ** -4).inspect
            [Rational(n), Rational(1, n), Rational(-1, n), Rational(n + 1, n)].each do |r|
              y = r ** 1
              z = r ** -1
              puts [y == r, y.equal?(r), y.frozen?, y.numerator.equal?(r.numerator),
                    y.denominator.equal?(r.denominator), z.denominator.equal?(r.numerator),
                    z.numerator.equal?(r.denominator)].inspect
            end
            puts (Rational(0) ** 0).inspect, (Rational(0) ** n).inspect
            puts (Rational(1) ** -n).inspect, (Rational(-1) ** (-n - 1)).inspect
            """, """
            (-64/27)
            (256/81)
            (1/1)
            (81/256)
            (2135987035920910082395021706169552114602704522356652769947041607822219725780640550022962086936576/81)
            [true, false, true, true, true, true, true]
            [true, false, true, true, true, true, true]
            [true, false, true, true, false, false, false]
            [true, false, true, false, false, false, false]
            (1/1)
            (0/1)
            (1/1)
            (-1/1)
            """ + "\n"),
        ("dispatch", """
            x = Rational(-2, 3)
            b = 2 ** 80
            def power(r, p)
              puts r.**(p) { :callee }.inspect
            end
            class Integer
              def **(n); raise; end
              def pow(n); raise; end
            end
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def to_f; raise; end
            end
            class Float
              def **(n); raise; end
            end
            module Warning
              class << self
                def warn(msg); puts :warning; end
              end
            end
            power(x, -3)
            power(x, 2)
            power(x, b)
            class Rational
              def **(p); yield; end
            end
            power(x, 2)
            """, """
            (-27/8)
            (4/9)
            warning
            0.0
            :callee
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            class ZeroDivisionError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            def probe(*args)
              puts Rational(0).**(*args) { :callee }
            rescue StandardError => e
              puts e.class, e.message
            end
            probe()
            probe(1, 2)
            probe(-1)
            probe(-(2 ** 80))
            """, """
            ASCII-8BIT
            callee
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            callee
            ZeroDivisionError
            divided by 0
            """ + "\n"),
        ("zero", """
            x = Rational(0)
            n = 2 ** 80
            class Integer
              def <(other)
                puts other
                self == 2
              end
              private :<
            end
            puts (x ** 0).inspect, (x ** -n).inspect
            begin
              x ** 2
            rescue ZeroDivisionError => e
              puts e.message
            end
            """, """
            0
            (1/1)
            (0/1)
            0
            divided by 0
            """ + "\n"),
        ("bounds", """
            module Warning
              class << self
                def warn(msg); puts :warning; end
              end
            end
            x = Rational(-(2 ** 127))
            puts (x ** 262144).numerator.bit_length
            puts (x ** 262145).infinite?
            puts (x ** -262145).inspect
            p = 2 ** 40 + 1
            puts (Rational(-2) ** p).infinite?
            puts (Rational(-2, 3) ** -p).nan?
            puts (Rational(-2) ** Integer.sqrt(p * p)).infinite?
            puts (Rational(-2) ** -(2 ** 62)).inspect
            n = 2 ** 80
            puts (Rational(-2, 3) ** n).inspect
            puts (Rational(n + 1, n) ** -n).inspect
            module Warning
              class << self
                def warn(msg); raise "interrupted"; end
              end
            end
            begin
              Rational(2) ** n
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            33292289
            warning
            -1
            warning
            (0/1)
            warning
            1
            warning
            warning
            true
            warning
            -1
            warning
            (0/1)
            warning
            0.0
            warning
            1.0
            interrupted
            """ + "\n")
    ];
}
