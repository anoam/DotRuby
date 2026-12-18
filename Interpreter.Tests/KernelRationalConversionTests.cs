using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class KernelRationalConversionTests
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
            class Query
              def respond_to?(name, all)
                true
              end
            end
            class Missing
              def respond_to_missing?(name)
                false
              end
            end
            class ArgumentError
              def initialize(text)
                yield
                super(text)
              end
            end
            [Query.new, Missing.new].each do |x|
              begin
                Rational(x) { puts :arity }
              rescue StandardError => e
                puts e.class, e.message
              end
            end
            """, """
            arity
            ArgumentError
            wrong number of arguments (given 1, expected 2)
            arity
            ArgumentError
            wrong number of arguments (given 2, expected 1)
            """ + "\n"),
        ("errors", """
            class Bad
              def respond_to?(*args)
                puts args.inspect
                true
              end
              def to_r
                nil
              end
              def to_int
                7
              end
            end
            class Failed
              def to_r
                raise "conversion"
              end
            end
            class Lookup
              def respond_to?(name)
                raise "lookup"
              end
            end
            def check
              puts yield.inspect
            rescue StandardError => e
              puts e.class, e.message, e.message.encoding.name
            end
            check { Rational(Lookup.new, 2, 3) }
            [Bad.new, Failed.new, Lookup.new, :no, false].each do |x|
              check { Rational(x) }
            end
            """, """
            ArgumentError
            wrong number of arguments (given 3, expected 1..2)
            ASCII-8BIT
            [:to_r]
            [:to_r, true]
            TypeError
            can't convert Bad to Rational (Bad#to_r gives NilClass)
            ASCII-8BIT
            RuntimeError
            conversion
            UTF-8
            RuntimeError
            lookup
            UTF-8
            TypeError
            can't convert Symbol into Rational
            ASCII-8BIT
            TypeError
            can't convert false into Rational
            ASCII-8BIT
            """ + "\n"),
        ("fallback", """
            class Hidden
              def to_r
                puts :strict
                Rational(2, 9)
              end
              private :to_r
              def to_int
                throw :stop, :ignored
              end
            end
            class Wrong < Hidden
              def to_int
                "3"
              end
            end
            class Broken < Hidden
              def to_int
                raise "ignored"
              end
              def to_r
                throw :stop, :final
              end
              private :to_r
            end
            [Hidden.new, Wrong.new, Broken.new].each do |x|
              puts catch(:stop) { Kernel.Rational(x) }.inspect
            end
            """, """
            strict
            (2/9)
            strict
            (2/9)
            :final
            """ + "\n"),
        ("preference", """
            class Measure < Numeric
              def to_r
                yield
              rescue LocalJumpError
                $fraction
              end
              def to_int
                raise "unexpected"
              end
            end
            class Count
              def to_r
                raise "unexpected"
              end
              def to_int
                yield
              rescue LocalJumpError
                $large
              end
              private :to_r
              private :to_int
            end
            class Integer
              def to_r
                raise "unexpected"
              end
            end
            $fraction = Rational(-4, 7)
            $large = 2 ** 100
            puts Rational(Measure.new) { raise }.equal?($fraction)
            q = Kernel.Rational(Count.new) { raise }
            puts q.numerator.equal?($large), q.denominator, q.frozen?
            """, """
            true
            true
            1
            true
            """ + "\n")
    ];
}
