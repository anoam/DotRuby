using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatMultiplyTests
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
            unit = 2 ** 53
            large = 2 ** 80
            huge = 10 ** 400
            class Integer
              def to_f; raise "unexpected conversion"; end
              def coerce(x); raise "unexpected coercion"; end
              def *(x); raise "unexpected reverse product"; end
            end
            class Float
              def coerce(x); raise "unexpected coercion"; end
            end
            puts 6712.5.*(0.25, **{}) { raise "unused" }, (-1.25 * -4), (0.25 * 0).class
            puts (1.0 * (unit + 1) == unit), (1.0 * (unit + 3) == unit + 4)
            puts (1.0 * (large + 2 ** 27 + 1) == large + 2 ** 28)
            puts [0.0 * -1, -0.0 * -2.0, -1.0 * 0, Float::MIN * -Float::MIN].inspect
            puts (Float::MIN * 0.5 > 0.0), (Float::MAX * 2).infinite?, (-0.5 * huge).infinite?
            puts (0.0 * huge).nan?, (Float::INFINITY * 0).nan?, (1.0 * Float::NAN).nan?
            """, """
            1678.125
            5.0
            Float
            true
            true
            true
            [-0.0, 0.0, -0.0, -0.0]
            true
            1
            -1
            true
            true
            true
            """ + "\n"),
        ("coercion", """
            class Operand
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
            def product(x)
              puts 1.25.*(x) { raise "forwarded" }.inspect
            rescue RuntimeError => e
              puts e.message
            end
            operand = Operand.new
            product(operand)
            class Operand
              def coerce(x); raise "from coerce"; end
            end
            product(operand)
            class Operand
              def coerce(x); [6, x]; end
            end
            product(operand)
            class Integer
              def *(x); [:replaced, x]; end
            end
            product(operand)
            class Float
              def *(x); :float_override; end
            end
            product(operand)
            """, """
            [:product, 1.25]
            from coerce
            7.5
            [:replaced, 1.25]
            :float_override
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
              def to_f; raise "unexpected conversion"; end
              class << self
                def to_s; "scalar"; end
              end
            end
            def check(*args)
              puts 13.0.*(*args) { :inner }
            rescue StandardError => e
              puts e.class, e.message
            end
            check { :outer }
            check(1, 2)
            check("10")
            check(:tag)
            check(Scalar.new)
            class Scalar
              def coerce(x); nil; end
            end
            check(Scalar.new)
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
            String can't be coerced into Float
            ASCII-8BIT
            inner
            TypeError
            :tag can't be coerced into Float
            ASCII-8BIT
            inner
            TypeError
            scalar can't be coerced into Float
            ASCII-8BIT
            inner
            TypeError
            coerce must return [x, y]
            """ + "\n"),
        ("sizes", """
            class Source
              include Enumerable
              def size; 1.5; end
            end
            class Numeric
              def *(n); raise "inherited past Float"; end
            end
            class Integer
              def div(n); 1.5; end
            end
            def report(obj)
              puts obj.size { :inner }
            rescue ArgumentError => error
              puts error.message
            end
            saved = Source.new.cycle(9223372036854775807)
            range = (2 ** 64...2 ** 65)
            report(saved)
            report(range)
            module Scale
              def *(n); puts n; super(n); end
              private :*
            end
            class Float
              prepend Scale
            end
            report(saved)
            report(range)
            class ArgumentError
              def initialize(text)
                puts text.encoding.name, yield
                super(text)
              end
            end
            module Scale
              def *; :wrong; end
              private :*
            end
            report(saved) { :outer }
            report(range) { :outer }
            """, """
            -1.5
            2.5
            -1
            -1.5
            1
            2.5
            ASCII-8BIT
            inner
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            inner
            wrong number of arguments (given 1, expected 0)
            """ + "\n")
    ];
}
