using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelRationalFractionsTests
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
            r = Rational(2, 5)
            u = Rational(1)
            class Rational
              def to_r; raise "converted"; end
              def ==(arg); raise "compared"; end
              def /(arg)
                yield
              rescue LocalJumpError
                [self, arg]
              end
              private :/
            end
            class Integer
              def to_r
                puts :convert
                Rational(7, 9)
              end
              private :to_r
            end
            puts Rational(r, u).equal?(r)
            puts Kernel.Rational(r, 0) { raise }.inspect
            puts Rational(r, r).inspect
            puts Rational(3, u) { raise }.inspect
            puts Kernel.Rational(1, r).inspect
            class Rational
              def /(arg); raise "failed"; end
            end
            begin
              Rational(r, 2)
            rescue StandardError => e
              puts e.class, e.message
            end
            """, """
            true
            [(2/5), 0]
            [(2/5), (2/5)]
            convert
            [(7/9), (1/1)]
            convert
            [(7/9), (2/5)]
            RuntimeError
            failed
            """ + "\n"),
        ("errors", """
            def failure
              yield
            rescue NoMethodError => e
              puts e.class
            rescue StandardError => e
              puts e.class, e.message
            end
            r = Rational(0)
            failure { Rational() }
            failure { Kernel.Rational(r, r, r) }
            failure { Object.new.Rational(r) }
            failure { Rational(nil, r) }
            failure { Kernel.Rational(r, nil) }
            class ZeroDivisionError
              def initialize(message)
                puts message, message.encoding.name
                yield
              rescue LocalJumpError
                puts :no_block
              end
            end
            failure { Rational(r, 0) { puts :forwarded } }
            failure { Kernel.Rational(1, r) { puts :forwarded } }
            failure { Rational(r, r) { puts :forwarded } }
            """, """
            ArgumentError
            wrong number of arguments (given 0, expected 1..2)
            ArgumentError
            wrong number of arguments (given 3, expected 1..2)
            NoMethodError
            TypeError
            can't convert nil into Rational
            TypeError
            can't convert nil into Rational
            divided by 0
            ASCII-8BIT
            no_block
            ZeroDivisionError
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            no_block
            ZeroDivisionError
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            no_block
            ZeroDivisionError
            ZeroDivisionError
            """ + "\n"),
        ("fallback", """
            r = Rational(3, 7)
            class Integer
              def to_r
                puts self
                raise "bad" if self == 1
                :invalid
              end
              def /(arg); raise "integer division"; end
            end
            class Rational
              def coerce(x)
                puts :coerced
                [Rational(x), self]
              end
            end
            puts Rational(1, r).inspect
            puts Kernel.Rational(5, r).inspect
            class Integer
              def to_r; throw :stop, :convert; end
            end
            puts catch(:stop) { Rational(2, r) }.inspect
            class Rational
              def /(x); throw :stop, :divide; end
            end
            puts catch(:stop) { Rational(2, r) }.inspect
            """, """
            1
            (7/3)
            5
            coerced
            (35/3)
            coerced
            (14/3)
            coerced
            :divide
            """ + "\n"),
        ("values", """
            r = Rational(-3, 5)
            puts [Rational(r).equal?(r), Kernel.Rational(r, 1).equal?(r),
                  Rational(r, Rational(6, 6)) { raise }.equal?(r)].inspect
            puts [Kernel.Rational(r, -2), Rational(4, r), Rational(r, Rational(9, -10)), Rational(0, r)].inspect
            n = 2 ** 100
            x = Rational(n + 5, n)
            q = Kernel.Rational(1, x) { raise }
            puts [q.frozen?, q.numerator.equal?(x.denominator), q.denominator.equal?(x.numerator)].inspect
            puts Rational(x, x).inspect
            """, """
            [true, true, true]
            [(3/10), (-20/3), (2/3), (0/1)]
            [true, true, true]
            (1/1)
            """ + "\n")
    ];
}
