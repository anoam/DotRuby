using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerMultiplyTests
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
        ("products", """
            edge = 2 ** 62
            big = 2 ** 80
            root = Integer.sqrt(big)
            huge = 10 ** 400
            class Integer
              def coerce(x); raise "unexpected coerce"; end
              def to_f; raise "unexpected to_f"; end
            end
            class Float
              def coerce(x); raise "unexpected coerce"; end
            end
            puts [-7 * 9, -7 * -9, -edge * -1, (edge-1) * (edge-1), -edge * -edge].inspect
            puts [big * -big, 3 * big, big * 0, 0 * big].inspect
            [big, root].each do |v|
              puts [(1 * v).equal?(v), (v * 1).equal?(v), (v * 1).eql?(v)].inspect
            end
            puts (5.*(-0.5, **{}) { raise "unused" }), (0 * -1.5), (big * 0.25 == 2 ** 78)
            puts ((big + 2 ** 27) * 1.0 == big), (huge * 0.0).nan?, (huge * -0.5).infinite?
            """, """
            [-63, 63, 4611686018427387904, 21267647932558653957237540927630737409, 21267647932558653966460912964485513216]
            [-1461501637330902918203684832716283019655932542976, 3626777458843887524118528, 0, 0]
            [true, false, true]
            [true, false, false]
            -2.5
            -0.0
            true
            true
            true
            -1
            """ + "\n"),
        ("coercion", """
            class Pair
              def coerce(x)
                yield
              rescue LocalJumpError
                [self, x]
              end
              private :coerce
              def *(x)
                yield
              rescue LocalJumpError
                [:product, x]
              end
              private :*
            end
            def product(x, y)
              puts x.*(y) { raise "forwarded" }.inspect
            rescue RuntimeError, SystemStackError => e
              puts e.class, e.message
            end
            pair = Pair.new
            product(2 ** 80, pair)
            class Pair
              def coerce(x); [x, self]; end
            end
            product(3, pair)
            class Pair
              def coerce(x); raise "changed"; end
            end
            product(5, pair)
            class Pair
              def coerce(x); [x, -2]; end
            end
            product(7, pair)
            class Integer
              def *(n); :replaced; end
            end
            product(7, pair)
            """, """
            [:product, 1208925819614629174706176]
            SystemStackError
            stack level too deep
            RuntimeError
            changed
            -14
            :replaced
            """ + "\n"),
        ("errors", """
            class ArgumentError
              def initialize(text)
                puts text.encoding.name, yield
                super(text)
              end
            end
            class TypeError
              def initialize(text)
                puts text.encoding.name, yield
                super(text)
              end
            end
            class Scalar
              def to_int; raise "wrong conversion"; end
              class << self
                def to_s; "scalar"; end
              end
            end
            def product(*args)
              puts 6.*(*args) { :inner }
            rescue StandardError => e
              puts e.class, e.message
            end
            product { :outer }
            product(1, 2) { :outer }
            product(:tag)
            product(Scalar.new)
            class Scalar
              def coerce(n); [n]; end
            end
            product(Scalar.new)
            """, """
            ASCII-8BIT
            inner
            ArgumentError
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            inner
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            inner
            TypeError
            :tag can't be coerced into Integer
            ASCII-8BIT
            inner
            TypeError
            scalar can't be coerced into Integer
            ASCII-8BIT
            inner
            TypeError
            coerce must return [x, y]
            """ + "\n")
    ];
}
