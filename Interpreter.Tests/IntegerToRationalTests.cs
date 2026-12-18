using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerToRationalTests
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
            puts 309.to_r { raise }.inspect
            begin
              287.to_r(2)
            rescue ArgumentError => error
              puts error.class, error.message, error.message.encoding.name
            end
            class ArgumentError
              def initialize(message)
                puts message, yield
                super(message)
              end
            end
            begin
              9102826.to_r(309, [], 71) { :call_block }
            rescue ArgumentError => error
              puts error.class
            end
            """, """
            (309/1)
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            wrong number of arguments (given 3, expected 0)
            call_block
            ArgumentError
            """ + "\n"),
        ("dispatch", """
            def convert(n)
              n.to_r
            end
            module Kernel
              def Rational(x)
                raise
              end
              private :Rational
              class << self
                def Rational(x)
                  raise
                end
              end
            end
            class Integer
              def numerator
                raise
              end
              def denominator
                raise
              end
            end
            puts convert(-7).inspect
            class Integer
              def to_r
                :replaced
              end
            end
            puts convert(-7).inspect
            """, """
            (-7/1)
            :replaced
            """ + "\n"),
        ("exact", """
            wide = 99999 ** 999
            [0, 34, -1, -(2 ** 62), 2 ** 62, Integer.sqrt(2 ** 80), wide, -wide].each do |n|
              r = n.to_r
              puts [r.class, r.frozen?, r.numerator.equal?(n), r.denominator, r.equal?(n.to_r), r == n].inspect
            end
            """, """
            [Rational, true, true, 1, false, true]
            [Rational, true, true, 1, false, true]
            [Rational, true, true, 1, false, true]
            [Rational, true, true, 1, false, true]
            [Rational, true, true, 1, false, true]
            [Rational, true, true, 1, false, true]
            [Rational, true, true, 1, false, true]
            [Rational, true, true, 1, false, true]
            """ + "\n")
    ];
}
