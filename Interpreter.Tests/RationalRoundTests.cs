using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalRoundTests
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
        ("diagnostics", """
            class Unsupported
              def to_str; "bad"; end
              def to_s; "original"; end
            end
            r = Rational(5, 2)
            [Unsupported.new, "up\0", "é".b, "é", "é\n"].each do |mode|
              begin
                r.round(half: mode)
              rescue ArgumentError => e
                puts e.message, e.message.encoding.name
              end
            end
            """, """
            invalid rounding mode: original
            ASCII-8BIT
            invalid rounding mode: up\0
            ASCII-8BIT
            invalid rounding mode: \xC3\xA9
            ASCII-8BIT
            invalid rounding mode: é
            UTF-8
            invalid rounding mode: \u00E9\n
            ASCII-8BIT
            """ + "\n"),
        ("dispatch", """
            r = Rational(-5, 2)
            class Rational
              def numerator; raise; end
              def denominator; raise; end
              def to_f; raise; end
              def *(other); raise; end
              def /(other); raise; end
              def floor; raise; end
            end
            class Integer
              def div(other); raise; end
              def round; raise; end
            end
            puts r.round(half: :even), r.round(1).inspect, r.round(-1)
            module Warning
              class << self
                def warn(msg); puts :warning; end
              end
            end
            n = 2 ** 80
            puts r.round(n).equal?(r), r.round(-n, half: :even)
            class Rational
              def round(half: nil); yield half; end
            end
            puts r.round(half: :custom) { |m| m }
            """, """
            -2
            (-5/2)
            0
            warning
            warning
            true
            0
            custom
            """ + "\n"),
        ("keywords", """
            class Mode
              def to_str
                puts :converted
                "eVeN"
              end
              private :to_str
              def to_int; raise; end
            end
            class WrongMode
              def to_str; 1; end
            end
            def observe
              puts yield.inspect
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            r = Rational(5, 2)
            observe { r.round(half: Mode.new) }
            observe { r.round(1, 2, half: false) }
            observe { r.round(half: WrongMode.new) }
            observe { r.round(half: :wrong) }
            observe { r.round(half: Mode.new, extra: true, other: 2) }
            observe { r.round({half: :up}) }
            observe { r.round(Mode.new) }
            observe { r.round(1, 2, half: Mode.new) }
            """, """
            converted
            2
            ArgumentError
            invalid rounding mode: false
            ASCII-8BIT
            TypeError
            can't convert WrongMode to String (WrongMode#to_str gives Integer)
            ASCII-8BIT
            ArgumentError
            invalid rounding mode: wrong
            ASCII-8BIT
            ArgumentError
            unknown keywords: :extra, :other
            ASCII-8BIT
            TypeError
            not an integer
            ASCII-8BIT
            TypeError
            not an integer
            ASCII-8BIT
            converted
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            ASCII-8BIT
            """ + "\n"),
        ("nearest", """
            [-7, -5, 5, 7].each do |i|
              r = Rational(i, 2)
              puts [r.round { raise }, r.round(0, half: :up), r.round(half: :DOWN), r.round(half: "eVen")].inspect
              puts Rational(i, 20).round(1, half: :even).inspect
            end
            [5, 6, -6, 51, -53].each do |i|
              r = Rational(i)
              puts [r.round(-1, half: :even), r.round(-1, half: :down), r.round(-2, half: :even)].inspect
            end
            n = 2 ** 100
            puts [Rational(n - 1, n * 2).round, Rational(n + 1, n * 2).round(half: :down)].inspect
            puts Rational(2 * n + 3, 2).round(half: :even)
            r = Rational(3, 2)
            y = r.round(2_097_171, half: nil)
            puts [y, y.frozen?, y.equal?(r), Rational(0).round(2)].inspect
            """, """
            [-4, -4, -3, -4]
            (-2/5)
            [-3, -3, -2, -2]
            (-1/5)
            [3, 3, 2, 2]
            (1/5)
            [4, 4, 3, 4]
            (2/5)
            [0, 0, 0]
            [10, 10, 0]
            [-10, -10, 0]
            [50, 50, 100]
            [-50, -50, -100]
            [0, 1]
            1267650600228229401496703205378
            [(3/2), true, false, (0/1)]
            """ + "\n")
    ];
}
