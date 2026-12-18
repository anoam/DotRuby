using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NilRationalConversionsTests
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
              nil.to_r(nil) { :to_r }
            rescue ArgumentError => e
              puts e.class
            end
            begin
              nil.rationalize(1, 2) { :rationalize }
            rescue ArgumentError => e
              puts e.class
            end
            """, """
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            to_r
            ArgumentError
            wrong number of arguments (given 2, expected 0..1)
            ASCII-8BIT
            rationalize
            ArgumentError
            """ + "\n"),
        ("dispatch", """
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
              def to_r
                raise
              end
            end
            def conversions(x)
              puts [x.to_r, x.rationalize(:ignored)].inspect
            end
            conversions(nil)
            class NilClass
              def to_r
                :changed
              end
            end
            conversions(nil)
            class NilClass
              def rationalize(eps)
                eps
              end
            end
            conversions(nil)
            """, """
            [(0/1), (0/1)]
            [:changed, (0/1)]
            [:changed, :ignored]
            """ + "\n"),
        ("zero", """
            class Tolerance
              def abs
                raise
              end
              def to_r
                raise
              end
            end
            a = nil.to_r { raise }
            b = nil.rationalize
            c = nil.rationalize(Tolerance.new) { raise }
            [a, b, c].each do |r|
              puts [r.class, r.numerator, r.denominator, r.frozen?].inspect
            end
            puts [a.equal?(nil.to_r), a.equal?(b), b.equal?(c)].inspect
            begin
              Rational(nil)
            rescue TypeError => e
              puts e.message
            end
            """, """
            [Rational, 0, 1, true]
            [Rational, 0, 1, true]
            [Rational, 0, 1, true]
            [false, false, false]
            can't convert nil into Rational
            """ + "\n")
    ];
}
