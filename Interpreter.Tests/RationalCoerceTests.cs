using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalCoerceTests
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
            r = Rational(-3, 4)
            tiny = Rational(-1, 2 ** 1500)
            class Rational
              def to_f; raise "public conversion"; end
              def numerator; raise "reader"; end
            end
            module Kernel
              def Rational(n); raise "factory"; end
            end
            f = Float::NAN
            a = r.coerce(f)
            puts [a[0].equal?(f), a[1].class, a[1] == -0.75].inspect
            puts (1.0 / tiny.coerce(-0.0)[1]).infinite?
            puts r.coerce(5).inspect
            class Rational
              def coerce(x); yield x; end
            end
            puts r.coerce(7) { |x| x + 1 }
            """, """
            [true, Float, true]
            -1
            [(5/1), (-3/4)]
            8
            """ + "\n"),
        ("errors", """
            class Operand < Numeric
              def to_f; raise "converted"; end
              def coerce(x); raise "reversed"; end
            end
            r = Rational(5)
            [nil, :x, "1.5", Operand.new].each do |v|
              begin
                r.coerce(v)
              rescue TypeError => e
                puts e.message
              end
            end
            begin
              r.coerce
            rescue ArgumentError => e
              puts e.message
            end
            begin
              r.coerce(nil, nil)
            rescue ArgumentError => e
              puts e.message
            end
            class TypeError
              def initialize(msg)
                puts msg.encoding.name, yield
                super(msg)
              end
            end
            begin
              r.coerce(false) { :error_block }
            rescue TypeError => e
              puts e.message
            end
            """, """
            NilClass can't be coerced into Rational
            Symbol can't be coerced into Rational
            String can't be coerced into Rational
            Operand can't be coerced into Rational
            wrong number of arguments (given 0, expected 1)
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            error_block
            FalseClass can't be coerced into Rational
            """ + "\n"),
        ("exact", """
            r = Rational(-3, 4)
            n = 2 ** 100
            a = r.coerce(n) { raise "unexpected yield" }
            b = r.coerce(n)
            puts [a.class, a.size, a[0].class, a[0].numerator.equal?(n), a[0].denominator, a[1].equal?(r)].inspect
            puts [a.equal?(b), a[0].equal?(b[0]), a[0].frozen?].inspect
            puts r.coerce(-8).inspect, r.coerce(0).inspect
            q = Rational(-3, 4)
            pair = r.coerce(q)
            puts [pair[0].equal?(q), pair[1].equal?(r), pair.equal?(r.coerce(q))].inspect
            puts r.coerce(r)[0].equal?(r)
            """, """
            [Array, 2, Rational, true, 1, true]
            [false, false, true]
            [(-8/1), (-3/4)]
            [(0/1), (-3/4)]
            [true, true, false]
            true
            """ + "\n")
    ];
}
