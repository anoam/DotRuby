using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerLcmTests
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
            puts [0.lcm(0), 0.lcm(-15), (-15).lcm(0), 398.lcm(398), 200.lcm(2001)].inspect
            puts [36.lcm(60), (-36).lcm(60), 36.lcm(-60), (-36).lcm(-60)].inspect
            n = 2 ** 62
            puts [(-n).lcm(-n), (n-1).lcm(n+1), n.lcm(3), n.lcm(3).class].inspect
            p = 2 ** 100
            puts [(-p).lcm(p-1), (p+p).lcm(p+p+p), p.lcm(0), 0.lcm(-p)].inspect
            huge = 9999 ** 99
            puts [99.lcm(huge).equal?(huge), huge.lcm(99) == huge, huge.lcm(99).equal?(huge)].inspect
            """, """
            [0, 0, 0, 398, 400200]
            [180, 180, 180, 180]
            [4611686018427387904, 21267647932558653966460912964485513215, 13835058055282163712, Integer]
            [1606938044258990275541962092339894951921974764381296132096000, 7605903601369376408980219232256, 0, 0]
            [true, true, false]
            """ + "\n"),
        ("identity", """
            p = 2 ** 100
            q = 2 ** 100
            r = p + p
            n = 2 ** 62
            [[1,p],[p,1],[p,q],[p,r],[r,p],[p,2],[-1,p],[p,-1],[-p,-p],[n,-n],[-n,n],[n,p]].each do |x,y|
              a = x.lcm(y)
              puts [a.equal?(x), a.equal?(y), a.equal?(x.lcm(y))].inspect
            end
            """, """
            [false, true, true]
            [true, false, true]
            [false, true, true]
            [false, true, true]
            [false, false, false]
            [false, false, false]
            [false, false, false]
            [false, false, false]
            [false, false, false]
            [false, false, false]
            [false, false, false]
            [false, true, true]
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
                puts x.lcm(y)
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
            def check(x,y); x.lcm(y); end
            p = 2 ** 100
            class Integer
              def gcd(value); raise "sent gcd"; end
              def abs; raise "sent abs"; end
              def /(value); raise "sent /"; end
              def zero?; raise "sent zero?"; end
            end
            puts check(-27,45), check(0,p), check(p,6)
            class Integer
              def lcm(value); :replacement; end
            end
            puts check(-27,45)
            """, """
            135
            0
            3802951800684688204490109616128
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
              0.lcm(*args) { :callee }
            rescue StandardError => e
              puts e.message
            end
            check { :outer }
            check(1, 2) { :outer }
            check(nil) { :outer }
            puts 36.lcm(60, **{}) { raise "unused" }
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
            180
            """ + "\n")
    ];
}
