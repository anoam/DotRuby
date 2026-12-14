using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerCeilTests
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
            a = 10 ** 30
            small = Integer.sqrt(2 ** 80)
            [small, a].each do |x|
              puts [x.ceil.equal?(x), x.ceil(0).equal?(x), x.ceil(2147483647).equal?(x)].inspect
            end
            puts [1832.ceil(-2), (-1832).ceil(-2), (-1800).ceil(-2), 0.ceil(-4)].inspect
            puts [(edge - 1).ceil(-18), (-edge).ceil(-18), edge.ceil(-19), small.ceil(-3)].inspect
            puts [(a + 11).ceil(-2), (-a - 11).ceil(-2), a.ceil(-30).equal?(a), (-a).ceil(-31)].inspect
            """, """
            [true, true, true]
            [true, true, true]
            [1900, -1800, -1800, 0]
            [5000000000000000000, -4000000000000000000, 10000000000000000000, 1099511628000]
            [1000000000000000000000000000100, -1000000000000000000000000000000, false, 0]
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
              puts (7123).ceil(*args) { :attached }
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
            probe(2147483648)
            probe(2 ** 90)
            probe(Float::NAN)
            """, """
            converted
            7200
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
            integer 2147483648 too big to convert to `int'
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
            big = 10 ** 25 + 7
            class Integer
              def **(n); raise "power"; end
              def *(n); raise "product"; end
              def /(n); raise "divide"; end
              def %(n); raise "modulo"; end
              def floor(n); raise "floor"; end
              def to_int; raise "Integer#to_int"; end
            end
            class Float
              def to_int; raise "Float#to_int"; end
            end
            def apply(x, n)
              puts x.ceil(n) { :called }
            end
            apply(big, -19)
            apply(-123, -1.99)
            apply(123, -0.75)
            class Integer
              def ceil(n); yield; end
            end
            apply(big, -19)
            """, """
            10000010000000000000000000
            -120
            123
            called
            """ + "\n"),
        ("oversized", """
            module Warning
              class << self
                def warn(msg); puts :warn, msg.encoding.name; end
              end
            end
            class ArgumentError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            def probe(x, n)
              puts x.ceil(n) { :attached }
            rescue StandardError => e
              puts e.class, e.message
            end
            probe(-1, -9942066)
            probe(-1, -9942067)
            probe(0, -2147483648)
            class Float
              def coerce(x); puts x.inspect; [11,3]; end
            end
            probe(2, -2147483648)
            probe(-2, -2147483648)
            class Integer
              def coerce(x); puts x.inspect; [7,3]; end
            end
            probe(2, -2147483648)
            """, """
            0
            warn
            ASCII-8BIT
            ASCII-8BIT
            attached
            ArgumentError
            integer overflow: 18444492273895866368 * 4 > 18446744073709551615
            warn
            ASCII-8BIT
            TypeError
            can't convert nil into Float
            warn
            ASCII-8BIT
            nil
            33
            warn
            ASCII-8BIT
            0.0
            -33
            warn
            ASCII-8BIT
            Infinity
            0.0
            33
            """ + "\n"),
        ("custom", """
            module Warning
              class << self
                def warn(msg); end
              end
            end
            class Float
              def coerce(x); [Float::NAN, 1]; end
            end
            begin
              (-1).ceil(-2147483648)
            rescue ArgumentError => e
              puts e.message
            end
            """, """
            integer overflow: 9221120237041090560 * 4 > 18446744073709551615
            """ + "\n")
    ];
}
