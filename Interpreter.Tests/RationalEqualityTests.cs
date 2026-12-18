using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalEqualityTests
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
        ("values", """
            wide = 2 ** 129
            r = Rational(-wide * 3, -9)
            s = Rational(wide, 3)
            puts [r == s, r.eql?(s), r.equal?(s), r == Rational(wide, 5)].inspect
            x = Rational(wide + 1)
            puts [x == wide, wide == x, x == wide + 1, wide + 1 == x].inspect
            puts [x == wide.to_f, wide.to_f == x, x.eql?(wide.to_f), x.eql?(wide + 1)].inspect
            puts [Rational(1, 3) == 1.0 / 3, r == Float::NAN, Float::NAN == r].inspect
            puts [Rational(0) == -0.0, Rational(-1, 2 ** 1200) == 0.0, Rational(2 ** 1200) == Float::INFINITY].inspect
            """, """
            [true, true, false, false]
            [false, false, true, true]
            [true, true, false, false]
            [true, false, false]
            [true, true, true]
            """ + "\n"),
        ("internals", """
            x = Rational(-4, 2)
            y = Rational(-2)
            class Rational
              def numerator
                raise "reader"
              end
              def denominator
                raise "reader"
              end
              def to_f
                raise "conversion"
              end
              def coerce(x)
                raise "coerce"
              end
            end
            class Integer
              def ==(other)
                raise "integer"
              end
            end
            class Float
              def ==(other)
                raise "float"
              end
            end
            puts [x == y, x == -2, x == -2.0, x.eql?(y), x === -2].inspect
            """, """
            [true, true, true, true, true]
            """ + "\n"),
        ("reverse", """
            class Right
              def coerce(x)
                raise "coerce"
              end
              def ==(x)
                puts x.inspect
                begin
                  yield
                rescue LocalJumpError
                  puts "no block"
                end
                return 0 if x == 1
                return nil if x == 2
                raise "rhs"
              end
              private :==
            end
            other = Right.new
            puts Rational(1).==(other) { raise "block" }
            puts Rational(2) == other
            begin
              puts Rational(3) == other
            rescue RuntimeError => e
              puts e.message
            end
            puts Rational(1).eql?(other), Rational(1) == nil
            """, """
            (1/1)
            no block
            true
            (2/1)
            no block
            false
            (3/1)
            no block
            rhs
            false
            false
            """ + "\n"),
        ("override", """
            x = Rational(1)
            y = Rational(1)
            class Rational
              def ==(other)
                puts "called"
                return nil if other.equal?(self)
                :match
              end
            end
            puts [x == x, x === x, x.eql?(x), x == y, x === y, x.eql?(y)].inspect
            puts [x.eql?(1), x.eql?(1.0), x.eql?(Object.new), x === 42].inspect
            puts [1 == x, 1.0 == x, 1 === x, 1.0 === x].inspect
            """, """
            called
            called
            called
            called
            [nil, true, true, :match, true, true]
            called
            [false, false, false, true]
            called
            called
            called
            called
            [true, true, true, true]
            """ + "\n"),
        ("arity", """
            r = Rational(3, 5)
            puts r.==(Rational(6, 10)) { raise "block" }
            begin
              r.==()
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            begin
              r.==(1, 2)
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            """, """
            true
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            """ + "\n")
    ];
}
