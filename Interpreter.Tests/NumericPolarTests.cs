using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericPolarTests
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
        ("arity", """
            class ArgumentError
              def initialize(text)
                puts text.encoding.name, yield
                super(text)
              end
            end
            class Measure < Numeric
              def abs; puts :abs; :length; end
              def arg(expected); raise "unused"; end
            end
            def check(*args)
              Measure.new.polar(*args) { :inner }
            rescue ArgumentError => error
              puts error.message
            end
            check(42, k: 3) { :outer }
            check { :outer }
            """, """
            ASCII-8BIT
            inner
            wrong number of arguments (given 2, expected 0)
            abs
            ASCII-8BIT
            inner
            wrong number of arguments (given 0, expected 1)
            """ + "\n"),
        ("builtins", """
            class Integer
              def abs; raise "integer abs"; end
              def arg; raise "integer arg"; end
            end
            class Float
              def abs; raise "float abs"; end
              def arg; raise "float arg"; end
            end
            wide = 2 ** 100
            [0, -7, -(2 ** 62), -wide, wide, 0.0, -0.0, 0.5, -Float::INFINITY].each do |x|
              puts x.polar.inspect
            end
            pair = wide.polar
            puts pair.class, pair[0].equal?(wide), pair.equal?(wide.polar)
            pair.clear
            puts wide.polar.size
            nan = Float::NAN
            parts = nan.polar
            puts parts[0].nan?, parts[0].equal?(nan), parts[1].equal?(nan)
            module Warning
              class << self
                def warn(*args); end
              end
            end
            module Math
              PI = :new_pi
            end
            puts (-1).polar.inspect, (-0.0).polar.inspect
            """, """
            [0, 0]
            [7, 3.141592653589793]
            [4611686018427387904, 3.141592653589793]
            [1267650600228229401496703205376, 3.141592653589793]
            [1267650600228229401496703205376, 0]
            [0.0, 0]
            [0.0, 3.141592653589793]
            [0.5, 0]
            [Infinity, 3.141592653589793]
            Array
            true
            false
            2
            true
            false
            true
            [1, 3.141592653589793]
            [0.0, :new_pi]
            """ + "\n"),
        ("dispatch", """
            class Sample < Numeric
              def respond_to?(*args); raise "unexpected query"; end
              def abs
                puts :abs
                yield
              rescue LocalJumpError
                self
              end
              def arg
                puts :arg
                yield
              rescue LocalJumpError
                nil
              end
              private :abs
              private :arg
            end
            x = Sample.new
            pair = x.polar(**{}) { raise "forwarded" }
            puts pair[0].equal?(x), pair[1].nil?
            class Sample
              def arg; raise "second failed"; end
            end
            def trace(x)
              x.polar
            rescue RuntimeError => e
              puts e.message
            end
            trace(x)
            class Sample
              def abs; raise "first failed"; end
            end
            trace(x)
            """, """
            abs
            arg
            true
            true
            abs
            second failed
            first failed
            """ + "\n")
    ];
}
