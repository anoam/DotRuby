using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalRationalizeTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Fact]
    public void CyclicOverridesReachTheInterpreterLimit()
    {
        // A DotRuby resource guard. This expansion has no terminating native reference.
        var result = NumericNativeCases.Run("""
            class Rational
              def ceil
                1
              end
              def <=>(other)
                1
              end
            end
            begin
              Rational(1,2).rationalize(Rational(1,8))
            rescue RangeError => error
              puts error.message
            end
            """, json: false, optimize: false, optimizeExits: false);
        Assert.Equal("rationalize did not converge\n", result);
    }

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
        ("overflow", """
            begin
              Rational(1,2**1025).rationalize(0.5**1074)
            rescue FloatDomainError => e
              puts e.class, e.message, e.message.encoding.name
            end
            """, "FloatDomainError\nInfinity\nASCII-8BIT\n"),
        ("identity", """
            LARGE = 2 ** 96
            class Rational
              def ceil
                if numerator < denominator
                  1
                else
                  LARGE
                end
              end
            end
            puts Rational(LARGE).rationalize(1).numerator.equal?(LARGE)
            eps = Rational(1,3 * LARGE * LARGE)
            puts Rational(-1,LARGE).rationalize(eps).denominator.equal?(LARGE)
            """, "true\ntrue\n"),
        ("dispatch", """
            class Tolerance
              def abs
                puts :abs
                Rational(1,8)
              end
              private :abs
            end
            class Rational
              def +(other)
                raise
              end
              def -(other)
                raise
              end
              def ceil
                puts inspect
                2
              end
              private :ceil
            end
            class Integer
              def abs
                raise
              end
            end
            class Float
              def ceil
                raise
              end
            end
            r = Rational(-9,4)
            puts r.rationalize(Tolerance.new).inspect, r.rationalize(-1).inspect
            puts r.rationalize(0.01).inspect
            class Rational
              def rationalize(epsilon)
                yield epsilon
              end
            end
            puts r.rationalize(:replacement) { |x| x }
            """, """
            abs
            (17/8)
            (5/4)
            (-2/1)
            (-2/1)
            (-9/4)
            replacement
            """ + "\n"),
        ("errors", """
            r = Rational(3,8)
            begin
              r.rationalize(nil, 1)
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            [nil, :x, 0.0/0.0, 1.0/0.0].each do |eps|
              begin
                r.rationalize(eps)
              rescue => e
                puts e.class
              end
            end
            class Rational
              def abs
                raise "from abs"
              end
              private :abs
            end
            begin
              r.rationalize(r)
            rescue => error
              puts error.message
            end
            """, """
            wrong number of arguments (given 2, expected 0..1)
            ASCII-8BIT
            NoMethodError
            NoMethodError
            FloatDomainError
            FloatDomainError
            from abs
            """ + "\n"),
        ("intervals", """
            x = Rational(-5404319552844595, 18014398509481984)
            puts x.rationalize { raise }.equal?(x)
            [0, Rational(0), -0.0, 1.0e-25, -0.05, 0.001, Rational(-1,10), -2].each do |eps|
              y = x.rationalize(eps) { raise }
              puts [y, y.equal?(x), y.frozen?].inspect
            end
            puts Rational(0).rationalize(2).inspect
            puts Rational(7,4).rationalize(Rational(1,4)).inspect
            puts Rational(355,113).rationalize(0.002).inspect
            n = 2 ** 100
            puts Rational(n+1,n).rationalize(Rational(1,n)).inspect
            """, """
            true
            [(-5404319552844595/18014398509481984), true, true]
            [(-5404319552844595/18014398509481984), true, true]
            [(-5404319552844595/18014398509481984), true, true]
            [(-5404319552844595/18014398509481984), true, true]
            [(-1/3), false, true]
            [(-3/10), false, true]
            [(-1/3), false, true]
            [(1/1), false, true]
            (-2/1)
            (2/1)
            (22/7)
            (1/1)
            """ + "\n"),
        ("steps", """
            class Rational
              def -(n)
                puts [self, n].inspect
                raise "lower step"
              end
              private :-
            end
            begin
              Rational(7,4).rationalize(Rational(1,4))
            rescue => error
              puts error.message
            end
            class Integer
              def -(n)
                puts [self, n].inspect
                raise "coefficient"
              end
              private :-
            end
            begin
              Rational(2,7).rationalize(0.05)
            rescue => error
              puts error.message
            end
            """, """
            [(2/1), 1]
            lower step
            [1, 1]
            coefficient
            """ + "\n")
    ];
}
