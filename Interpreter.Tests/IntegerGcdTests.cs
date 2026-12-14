using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerGcdTests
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
        ("numbers", """
            puts [0.gcd(0), 0.gcd(-36), (-36).gcd(0), 36.gcd(60), (-36).gcd(-60)].inspect
            puts [(-36).gcd(60), 36.gcd(-60), (-37).gcd(60), (-37).gcd(-37)].inspect
            edge = 2 ** 62
            big = 2 ** 180
            puts [(-edge).gcd(-edge), (edge-1).gcd(edge+1), (2**63).gcd(-(2**63))].inspect
            puts [(2**184).gcd(-(2**185)), (-big).gcd(0), (big+1).gcd(big)].inspect
            puts [(-edge).gcd(big), (9999**99).gcd(99), 99.gcd(9999**99), big.gcd(big).class].inspect
            """, """
            [0, 36, 36, 12, 12]
            [12, 12, 1, 37]
            [4611686018427387904, 1, 9223372036854775808]
            [24519928653854221733733552434404946937899825954937634816, 1532495540865888858358347027150309183618739122183602176, 1]
            [4611686018427387904, 99, 99, Integer]
            """ + "\n"),
        ("identity", """
            n = 2 ** 105
            m = -n
            puts [n.gcd(0).equal?(n), 0.gcd(n).equal?(n)].inspect
            puts [n.gcd(n).equal?(n), n.gcd(n).equal?(n.gcd(n))].inspect
            puts [m.gcd(0).equal?(m), 0.gcd(m).equal?(0.gcd(m))].inspect
            """, """
            [true, true]
            [false, false]
            [false, false]
            """ + "\n"),
        ("asymmetric", """
            n = 2 ** 62
            a = -n
            b = n + 1
            puts [n.gcd(a).equal?(n), n.gcd(a).equal?(n.gcd(a)), a.gcd(n).equal?(n)].inspect
            puts [a.gcd(n).equal?(a.gcd(n)), n.gcd(n).equal?(n), b.gcd(-b).equal?(b)].inspect
            puts [n.gcd(a-1), n.gcd(a+1), (n+n).gcd(a).equal?(n)].inspect
            """, """
            [true, true, false]
            [false, false, false]
            [1, 1, false]
            """ + "\n"),
        ("strict", """
            class Number < Numeric
              def integer?; raise "sent integer?"; end
              def to_i; raise "sent to_i"; end
              def to_int; raise "sent to_int"; end
              def coerce(x); raise "sent coerce"; end
            end
            class Other
              def to_int; 9; end
            end
            [Number.new, Other.new, 9.0, nil, "9", []].each do |value|
              begin
                puts 0.gcd(value)
              rescue TypeError => e
                puts e.class, e.message
              end
            end
            """, """
            TypeError
            not an integer
            TypeError
            not an integer
            TypeError
            not an integer
            TypeError
            not an integer
            TypeError
            not an integer
            TypeError
            not an integer
            """ + "\n"),
        ("dispatch", """
            def check(n, m); n.gcd(m); end
            big = 2 ** 120
            other = -(2 ** 124)
            class Integer
              def abs; raise "sent abs"; end
              def %(x); raise "sent %"; end
              def zero?; raise "sent zero?"; end
              def to_i; raise "sent to_i"; end
            end
            puts check(-27, 45), check(0, other), check(other, big), check(big, 12)
            class Integer
              def gcd(value); :replacement; end
            end
            puts check(27, 45)
            """, """
            9
            21267647932558653966460912964485513216
            1329227995784915872903807060280344576
            4
            replacement
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("arity")
              end
            end
            class TypeError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("type")
              end
            end
            def check(*args)
              84.gcd(*args) { :callee }
            rescue StandardError => e
              puts e.message
            end
            check { :outer }
            check(1, 2) { :outer }
            check(nil) { :outer }
            puts 84.gcd(36, **{}) { raise "unused" }
            """, """
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            arity
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            arity
            not an integer
            ASCII-8BIT
            callee
            type
            12
            """ + "\n")
    ];
}
