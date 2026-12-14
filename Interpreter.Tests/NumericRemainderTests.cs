using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericRemainderTests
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
            v = 2 ** 80
            root = Integer.sqrt(v)
            inf = Float::INFINITY
            puts [(-13).remainder(5), 13.remainder(-5), (-13).remainder(-5), (-15).remainder(5)].inspect
            puts [(-v).remainder(7), v.remainder(-7), 7.remainder(-v), (-v).remainder(v)].inspect
            puts [v.remainder(-v-1).equal?(v), v.remainder(-2*v).equal?(v), root.remainder(v).equal?(2**40)].inspect
            puts [(-5).remainder(3.3), 7.remainder(-2.5), 1.0 / (-6).remainder(2.0), v.remainder(-2.5)].inspect
            puts [7.remainder(-inf), 7.remainder(inf), root.remainder(-inf), (2**40).remainder(-inf)].inspect
            puts [(-2.5).remainder(2), 3.remainder(Float::NAN), inf.remainder(2), 7 % -5, 7 / -5].inspect
            """, """
            [-3, 3, -3, 0]
            [-4, 4, 7, 0]
            [false, true, true]
            [-1.7000000000000002, 2.0, -Infinity, 1.0]
            [7, 7.0, 1099511627776.0, 1099511627776]
            [-0.5, NaN, NaN, -3, -2]
            """ + "\n"),
        ("dispatch", """
            class Result
              def ==(zero); puts [:eq, zero].inspect; nil; end
              def -(other); [:minus, other]; end
              private :-
            end
            class Signed < Numeric
              def %(other)
                yield
              rescue LocalJumpError
                puts :percent
                Result.new
              end
              private :%
              def <(zero); puts :lt; false; end
              def >(zero); puts :gt; 0; end
              def remainder(other); super; end
            end
            class Operand
              def coerce(x); [Signed.new, -2]; end
              private :coerce
            end
            puts Signed.new.remainder(-3) { raise "block" }.inspect
            puts 5.remainder(Operand.new).inspect
            v = 2 ** 80
            class Integer
              def %(other); :integer; end
            end
            class Float
              def %(other); :float; end
            end
            puts [5.remainder(3), v.remainder(3), 5.remainder(3.0), v.remainder(3.0)].inspect
            class Float
              def coerce(x); [self, :from_coerce]; end
              def remainder(other); [:rem, other]; end
            end
            puts [5.remainder(3.0), v.remainder(3.0)].inspect
            """, """
            percent
            [:eq, 0]
            lt
            gt
            [:minus, -3]
            percent
            [:eq, 0]
            lt
            gt
            [:minus, -2]
            [2, 1, :integer, :float]
            [:integer, [:rem, :from_coerce]]
            """ + "\n"),
        ("errors", """
            class ZeroDivisionError
              def initialize(text)
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super(text)
              end
            end
            class ArgumentError
              def initialize(text)
                puts yield
                super(text)
              end
            end
            def check
              puts yield
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check { 7.remainder { :empty } }
            check { 7.0.remainder(1,2) { :extra } }
            check { 7.remainder(0) { :integer } }
            check { 7.remainder(-0.0) { :float } }
            check { (2**80).remainder(0.0) { :coerced } }
            check { 7.remainder(nil) }
            class Invalid
              def coerce(x); [x]; end
            end
            check { 7.remainder(Invalid.new) }
            class Integer
              def %(other); remainder(other); end
            end
            check { 7.remainder(3.0) }
            class Integer
              def %(other); raise "callback"; end
            end
            check { 7.remainder(3.0) }
            """, """
            empty
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            extra
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            integer
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            absent
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            absent
            ZeroDivisionError
            divided by 0
            ASCII-8BIT
            TypeError
            nil can't be coerced into Integer
            ASCII-8BIT
            TypeError
            coerce must return [x, y]
            ASCII-8BIT
            NameError
            7%3.0
            ASCII-8BIT
            RuntimeError
            callback
            UTF-8
            """ + "\n")
    ];
}
