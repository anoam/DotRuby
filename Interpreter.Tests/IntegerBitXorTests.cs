using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerBitXorTests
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
        ("bits", """
            edge = 2 ** 62
            big = 2 ** 64 + 18
            class Integer
              def coerce(x); raise "unexpected coerce"; end
            end
            puts [(42 ^ 12), (-12 ^ -13), (-edge ^ (edge-1)), (edge ^ (edge-1)), ((-edge-1) ^ edge)].inspect
            puts [(big ^ big), (-big ^ -big), (big ^ -big), (big ^ -2), (-2 ^ big)].inspect
            puts [(big ^ -(2 ** 130)), (-(2 ** 130) ^ big), (-1 ^ (2 ** 93 - 1))].inspect
            puts (5.^(3, **{}) { raise "unused" })
            def call(n); n ^ 7; end
            puts call(12)
            class Integer
              def ^(x); x + 1; end
            end
            puts call(12), (12 | 7), (12 & 7)
            """, """
            [38, 7, -1, 9223372036854775807, -1]
            [0, 0, -4, -18446744073709551636, -18446744073709551636]
            [-1361129467683753853835051685653363294190, -1361129467683753853835051685653363294190, -9903520314283042199192993792]
            6
            11
            8
            15
            4
            """ + "\n"),
        ("protocol", """
            class Pair
              def coerce(n)
                puts n
                begin
                  yield
                rescue LocalJumpError
                  [self, $marker]
                end
              end
              private :coerce
              def ^(x)
                begin
                  yield
                rescue LocalJumpError
                  x
                end
              end
              private :^
              def |(x); raise "wrong operation"; end
              def &(x); raise "wrong operation"; end
            end
            pair = Pair.new
            $marker = []
            puts (2 ** 100).^(pair) { raise "forwarded" }.equal?($marker)
            $marker = nil
            puts (3 ^ pair).inspect
            class Pair
              def coerce(n); [n, 3]; end
            end
            puts (6 ^ pair)
            """, """
            1267650600228229401496703205376
            true
            3
            nil
            5
            """ + "\n"),
        ("recursion", """
            class Token
              def coerce(n)
                puts n
                [self, 4]
              end
              def to_s; "token"; end
              def ^(x); 7 | self; end
              def |(x); 9 ^ self; end
            end
            v = Token.new
            begin
              puts (5 ^ v)
            rescue NameError => e
              puts e.class, e.message
            end
            class Token
              def |(x); x; end
            end
            puts (5 ^ v)
            """, """
            5
            7
            9
            NameError
            token^4
            5
            7
            4
            """ + "\n"),
        ("errors", """
            class Implicit
              def to_int; raise "wrong conversion"; end
            end
            class Pair
              def coerce(n); $pair; end
            end
            class Masked
              def respond_to?(name, priv)
                puts name, priv
                false
              end
              def ^(x); raise "masked method"; end
            end
            def check(n, x)
              puts (n ^ x)
            rescue TypeError => e
              puts e.message
            end
            check(3, Implicit.new)
            check(2 ** 90, 14.5)
            pair = Pair.new
            [nil, [1], [1,2,3], [Masked.new, 1]].each do |result|
              $pair = result
              check(3, pair)
            end
            class Pair
              def coerce(n); [self, n]; end
              def ^(x); raise "operator error"; end
            end
            begin
              check(3, pair)
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            Implicit can't be coerced into Integer
            14.5 can't be coerced into Integer
            coerce must return [x, y]
            coerce must return [x, y]
            coerce must return [x, y]
            ^
            true
            Pair can't be coerced into Integer
            operator error
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name
                puts yield
                super("bound")
              end
            end
            def attempt(*args)
              7.^(*args) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            attempt { :outer }
            attempt(1,2) { :outer }
            """, """
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            bound
            """ + "\n")
    ];
}
