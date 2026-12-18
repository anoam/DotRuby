using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalFloorTests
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
        ("dispatch", """
            r = Rational(-7, 3)
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def to_f; raise; end
              def *(other); raise; end
              def /(other); raise; end
            end
            class Integer
              def div(other); raise; end
              def **(other); raise; end
            end
            puts r.floor, r.floor(2).inspect, r.floor(-2)
            """, """
            -3
            (-117/50)
            -100
            """ + "\n"),
        ("precision", """
            class Digit
              def to_int; raise; end
            end
            x = Rational(0)
            [nil, 2.0, Digit.new, Rational(1)].each do |d|
              begin
                x.floor(d)
              rescue StandardError => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            begin
              x.floor(nil, 2)
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            module Warning
              class << self
                def warn(msg); puts :warning; end
              end
            end
            y = Rational(-7, 3)
            [2 ** 40, 2 ** 80].each do |n|
              puts y.floor(n).equal?(y), y.floor(-n)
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
            warning
            warning
            true
            0
            warning
            warning
            true
            0
            """ + "\n"),
        ("quotient", """
            n = 2 ** 100
            r = Rational(n - 1, n)
            puts [r.div(1), r.div(-1), r.div(Rational(1, n))].inspect
            puts [Rational(-n - 1, n).div(1), 1.div(Rational(n + 1, n))].inspect
            class Rational
              def floor
                yield
              rescue LocalJumpError
                :custom
              end
            end
            puts r.floor { :direct }, r.div(1) { raise }
            """, """
            [0, -1, 1267650600228229401496703205375]
            [-2, 0]
            direct
            custom
            """ + "\n"),
        ("signed", """
            x = Rational(-7, 3)
            puts [x.floor { raise }, x.floor(0), x.floor(1), x.floor(-1)].inspect
            y = Rational(2200, 7)
            puts [y.floor, y.floor(2), y.floor(-2)].inspect
            z = Rational(-1, 4)
            q = z.floor(2)
            puts [q, q.class, q.frozen?, q.equal?(z), z.floor(1)].inspect
            puts [Rational(-200).floor(-2), Rational(0).floor(1), Rational(8).floor(3)].inspect
            n = 2 ** 100
            puts [Rational(n * 7 - 1, 7).floor, Rational(-n * 7 - 1, 7).floor].inspect
            puts Rational(-1, n).floor(25).inspect
            """, """
            [-3, -3, (-12/5), -10]
            [314, (7857/25), 300]
            [(-1/4), Rational, true, false, (-3/10)]
            [-200, (0/1), (8/1)]
            [1267650600228229401496703205375, -1267650600228229401496703205377]
            (-1/10000000000000000000000000)
            """ + "\n")
    ];
}
