using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerRationalizeTests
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
              def initialize(message)
                puts message, message.encoding.name, yield
                super(message)
              end
            end
            begin
              42.rationalize(0, nil, 1) { :received }
            rescue ArgumentError => e
              puts e.class
            end
            """, """
            wrong number of arguments (given 3, expected 0..1)
            ASCII-8BIT
            received
            ArgumentError
            """ + "\n"),
        ("components", """
            [0, -7, 2**90, -(2**130)].each do |n|
              a = n.rationalize
              b = n.rationalize(nil) { raise }
              puts [a.class, a.numerator.equal?(n), a.denominator, a.frozen?].inspect
              puts [b.numerator.equal?(n), b.denominator, a.equal?(b), a.equal?(n.rationalize)].inspect
            end
            """, """
            [Rational, true, 1, true]
            [true, 1, false, false]
            [Rational, true, 1, true]
            [true, 1, false, false]
            [Rational, true, 1, true]
            [true, 1, false, false]
            [Rational, true, 1, true]
            [true, 1, false, false]
            """ + "\n"),
        ("dispatch", """
            class Tolerance
              def abs
                raise
              end
              def to_r
                raise
              end
            end
            class Integer
              def to_r
                :changed
              end
            end
            def convert(n)
              puts [n.to_r, n.rationalize(Tolerance.new) { raise }].inspect
            end
            convert(-4)
            class Integer
              def rationalize(eps)
                :replaced
              end
            end
            convert(-4)
            puts nil.rationalize(0.1).inspect
            """, """
            [:changed, (-4/1)]
            [:changed, :replaced]
            (0/1)
            """ + "\n")
    ];
}
