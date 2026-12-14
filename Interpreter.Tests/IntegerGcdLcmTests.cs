using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerGcdLcmTests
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
            a = 36.gcdlcm(60)
            b = 36.gcdlcm(60)
            puts [a.class, a.size, a.equal?(b), a[0].class, a[1].class].inspect
            a << :changed
            puts [a, b, 36.gcdlcm(60)].inspect
            puts [(-36).gcdlcm(60), 36.gcdlcm(-60), (-36).gcdlcm(-60), 398.gcdlcm(398)].inspect
            puts [0.gcdlcm(0), (-42).gcdlcm(0), 0.gcdlcm(-42), 29.gcdlcm(17)].inspect
            n = 2 ** 62
            puts [(-n).gcdlcm(-n), (n-1).gcdlcm(n+1), n.gcdlcm(-n)].inspect
            p = 2 ** 100
            puts [(-p).gcdlcm(p-1), (p+p).gcdlcm(p+p+p)].inspect
            u = 91999 ** 99
            v = 9999 ** 89
            puts [99.gcdlcm(u) == [99.gcd(u), 99.lcm(u)], v.gcdlcm(99) == [v.gcd(99), v.lcm(99)]].inspect
            """, """
            [Array, 2, false, Integer, Integer]
            [[12, 180, :changed], [12, 180], [12, 180]]
            [[12, 180], [12, 180], [12, 180], [398, 398]]
            [[0, 0], [42, 0], [42, 0], [1, 493]]
            [[4611686018427387904, 4611686018427387904], [1, 21267647932558653966460912964485513215], [4611686018427387904, 4611686018427387904]]
            [[1, 1606938044258990275541962092339894951921974764381296132096000], [1267650600228229401496703205376, 7605903601369376408980219232256]]
            [true, true]
            """ + "\n"),
        ("identity", """
            n = 2 ** 62
            p = 2 ** 100
            q = 2 ** 100
            r = p + p
            [[n,-n],[-n,n],[n,n],[n+1,-n-1],[0,p],[p,0],[0,-p],[-p,0],[1,p],[p,1],[-1,p],[p,-1],[p,q],[p,r],[r,p],[2,p],[-2,p]].each do |x,y|
              a = x.gcdlcm(y)
              b = x.gcdlcm(y)
              g = a[0]
              l = a[1]
              puts [g.equal?(x), g.equal?(y), g.equal?(b[0]), l.equal?(x), l.equal?(y), l.equal?(b[1]), g.equal?(l)].inspect
            end
            """, """
            [true, false, true, false, false, false, false]
            [false, false, false, false, false, false, false]
            [false, false, false, true, true, true, false]
            [false, false, false, false, false, false, false]
            [false, true, true, true, false, true, false]
            [true, false, true, false, true, true, false]
            [false, false, false, true, false, true, false]
            [false, false, false, false, true, true, false]
            [true, false, true, false, true, true, false]
            [false, true, true, true, false, true, false]
            [false, false, true, false, false, false, false]
            [false, false, true, false, false, false, false]
            [false, false, false, false, true, true, false]
            [false, false, false, false, true, true, false]
            [false, false, false, false, false, false, false]
            [true, false, true, false, true, true, false]
            [false, false, true, false, false, false, false]
            """ + "\n"),
        ("strict", """
            class Pretend < Numeric
              def integer?; raise "sent integer?"; end
              def to_i; raise "sent to_i"; end
              def to_int; raise "sent to_int"; end
              def coerce(x); raise "sent coerce"; end
            end
            class Convertible
              def to_int; 9; end
            end
            [[0,Pretend.new],[36,Pretend.new],[0,Convertible.new],[39,3.8],[0,nil],[45872,[]],[7,"3"]].each do |x,y|
              begin
                puts x.gcdlcm(y).inspect
              rescue TypeError => e
                puts [e.class, e.message].inspect
              end
            end
            """, """
            [TypeError, "not an integer"]
            [TypeError, "not an integer"]
            [TypeError, "not an integer"]
            [TypeError, "not an integer"]
            [TypeError, "not an integer"]
            [TypeError, "not an integer"]
            [TypeError, "not an integer"]
            """ + "\n"),
        ("dispatch", """
            def check(x,y); x.gcdlcm(y); end
            p = 2 ** 100
            class Integer
              def gcd(value); raise "sent gcd"; end
              def lcm(value); raise "sent lcm"; end
              def abs; raise "sent abs"; end
              def /(value); raise "sent /"; end
              def zero?; raise "sent zero?"; end
            end
            puts check(-27,45).inspect, check(0,p).inspect, check(p,6).inspect
            class Integer
              def gcdlcm(value); :replacement; end
            end
            puts check(-27,45)
            """, """
            [9, 135]
            [1267650600228229401496703205376, 0]
            [2, 3802951800684688204490109616128]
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
              0.gcdlcm(*args) { :callee }
            rescue StandardError => e
              puts e.message
            end
            check { :outer }
            check(1, 2) { :outer }
            check(nil) { :outer }
            puts 36.gcdlcm(60, **{}) { raise "unused" }.inspect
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
            [12, 180]
            """ + "\n")
    ];
}
