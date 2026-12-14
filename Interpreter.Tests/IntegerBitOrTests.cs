using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerBitOrTests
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
            big = 2 ** 130
            class Integer
              def coerce(x); raise "unexpected coerce"; end
            end
            puts [(42 | 12), (-12 | -13), (-edge | (edge-1)), (edge | 1), ((edge-1) | edge)].inspect
            puts [(big | -2), (-2 | big), (-big | (big-1)), ((-edge-1) | edge), ((big+2) | (edge+4))].inspect
            puts (4.|(1, **{}) { raise "unused" })
            def call(n); n | 7; end
            puts call(8)
            class Integer
              def |(x); x + 1; end
            end
            puts call(8), (6 & 3)
            """, """
            [46, -9, -1, 4611686018427387905, 9223372036854775807]
            [-2, -2, -1, -1, 1361129467683753853858110115745500233734]
            5
            15
            8
            2
            """ + "\n"),
        ("protocol", """
            class Pair
              def coerce(n)
                puts n
                begin
                  yield
                rescue LocalJumpError
                  [self, $value]
                end
              end
              private :coerce
              def |(x)
                begin
                  yield
                rescue LocalJumpError
                  x
                end
              end
              private :|
              def &(x); raise "wrong operation"; end
            end
            pair = Pair.new
            $value = []
            puts (2 ** 100).|(pair) { raise "forwarded" }.equal?($value)
            $value = nil
            puts (7 | pair).inspect
            class Pair
              def coerce(n); [n, 4]; end
            end
            puts (9 | pair)
            class Virtual
              def respond_to_missing?(name, priv)
                puts name, priv
                true
              end
              def method_missing(name, x)
                name == :coerce ? [self, x] : :dynamic
              end
            end
            puts (8 | Virtual.new)
            """, """
            1267650600228229401496703205376
            true
            7
            nil
            13
            coerce
            true
            |
            true
            dynamic
            """ + "\n"),
        ("errors", """
            class Implicit
              def to_int; raise "wrong conversion"; end
            end
            class Pair
              def coerce(x); $pair; end
            end
            class Guarded
              def respond_to?(name, priv)
                puts name, priv
                false
              end
              def |(x); raise "masked method"; end
            end
            def check(value)
              puts (2 ** 80 | value)
            rescue TypeError => e
              puts e.message
            end
            check(Implicit.new)
            check(3.5)
            check(:tag)
            check(nil)
            pair = Pair.new
            [nil, false, [1], [1,2,3], [Object.new, 1], [Guarded.new, 5]].each do |result|
              $pair = result
              check(pair)
            end
            class Pair
              def coerce(x); raise "failure"; end
            end
            begin
              check(pair)
            rescue RuntimeError => e
              puts e.message
            end
            """, """
            Implicit can't be coerced into Integer
            3.5 can't be coerced into Integer
            :tag can't be coerced into Integer
            nil can't be coerced into Integer
            coerce must return [x, y]
            coerce must return [x, y]
            coerce must return [x, y]
            coerce must return [x, y]
            Pair can't be coerced into Integer
            |
            true
            Pair can't be coerced into Integer
            failure
            """ + "\n"),
        ("recursion", """
            class Token
              def coerce(n)
                puts n
                [self, 4]
              end
              def to_s; "token"; end
              def |(x); 7 | self; end
            end
            v = Token.new
            begin
              puts (5 | v)
            rescue NameError => e
              puts e.class, e.message
            end
            class Token
              def |(x); x; end
            end
            puts (5 | v)
            """, """
            5
            7
            NameError
            token|4
            5
            4
            """ + "\n"),
        ("nul", """
            class Tail
              def to_s; raise "unexpected right.to_s"; end
            end
            class Cycle
              def coerce(n); [self, $tail]; end
              def |(x); 5 | self; end
              def to_s; "x\x00y"; end
            end
            $tail = Tail.new
            begin
              3 | Cycle.new
            rescue ArgumentError => error
              puts error.message
            end
            """, """
            string contains null byte
            """ + "\n"),
        ("symbol", """
            class Symbol
              def to_s; raise "unexpected symbol conversion"; end
            end
            class Cycle
              def coerce(n); [self, :leaf]; end
              def |(x); 5 | self; end
              def to_s; "branch"; end
            end
            begin
              3 | Cycle.new
            rescue NameError => error
              puts error.message
            end
            """, """
            branch|leaf
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name
                puts yield
                super("bound")
              end
            end
            class Required
              def coerce; raise "unreachable"; end
            end
            def attempt(*args)
              7.|(*args) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            attempt { :outer }
            attempt(1,2) { :outer }
            attempt(Required.new) { :outer }
            """, """
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            callee
            bound
            """ + "\n")
    ];
}
