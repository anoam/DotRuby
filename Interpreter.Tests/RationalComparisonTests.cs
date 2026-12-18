using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalComparisonTests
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
            x = Rational(wide + 1, wide)
            y = Rational(wide + 2, wide + 1)
            puts [x <=> y, y <=> x, x <=> Rational(2 * wide + 2, 2 * wide)].inspect
            puts [x <=> 1, 1 <=> x, x <=> 1.0, 1.0 <=> x].inspect
            puts [Rational(wide) <=> wide, wide <=> Rational(wide + 1)].inspect
            puts [Rational(-7, 3) <=> -2, Rational(-7, 3) <=> -2.5].inspect
            huge = Rational(2 ** 1300)
            puts [huge <=> Float::INFINITY, Float::INFINITY <=> huge].inspect
            puts [x <=> Float::NAN, Float::NAN <=> x, Rational(-1, 2 ** 1300) <=> 0.0, Rational(0) <=> -0.0].inspect
            """, """
            [1, -1, 0]
            [1, -1, 0, 0]
            [0, -1]
            [-1, 1]
            [0, 1]
            [nil, nil, 0, 0]
            """ + "\n"),
        ("coerce", """
            class Right
              def coerce(x)
                puts x.inspect
                begin
                  yield
                rescue LocalJumpError
                  puts "no block"
                end
                [self, :second]
              end
              private :coerce
              def <=>(other)
                puts other
                begin
                  yield
                rescue LocalJumpError
                  :verdict
                end
              end
              private :<=>
              def ==(other)
                raise "reverse equality"
              end
            end
            r = Rational(3, 4)
            puts r.<=>(Right.new) { raise "block" }.inspect
            puts [r <=> "x", r <=> Object.new, r <=> nil].inspect
            """, """
            (3/4)
            no block
            second
            :verdict
            [nil, nil, nil]
            """ + "\n"),
        ("errors", """
            class Pair
              def initialize(value)
                @value = value
              end
              def coerce(r)
                raise "failure" if @value == :fail
                @value
              end
            end
            r = Rational(3, 4)
            [nil, false, [1], [1, 2, 3], :fail, [Rational(1), r]].each do |value|
              begin
                puts (r <=> Pair.new(value)).inspect
              rescue => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            """, """
            nil
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            RuntimeError
            failure
            UTF-8
            1
            """ + "\n"),
        ("dispatch", """
            x = Rational(3, 4)
            y = Rational(2, 3)
            class Rational
              def numerator
                raise "reader"
              end
              def denominator
                raise "reader"
              end
              def to_f
                raise "float"
              end
              def coerce(other)
                :invalid
              end
            end
            class Integer
              def *(other)
                raise "multiply"
              end
              def <=>(other)
                raise "compare"
              end
            end
            class Float
              def <=>(other)
                raise "compare"
              end
            end
            puts [x <=> y, x <=> 1, x <=> 0.75].inspect
            class Rational
              def <=>(other)
                :replacement
              end
            end
            puts (x <=> y).inspect
            """, """
            [1, -1, 0]
            :replacement
            """ + "\n"),
        ("arity", """
            r = Rational(3, 4)
            puts r.<=>(Rational(1, 3)) { raise "block" }.inspect
            begin
              r.<=>()
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            begin
              r.<=>(1, 2)
            rescue ArgumentError => error
              puts error.message, error.message.encoding.name
            end
            """, """
            1
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            """ + "\n")
    ];
}
