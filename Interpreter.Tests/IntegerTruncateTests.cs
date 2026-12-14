using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerTruncateTests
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
        ("decimal", """
            edge = 2 ** 62
            a = 10 ** 20
            small = Integer.sqrt(2 ** 80)
            [small, a, -a].each do |x|
              puts [x.truncate.equal?(x), x.truncate(0).equal?(x), x.truncate(2147483647).equal?(x)].inspect
            end
            puts [1832.truncate(-2), (-1832).truncate(-2), (-1800).truncate(-2), 0.truncate(-1)].inspect
            puts [(edge - 1).truncate(-18), (-edge).truncate(-18), edge.truncate(-19), small.truncate(-3)].inspect
            puts [(-a - 1).truncate(-2), (-a).truncate(-2), (-a + 1).truncate(-2), (-a).truncate(-20)].inspect
            puts [a.truncate(-2), a.truncate(-2).equal?(a), (a + 11).truncate(-19)].inspect
            module Warning
              class << self
                def warn(msg); raise "unexpected warning"; end
              end
            end
            puts [(-a).truncate(-2147483648), 27.truncate(-9942067)].inspect
            """, """
            [true, true, true]
            [true, true, true]
            [true, true, true]
            [1800, -1800, -1800, 0]
            [4000000000000000000, -4000000000000000000, 0, 1099511627000]
            [-100000000000000000000, -99999999999999999900, -99999999999999999900, 0]
            [100000000000000000000, false, 100000000000000000000]
            [0, 0]
            """ + "\n"),
        ("precision", """
            class Places
              def to_int
                yield
              rescue LocalJumpError
                puts :converted
                $digits
              end
              private :to_int
            end
            def probe(*args)
              puts (-7123).truncate(*args) { :attached }
            rescue StandardError => e
              puts e.class, e.message
            end
            class RangeError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            p = Places.new
            $digits = -2
            probe(p)
            probe(p, 0)
            $digits = "0"
            probe(p)
            class Places
              def to_int; raise "changed"; end
            end
            probe(p)
            probe(nil)
            probe(-2147483649)
            probe(2 ** 90)
            probe(Float::NAN)
            """, """
            converted
            -7100
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            converted
            TypeError
            can't convert Places to Integer (Places#to_int gives String)
            RuntimeError
            changed
            TypeError
            no implicit conversion from nil to integer
            ASCII-8BIT
            attached
            RangeError
            integer -2147483649 too small to convert to `int'
            ASCII-8BIT
            attached
            RangeError
            bignum too big to convert into `long'
            ASCII-8BIT
            attached
            RangeError
            float NaN out of range of integer
            """ + "\n"),
        ("dispatch", """
            big = -(10 ** 25)
            class Integer
              def **(n); raise "power"; end
              def %(n); raise "modulo"; end
              def size; raise "size"; end
              def floor(n); raise "floor"; end
              def ceil(n); raise "ceil"; end
              def to_int; raise "Integer#to_int"; end
            end
            class Float
              def to_int; raise "Float#to_int"; end
            end
            def apply(x, n)
              puts x.truncate(n) { :called }
            end
            apply(big, -19)
            apply(-123, -1.99)
            apply(123, -0.75)
            class Integer
              def truncate(n); yield; end
            end
            apply(big, -19)
            """, """
            -9999990000000000000000000
            -120
            123
            called
            """ + "\n")
    ];
}
