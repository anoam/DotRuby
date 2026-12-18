using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalSubtractTests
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
        ("coercion", """
            class Operand
              def coerce(x)
                puts x.inspect
                [self, 47]
              end
              def -(y)
                yield
              rescue LocalJumpError
                y
              end
              private :coerce
              private :-
            end
            class Bad
              def coerce(x); [x]; end
            end
            class Broken
              def coerce(x); raise "conversion"; end
            end
            r = Rational(1, 3)
            puts r.-(Operand.new) { :unexpected }
            [nil, :x, "1", Bad.new, Broken.new].each do |v|
              begin
                r - v
              rescue => e
                puts e.class, e.message
              end
            end
            begin
              r.-()
            rescue ArgumentError => e
              puts e.message
            end
            begin
              r.-(1, 2)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            (1/3)
            47
            TypeError
            nil can't be coerced into Rational
            TypeError
            :x can't be coerced into Rational
            TypeError
            String can't be coerced into Rational
            TypeError
            coerce must return [x, y]
            RuntimeError
            conversion
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("dispatch", """
            r = Rational(3, 4)
            tiny = Rational(-1, 2 ** 1500)
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def to_f; raise; end
            end
            puts (r - 0.25).class, (r - 0.25) == 0.5, (0.25 - r) == -0.5
            puts (1.0 / (tiny - 0.0)).infinite?, (r - Float::NAN).nan?
            class Rational
              def coerce(x); [x, 1]; end
            end
            puts (r - r).inspect, 4 - r, (4.0 - r) == 3.0
            class Rational
              def -(x); yield x; end
            end
            puts r.-(7) { |x| x + 1 }
            """, """
            Float
            true
            true
            -1
            true
            (0/1)
            3
            true
            8
            """ + "\n"),
        ("exact", """
            r = Rational(5, 6)
            puts (r - Rational(1, 10)).inspect, (r - Rational(-2, 3)).inspect
            puts (r - r).inspect, (r - 3).inspect, (-3 - r).inspect
            n = 2 ** 100
            x = Rational(1, n)
            puts (x - Rational(3, 5 * n)).inspect
            puts (n - Rational(n * 7 - 2, 7)).inspect
            [x.-(0) { raise }, x - 1, x - Rational(0)].each do |v|
              puts [v.class, v.frozen?, v.equal?(x), v.denominator.equal?(n)].inspect
            end
            puts (Rational(n) - 0).numerator.equal?(n)
            """, """
            (11/15)
            (3/2)
            (0/1)
            (-13/6)
            (-23/6)
            (1/3169126500570573503741758013440)
            (2/7)
            [Rational, true, false, true]
            [Rational, true, false, true]
            [Rational, true, false, false]
            false
            """ + "\n")
    ];
}
