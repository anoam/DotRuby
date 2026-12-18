using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericDivTests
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
            class Pair
              def coerce(x); [7.0, -2]; end
              private :coerce
            end
            puts 7.div(Pair.new), 3.5.div(2), (-3.5).div(2.0), 1.0.div(0.1)
            class Float
              def /(d)
                yield
              rescue LocalJumpError
                puts :division, d
                self
              end
              def floor
                yield
              rescue LocalJumpError
                :rounded
              end
              private :/
              private :floor
            end
            puts 3.5.div(2) { raise "forwarded" }, 7.div(Pair.new)
            class Numeric
              def div(d); :replacement; end
            end
            puts 7.div(Pair.new), 7.div(-2)
            """, """
            -4
            1
            -2
            10
            division
            2
            division
            -2
            rounded
            rounded
            replacement
            -4
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            class ZeroDivisionError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            def check(*args)
              puts 3.5.div(*args) { :inner }
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check
            check(4, 5)
            check(-0.0)
            check(0)
            check(Float::NAN)
            class Zero
              def ==(v); puts :compare, v; :yes; end
              private :==
              def coerce(x); raise "unexpected coerce"; end
            end
            check(Zero.new)
            class Float
              def /(first, second); raise "unexpected call"; end
            end
            check(2)
            """, """
            inner
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            inner
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            inner
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            inner
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            FloatDomainError
            NaN
            ASCII-8BIT
            compare
            0
            inner
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            inner
            ArgumentError
            wrong number of arguments (given 1, expected 2)
            ASCII-8BIT
            """ + "\n"),
        ("quotient", """
            class Quotient < Numeric
              def to_f; -2.25; end
              private :to_f
            end
            class Dividend < Numeric
              def /(d)
                raise "division" if @fail
                @fail = true
                Quotient.new
              end
              private :/
            end
            x = Dividend.new
            puts x.div(3)
            begin
              x.div(3)
            rescue RuntimeError => e
              puts e.message
            end
            class Quotient
              def floor; raise "floor"; end
              private :floor
            end
            begin
              Dividend.new.div(3)
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            -3
            division
            floor
            """ + "\n"),
        ("recursion", """
            class Dividend < Numeric
              def /(d)
                return 7 if @called
                @called = true
                div(d)
              end
              private :/
              def to_s; "dividend"; end
            end
            x = Dividend.new
            begin
              puts x.div(3)
            rescue NameError => e
              puts e.class, e.message, e.message.encoding.name
            end
            puts x.div(3)
            class Again < Numeric
              def /(d)
                return 9 if @called
                @called = true
                self
              end
              def floor; div(4); end
              private :floor
            end
            puts Again.new.div(4)
            """, """
            NameError
            dividend/3
            ASCII-8BIT
            7
            9
            """ + "\n")
    ];
}
