using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalCeilTests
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
        ("digits", """
            [Rational(2200, 7), Rational(-2200, 7), Rational(1, 200), Rational(-1, 200), Rational(0), Rational(-300)].each do |r|
              puts [r.ceil { raise }, r.ceil(0), r.ceil(-2), r.ceil(2) { raise }].inspect
            end
            q = Rational(5, 4)
            s = q.ceil(24)
            puts [s, s.frozen?, s.equal?(q), q.ceil(1)].inspect
            b = 2 ** 100
            r = Rational(b + 1, b)
            puts [r.ceil, r.ceil(4), Rational(1 - b, b).ceil, Rational(b * 100 + 1).ceil(-2)].inspect
            puts Rational(1, b).ceil(-25), Rational(-1, b).ceil(-25)
            """, """
            [315, 315, 400, (31429/100)]
            [-314, -314, -300, (-7857/25)]
            [1, 1, 100, (1/100)]
            [0, 0, 0, (0/1)]
            [0, 0, 0, (0/1)]
            [-300, -300, -300, (-300/1)]
            [(5/4), true, false, (13/10)]
            [2, (10001/10000), 0, 126765060022822940149670320537700]
            10000000000000000000000000
            0
            """ + "\n"),
        ("dispatch", """
            r = Rational(-13, 3)
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def to_f; raise; end
              def floor; raise; end
              def *(other); raise; end
              def /(other); raise; end
            end
            class Integer
              def div(other); raise; end
              def -@; raise; end
            end
            puts r.ceil, r.ceil(1).inspect, r.ceil(-1)
            class Rational
              def ceil(n); yield n; end
            end
            puts r.ceil(2) { |n| n + 4 }
            """, """
            -4
            (-43/10)
            0
            6
            """ + "\n"),
        ("errors", """
            class Precision
              def to_int; raise; end
            end
            r = Rational(1, 3)
            [nil, 1.0, Rational(1), Precision.new].each do |d|
              begin
                r.ceil(d)
              rescue StandardError => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            begin
              r.ceil(nil, 2) { raise }
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            """, """
            TypeError
            not an integer
            ASCII-8BIT
            TypeError
            not an integer
            ASCII-8BIT
            TypeError
            not an integer
            ASCII-8BIT
            TypeError
            not an integer
            ASCII-8BIT
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            ASCII-8BIT
            """ + "\n"),
        ("overflow", """
            module Warning
              class << self
                def warn(msg); puts :warning; end
              end
            end
            r = Rational(3, 5)
            [2 ** 40, 2 ** 80].each do |d|
              puts r.ceil(d).equal?(r)
              puts r.ceil(-d)
            end
            """, """
            warning
            true
            warning
            0
            warning
            true
            warning
            0
            """ + "\n")
    ];
}
