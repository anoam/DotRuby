using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatHashTests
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NaNHashUsesPayloadBits(bool json)
    {
        const ulong bits = 0x7ff8_0000_0000_0042UL;
        var first = HashOf(bits);
        Assert.Equal(first, HashOf(bits));
        Assert.NotEqual(first, HashOf(bits ^ 1UL));
        Assert.NotEqual(first, HashOf(bits ^ (1UL << 40)));

        System.Numerics.BigInteger HashOf(ulong inputBits)
        {
            var runtime = NumericNativeCases.WithFloatInput(inputBits);
            using var code = runtime.PrepareBytecode("Input.hash", useJson: json);
            return Assert.IsType<RubyInteger>(code.Execute()).Value;
        }
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("Stored Float bits", """
            zero = 0.0
            negative_zero = -zero
            ordinary = 1.5
            ordinary_peer = 3.0 / 2.0
            smallest = 5e-324
            smallest_peer = 0.0.next_float
            infinity = Float::INFINITY
            infinity_peer = 1.0 / 0.0
            negative_infinity = -infinity
            negative_infinity_peer = -1.0 / 0.0
            nan = Float::NAN
            negative_nan = -nan
            nan_peer = -negative_nan
            class Float
              def eql?(other); raise "unexpected eql?"; end
              def to_f; raise "unexpected conversion"; end
              def zero?; raise "unexpected zero?"; end
            end
            puts [zero.hash.class, smallest.hash.class, infinity.hash.class, nan.hash.class].inspect
            puts [zero.hash == negative_zero.hash, ordinary.hash == ordinary_peer.hash,
                  smallest.hash == smallest_peer.hash].inspect
            puts [infinity.hash == infinity_peer.hash, negative_infinity.hash == negative_infinity_peer.hash,
                  infinity.hash == negative_infinity.hash].inspect
            puts [nan.hash == nan.hash, nan.hash == nan_peer.hash, nan.hash == negative_nan.hash].inspect
            """, """
            [Integer, Integer, Integer, Integer]
            [true, true, true]
            [true, true, false]
            [true, true, false]
            """ + "\n"),
        ("Float lookup, prepend and replacement", """
            def read_hash(value)
              value.hash
            end
            class Numeric
              def hash
                :numeric
              end
            end
            first = read_hash(-2.5)
            puts [first.class, first == (-2.5).hash, read_hash(1)].inspect
            module HashObserver
              def hash
                [:outer, super]
              end
            end
            Float.prepend(HashObserver)
            puts read_hash(-2.5) == [:outer, first]
            class Float
              def hash
                [:replacement, super]
              end
            end
            puts [read_hash(-2.5), read_hash(1)].inspect
            """, """
            [Integer, true, :numeric]
            true
            [[:outer, [:replacement, :numeric]], :numeric]
            """ + "\n"),
        ("Native arity and block", """
            value = Float::NAN
            puts value.hash == value.hash(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                begin
                  puts yield
                rescue LocalJumpError
                  puts :no_block
                end
                super("changed")
              end
            end
            def call_hash(value, use_block)
              if use_block
                value.hash(:extra, key: 1) { :callee }
              else
                value.hash(key: 1)
              end
            rescue ArgumentError => error
              puts error.message
            end
            call_hash(value, true) { :caller }
            call_hash(value, false) { :caller }
            """, """
            true
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            callee
            changed
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            no_block
            changed
            """ + "\n")
    ];
}
