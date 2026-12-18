using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericQuoTests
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
        ("errors", """
            class Absent < Numeric; end
            class Wrong < Numeric
              def to_r; 1; end
            end
            class Broken < Numeric
              def to_r; raise "conversion"; end
            end
            [Absent.new, Wrong.new, Broken.new].each do |x|
              begin
                x.quo(0)
              rescue => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            begin
              Broken.new.quo
            rescue => e
              puts e.class, e.message
            end
            begin
              Broken.new.quo(1, 2)
            rescue => e
              puts e.class, e.message
            end
            """, """
            TypeError
            can't convert Absent into Rational
            ASCII-8BIT
            TypeError
            can't convert Wrong to Rational (Wrong#to_r gives Integer)
            ASCII-8BIT
            RuntimeError
            conversion
            UTF-8
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("exact", """
            puts 5.quo(2) { raise }.inspect, 6.quo(3).inspect, (-3).quo(Rational(-4, 5)).inspect
            n = 2 ** 100
            puts (n * 7).quo(n * 9).inspect
            r = Rational(n + 5, n)
            q = 1.quo(r)
            puts q.frozen?, q.numerator.equal?(r.denominator), q.denominator.equal?(r.numerator)
            puts 5.quo(2.0) == 2.5, 5.quo(-0.0).infinite?, 0.quo(0.0).nan?
            [0, Rational(0), "10", :bad].each do |divisor|
              begin
                3.quo(divisor)
              rescue => e
                puts e.class, e.message
              end
            end
            """, """
            (5/2)
            (2/1)
            (15/4)
            (7/9)
            true
            true
            true
            true
            -1
            true
            ZeroDivisionError
            divided by 0
            ZeroDivisionError
            divided by 0
            TypeError
            String can't be coerced into Rational
            TypeError
            :bad can't be coerced into Rational
            """ + "\n"),
        ("hooks", """
            class Measure < Numeric
              def to_r
                yield
              rescue LocalJumpError
                puts :converted
                Rational(2, 3)
              end
              def fdiv(d)
                yield
              rescue LocalJumpError
                [:float, d]
              end
              def /(d); raise "unexpected /"; end
              private :to_r
              private :fdiv
            end
            class Divisor
              def coerce(x)
                puts x.inspect
                [self, :coerced]
              end
              def /(other); other; end
              private :coerce
              private :/
            end
            x = Measure.new
            puts x.quo(2.0) { raise }.inspect
            puts x.quo(2) { raise }.inspect
            puts x.quo(Divisor.new)
            """, """
            [:float, 2.0]
            converted
            (1/3)
            converted
            (2/3)
            coerced
            """ + "\n"),
        ("overrides", """
            class Integer
              def to_r; Rational(7, 5); end
              def fdiv(d); :floating; end
              private :fdiv
            end
            class Rational
              def /(d); raise "unexpected division"; end
              def quo(d); raise "unexpected quo"; end
            end
            puts 3.quo(2).inspect, 3.quo(2.0)
            class Numeric
              def quo(d); :replaced; end
            end
            puts 3.quo(2), 3.0.quo(2)
            """, """
            (7/10)
            floating
            replaced
            1.5
            """ + "\n"),
        ("super", """
            class Rational
              def quo(d); super(d); end
              def to_r; raise "unexpected conversion"; end
              def fdiv(d); :from_fdiv; end
            end
            r = Rational(2, 5)
            puts r.quo(3).inspect, r.quo(3.0)
            class Float
              def quo(d); super(d); end
            end
            puts 1.5.quo(2).inspect
            """, """
            (2/15)
            from_fdiv
            (3/4)
            """ + "\n")
    ];
}
