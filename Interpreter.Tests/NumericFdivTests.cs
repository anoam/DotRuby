using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericFdivTests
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
            class Measure < Numeric
              def to_f
                yield
              rescue LocalJumpError
                puts :converted
                2.5
              end
              private :to_f
              def /(d); raise "receiver division"; end
            end
            m = Measure.new
            puts m.fdiv(2) { raise } == 1.25, m.fdiv(-0.0).infinite?
            class Float
              def fdiv(d); raise "unexpected fdiv"; end
              def /(d)
                yield
              rescue LocalJumpError
                raise "division" if d == :fail
                [self, d]
              end
              private :/
            end
            puts m.fdiv(:ok) { raise }.inspect
            begin
              m.fdiv(:fail)
            rescue => e
              puts e.class, e.message
            end
            """, """
            converted
            converted
            true
            -1
            converted
            [2.5, :ok]
            converted
            RuntimeError
            division
            """ + "\n"),
        ("errors", """
            class Absent < Numeric; end
            class Wrong < Numeric
              def to_f; 3; end
            end
            class Broken < Numeric
              def to_f; raise "conversion"; end
            end
            [Absent.new, Wrong.new, Broken.new].each do |x|
              begin
                x.fdiv(nil)
              rescue => e
                puts e.class, e.message, e.message.encoding.name
              end
            end
            begin
              Broken.new.fdiv
            rescue => e
              puts e.class, e.message
            end
            begin
              Broken.new.fdiv(1, 2)
            rescue => e
              puts e.class, e.message
            end
            """, """
            TypeError
            can't convert Absent into Float
            ASCII-8BIT
            TypeError
            can't convert Wrong to Float (Wrong#to_f gives Integer)
            ASCII-8BIT
            RuntimeError
            conversion
            UTF-8
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("lookup", """
            class Unit < Numeric
              def to_f; 3.0; end
            end
            class Divisor
              def coerce(x)
                puts x
                [self, :coerced]
              end
              def /(other); other; end
              private :coerce
              private :/
            end
            x = Unit.new
            puts x.fdiv(Divisor.new)
            class Unit
              def respond_to?(name, all)
                puts name, all
                false
              end
            end
            begin
              x.fdiv(2)
            rescue => e
              puts e.class, e.message
            end
            class Numeric
              def fdiv(d); :replaced; end
            end
            puts x.fdiv(2), 3.fdiv(2), 3.0.fdiv(2), Rational(3).fdiv(2)
            """, """
            3.0
            coerced
            to_f
            true
            TypeError
            can't convert Unit into Float
            replaced
            1.5
            1.5
            1.5
            """ + "\n"),
        ("reentry", """
            class Size < Numeric
              def to_f; 4.0; end
              def again
                return :done if @seen
                @seen = true
                fdiv(self)
              end
            end
            class Float
              def /(d); d.again; end
            end
            x = Size.new
            puts x.fdiv(x)
            """, """
            done
            """ + "\n"),
        ("specialized", """
            class Rational
              def to_f; raise "unexpected conversion"; end
              def fdiv(d); super(d); end
            end
            puts Rational(1, 2).fdiv(4) == 0.125
            n = 2 ** 1300
            puts Rational(n + 1, n).fdiv(1).nan?
            class Float
              def /(d); self; end
            end
            class Exact < Numeric
              def initialize(value); @value = value; end
              def to_f; @value; end
            end
            f = Float::MAX
            puts Exact.new(f).fdiv(2).equal?(f)
            """, """
            true
            true
            true
            """ + "\n")
    ];
}
