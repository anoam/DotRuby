using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericFractionPartsTests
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
            class Pieces
              def numerator
                yield
              rescue LocalJumpError
                :top
              end
              def denominator
                :bottom
              end
              private :numerator
              private :denominator
            end
            class Portion < Numeric
              def to_r
                yield
              rescue LocalJumpError
                puts :converted
                Pieces.new
              end
              private :to_r
            end
            x = Portion.new
            puts x.numerator { raise "forwarded" }
            puts x.denominator { raise "forwarded" }
            class Portion
              def to_r
                Rational(-6, 8)
              end
            end
            puts x.numerator, x.denominator
            class Rational
              def numerator
                :changed
              end
            end
            puts x.numerator, x.denominator
            """, """
            converted
            top
            converted
            bottom
            -3
            4
            changed
            4
            """ + "\n"),
        ("errors", """
            class Broken < Numeric
              def to_r
                raise "conversion"
              end
            end
            x = Broken.new
            begin
              x.numerator(1)
            rescue => e
              puts e.class, e.message
            end
            begin
              x.denominator(k: 1)
            rescue => e
              puts e.class, e.message
            end
            begin
              x.denominator
            rescue => e
              puts e.class, e.message
            end
            class Broken
              def to_r
                self
              end
              def numerator
                raise "reader"
              end
            end
            class Wrapper < Numeric
              def to_r
                Broken.new
              end
            end
            begin
              Wrapper.new.numerator
            rescue => e
              puts e.class, e.message
            end
            """, """
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            RuntimeError
            conversion
            RuntimeError
            reader
            """ + "\n"),
        ("specialized", """
            class Integer
              def to_r
                raise "unexpected conversion"
              end
            end
            class Rational
              def to_r
                raise "unexpected conversion"
              end
            end
            n = 2 ** 80
            r = Rational(-4, 6)
            puts n.numerator.equal?(n), n.denominator, r.numerator, r.denominator
            class Number < Numeric
              def to_r
                42
              end
            end
            x = Number.new
            puts x.numerator, x.denominator
            """, """
            true
            1
            -2
            3
            42
            1
            """ + "\n")
    ];
}
