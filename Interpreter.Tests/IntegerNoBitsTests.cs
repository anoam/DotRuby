using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerNoBitsTests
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
            big = 2 ** 173
            puts [0.nobits?(-1), (-1).nobits?(0), 42.nobits?(5), 42.nobits?(12)].inspect
            puts [(edge-1).nobits?(-edge), edge.nobits?(-edge), (-edge-1).nobits?(edge)].inspect
            puts [(-2).nobits?(big), big.nobits?(-2), (big-1).nobits?(-big), (-big).nobits?(-edge)].inspect
            puts [(big+2).nobits?(big+1), (big+2).nobits?(edge+1), (big+2).nobits?(edge+2)].inspect
            """, """
            [true, true, true, false]
            [true, false, true]
            [false, false, true, false]
            [false, true, false]
            """ + "\n"),
        ("conversion", """
            class Mask
              def to_int
                yield
              rescue LocalJumpError
                puts :converted
                2 ** 100
              end
              private :to_int
            end
            def check(mask); (-8).nobits?(mask) { raise "forwarded" }; end
            mask = Mask.new
            puts check(mask)
            class Mask
              def to_int; 7; end
            end
            puts check(mask)
            puts check(7.99)
            class Float
              def to_int; 8; end
            end
            puts check(7.99)
            """, """
            converted
            false
            true
            true
            false
            """ + "\n"),
        ("errors", """
            class Missing
              def to_i; raise "sent to_i"; end
              def coerce(x); raise "sent coerce"; end
            end
            class Invalid
              def to_int; nil; end
            end
            def attempt(mask)
              puts 0.nobits?(mask)
            rescue StandardError => e
              puts e.class, e.message
            end
            [nil, "2", :bits, Missing.new, Float::NAN, Invalid.new].each { |m| attempt(m) }
            class Invalid
              def to_int; 0.0; end
            end
            attempt(Invalid.new)
            class Invalid
              def to_int; raise "conversion failed"; end
            end
            attempt(Invalid.new)
            """, """
            TypeError
            no implicit conversion of nil into Integer
            TypeError
            no implicit conversion of String into Integer
            TypeError
            no implicit conversion of Symbol into Integer
            TypeError
            no implicit conversion of Missing into Integer
            FloatDomainError
            NaN
            TypeError
            can't convert Invalid to Integer (Invalid#to_int gives NilClass)
            TypeError
            can't convert Invalid to Integer (Invalid#to_int gives Float)
            RuntimeError
            conversion failed
            """ + "\n"),
        ("dispatch", """
            big = 2 ** 136
            class Integer
              def to_int; raise "sent to_int"; end
              def &(x); raise "sent &"; end
              def ==(x); raise "sent =="; end
              def zero?; raise "sent zero?"; end
              def allbits?(mask); raise "sent allbits?"; end
              def anybits?(mask); raise "sent anybits?"; end
            end
            def check(n, mask); n.nobits?(mask); end
            puts check(4, 3), check(4, 5), check(big, 3), check(big, big)
            class Integer
              def nobits?(mask); :replaced; end
            end
            puts check(4, 3)
            """, """
            true
            false
            true
            false
            replaced
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("bound")
              end
            end
            def check(*args)
              42.nobits?(*args) { :callee }
            rescue ArgumentError => e
              puts e.message
            end
            check { :outer }
            check(0, 1) { :outer }
            puts 42.nobits?(5, **{}) { raise "unused" }
            """, """
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            bound
            true
            """ + "\n")
    ];
}
