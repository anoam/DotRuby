using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalTruncateTests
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
        ("arguments", """
            class Digit
              def to_int; raise; end
            end
            r = Rational(0)
            [nil, 1.0, "", Digit.new, Rational(1)].each do |d|
              begin
                r.truncate(d)
              rescue StandardError => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            begin
              r.truncate(nil, 2)
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            begin
              r.to_i(0)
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
            TypeError
            not an integer
            ASCII-8BIT
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            ASCII-8BIT
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            """ + "\n"),
        ("dispatch", """
            r = Rational(-31, 2)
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
              def /(other); raise; end
            end
            puts r.to_i, r.truncate, r.truncate(1).inspect, r.truncate(-1)
            class Rational
              def truncate; yield; end
            end
            puts r.to_i, r.truncate { :custom }
            """, """
            -15
            -15
            (-31/2)
            -10
            -15
            custom
            """ + "\n"),
        ("limits", """
            module Warning
              class << self
                def warn(msg); puts :warning; end
              end
            end
            r = Rational(-7, 3)
            [2 ** 40, 2 ** 80].each do |n|
              puts r.truncate(n).equal?(r), r.truncate(-n)
            end
            """, """
            warning
            warning
            true
            0
            warning
            warning
            true
            0
            """ + "\n"),
        ("signed", """
            [Rational(-7, 3), Rational(2200, 7), Rational(-1, 2), Rational(1, 2), Rational(0)].each do |r|
              puts [r.to_i { raise }, r.truncate { raise }, r.truncate(0), r.truncate(2) { raise }, r.truncate(-1)].inspect
            end
            q = Rational(-1, 4)
            s = q.truncate(25)
            puts [s, s.class, s.frozen?, s.equal?(q), q.truncate(1)].inspect
            n = 2 ** 100
            r = Rational(1 - n, n)
            puts [r.to_i, r.truncate, r.truncate(3), r.floor].inspect
            z = Rational(-n * 100)
            puts [z.to_i, z.truncate(-2), z.truncate(1), z.to_i.equal?(z.numerator)].inspect
            """, """
            [-2, -2, -2, (-233/100), 0]
            [314, 314, 314, (7857/25), 310]
            [0, 0, 0, (-1/2), 0]
            [0, 0, 0, (1/2), 0]
            [0, 0, 0, (0/1), 0]
            [(-1/4), Rational, true, false, (-1/5)]
            [0, 0, (-999/1000), -1]
            [-126765060022822940149670320537600, -126765060022822940149670320537600, (-126765060022822940149670320537600/1), false]
            """ + "\n")
    ];
}
