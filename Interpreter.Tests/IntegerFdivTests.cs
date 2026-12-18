using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerFdivTests
{
    [Theory]
    [InlineData("0.fdiv(0)", 0x7ff8000000000000UL)]
    [InlineData("0.fdiv(-0.0)", 0x7ff8000000000000UL)]
    [InlineData("0.fdiv(-2 ** 1500)", 0x8000000000000000UL)]
    public void PreservesNativeZeroAndNaNBits(string source, ulong expected)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var value = Assert.IsType<RubyFloat>(runtime.Execute(source));
        Assert.Equal(expected, BitConverter.DoubleToUInt64Bits(value.Value));
    }

    [Fact]
    public void OnlyTheTaggedIntegerPathQuietsASignalingNaN()
    {
        const ulong input = 0x7ff0000000000032UL;
        var runtime = NumericNativeCases.WithFloatInput(input);
        var small = Assert.IsType<RubyFloat>(runtime.Execute("1.fdiv(Input)"));
        var large = Assert.IsType<RubyFloat>(runtime.Execute("(2 ** 62).fdiv(Input)"));
        Assert.Equal(0x7ff8000000000032UL, BitConverter.DoubleToUInt64Bits(small.Value));
        Assert.Equal(input, BitConverter.DoubleToUInt64Bits(large.Value));
    }

    [Fact]
    public void CoprimeValuesKeepTheOriginalIntegerRepresentation()
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var result = runtime.Execute("x = 2 ** 62 - 2; Integer.sqrt(x * x).fdiv(2 ** 53 + 1)");
        Assert.Equal(512.0, Assert.IsType<RubyFloat>(result).Value);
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
        ("dispatch", """
            class Pair
              def initialize(value); @value = value; end
              def coerce(x); [self, @value]; end
              def fdiv(y)
                yield
              rescue LocalJumpError
                y
              end
              private :coerce
              private :fdiv
            end
            class Answer
              def to_f; 2.5; end
              private :to_f
            end
            n = 2 ** 1300
            r = Rational(n + 1, n)
            class Integer
              def to_f; raise; end
              def /(x); raise; end
              def gcd(x); raise; end
            end
            class Float
              def /(x); raise; end
            end
            class Rational
              def to_f; raise; end
            end
            puts 15.fdiv(6), 7.fdiv(2.0), 2.fdiv(Pair.new(7)) { raise }
            puts n.fdiv(Pair.new(Answer.new)) { raise }
            puts 3.fdiv(Pair.new(Rational(9, 4))), 3.fdiv(Pair.new(r)).nan?
            class Integer
              def fdiv(x); yield x; end
            end
            puts 4.fdiv(:replaced) { |x| x }
            """, """
            2.5
            3.5
            7.0
            2.5
            2.25
            true
            replaced
            """ + "\n"),
        ("errors", """
            class Pair
              def initialize(result); @result = result; end
              def coerce(x); [self, @result]; end
              def fdiv(y); y; end
            end
            class Bad
              def coerce(x); [x]; end
              def to_f; :bad; end
            end
            [nil, Bad.new, Pair.new(nil), Pair.new("3.5"), Pair.new(Bad.new)].each do |arg|
              begin
                7.fdiv(arg)
              rescue TypeError => e
                puts e.message
              end
            end
            begin
              1.fdiv
            rescue ArgumentError => e
              puts e.message
            end
            begin
              1.fdiv(1, 2)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            nil can't be coerced into Integer
            coerce must return [x, y]
            no implicit conversion to float from nil
            no implicit conversion to float from string
            can't convert Bad to Float (Bad#to_f gives Symbol)
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("limits", """
            huge = 2 ** 1024
            [0, 0.0, -0.0].each do |zero|
              puts 0.fdiv(zero).nan?, (2 ** 1023).fdiv(zero).infinite?
              begin
                huge.fdiv(zero)
              rescue ZeroDivisionError => e
                puts e.message
              end
            end
            puts huge.fdiv(Float::NAN).nan?, (-huge).fdiv(0.0.next_float).infinite?
            [Float::INFINITY, -Float::INFINITY].each do |inf|
              puts (1.0 / 3.fdiv(inf)).infinite?
              begin
                huge.fdiv(inf)
              rescue FloatDomainError => e
                puts e.message
              end
            end
            """, """
            true
            1
            divided by 0
            true
            1
            divided by 0
            true
            -1
            divided by 0
            true
            -1
            1
            Infinity
            -1
            -Infinity
            """ + "\n"),
        ("precision", """
            puts 3.fdiv(2) { raise }, 8.fdiv(2.0).class, 7.fdiv(Rational(-7, 4))
            d = 2 ** 53 + 1
            puts (2 ** 62 - 2).fdiv(d) == 511.99999999999994
            puts (2 ** 62).fdiv(d) == 512.0
            n = 10 ** 342
            puts (5 * n).fdiv(9 * n) == 0.5555555555555556
            puts (2 ** 1500 + 1).fdiv(2 ** 1501 + 3) == 0.5
            x = 38824478986244747304505246137699818961094947
            y = 2040884708564897259251819092790754334964675
            puts x.fdiv(y) == 19.023357283883627, x.fdiv(-y) == -19.023357283883623
            puts (2 ** 1024).fdiv(Float::MAX) == 1.0000000000000002
            puts (-2 ** 1024).fdiv(-1.0e130) == 1.7976931348623157e178
            puts 1.fdiv(2 ** 1074) == 0.0.next_float
            puts (1.0 / 1.fdiv(-2 ** 1075)).infinite?, (1.0 / 0.fdiv(-3)).infinite?
            """, """
            1.5
            Float
            -4.0
            true
            true
            true
            true
            true
            true
            true
            true
            true
            -1
            -1
            """ + "\n")
    ];
}
