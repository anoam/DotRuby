using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerAnyBitsTests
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
            big = 2 ** 179
            puts [0.anybits?(0), (-1).anybits?(0), 42.anybits?(5), 42.anybits?(12)].inspect
            puts [(edge-1).anybits?(edge), edge.anybits?(-edge), (-edge-1).anybits?(edge)].inspect
            puts [(-2).anybits?(big), big.anybits?(-2), (big-1).anybits?(-big), (-big).anybits?(-edge)].inspect
            puts [(big+2).anybits?(big+1), (big+2).anybits?(edge+1), (big+2).anybits?(edge+2)].inspect
            """, """
            [false, false, false, true]
            [false, true, false]
            [true, true, false, true]
            [true, false, true]
            """ + "\n"),
        ("conversion", """
            class Mask
              def to_int
                yield
              rescue LocalJumpError
                puts :converted
                2 ** 95
              end
              private :to_int
            end
            mask = Mask.new
            def check(mask); (-4).anybits?(mask) { raise "forwarded" }; end
            puts check(mask)
            class Mask
              def to_int; 3; end
            end
            puts check(mask)
            puts 8.anybits?(7.99)
            class Float
              def to_int; 9; end
            end
            puts 8.anybits?(7.99)
            """, """
            converted
            true
            false
            false
            true
            """ + "\n"),
        ("errors", """
            class Missing
              def coerce(x); raise "unexpected coerce"; end
              def to_i; raise "unexpected to_i"; end
            end
            class Invalid
              def to_int; $result; end
            end
            def attempt(mask)
              puts 0.anybits?(mask)
            rescue StandardError => e
              puts e.class, e.message
            end
            [nil, "2", :bits, Missing.new, Float::INFINITY].each { |m| attempt(m) }
            [nil, 2.0].each do |result|
              $result = result
              attempt(Invalid.new)
            end
            class Invalid
              def to_int; raise "mask failure"; end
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
            Infinity
            TypeError
            can't convert Invalid to Integer (Invalid#to_int gives NilClass)
            TypeError
            can't convert Invalid to Integer (Invalid#to_int gives Float)
            RuntimeError
            mask failure
            """ + "\n"),
        ("dispatch", """
            big = 2 ** 123
            class Integer
              def to_int; raise "converted Integer"; end
              def &(x); raise "sent &"; end
              def zero?; raise "sent zero?"; end
              def ==(x); raise "sent =="; end
              def allbits?(mask); raise "sent allbits?"; end
            end
            def check(x, mask); x.anybits?(mask); end
            puts check(6, 3), check(6, 1), check(big, big), check(big, 1)
            class Integer
              def anybits?(mask); :replaced; end
            end
            puts check(6, 3)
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
              42.anybits?(*args) { :callee }
            rescue ArgumentError => e
              puts e.message
            end
            check { :outer }
            check(0, 1) { :outer }
            puts 42.anybits?(12, **{}) { raise "unused" }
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
