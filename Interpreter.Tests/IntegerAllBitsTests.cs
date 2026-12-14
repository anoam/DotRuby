using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerAllBitsTests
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
            big = 2 ** 150
            puts [0.allbits?(0), 0.allbits?(1), 42.allbits?(10), 42.allbits?(12), 10.allbits?(42)].inspect
            puts [(edge-1).allbits?(edge), edge.allbits?(edge), (-edge).allbits?(edge), (-edge-1).allbits?(edge)].inspect
            puts [(-2).allbits?(big), big.allbits?(-big), (-big).allbits?(-big), (-big).allbits?(-1)].inspect
            puts [(big+42).allbits?(big+10), (big+42).allbits?(big+12), (-2).allbits?(-4), (-4).allbits?(-2)].inspect
            """, """
            [true, false, true, false, false]
            [false, true, true, false]
            [true, false, true, false]
            [true, false, true, false]
            """ + "\n"),
        ("protocol", """
            class Mask
              def coerce(x); raise "unexpected coerce"; end
              def to_i; raise "unexpected to_i"; end
              def to_int
                begin
                  yield
                rescue LocalJumpError
                  puts :converted
                  2 ** 80
                end
              end
              private :to_int
            end
            mask = Mask.new
            puts (-2).allbits?(mask) { raise "forwarded" }
            class Mask
              def to_int; 1; end
            end
            puts (-2).allbits?(mask)
            puts 6.allbits?(2.99)
            class Float
              def to_int; 3; end
            end
            puts 6.allbits?(2.99)
            class Dynamic
              def respond_to_missing?(name, priv)
                puts [name, priv].inspect
                true
              end
              def method_missing(name); 4; end
            end
            puts 4.allbits?(Dynamic.new)
            """, """
            converted
            true
            false
            true
            false
            [:to_int, true]
            true
            """ + "\n"),
        ("errors", """
            class Missing
              def coerce(x); [x, 1]; end
              def to_i; 1; end
            end
            class Mask
              def to_int; $result; end
            end
            class Silent
              def respond_to?(name, priv)
                puts [name, priv].inspect
                false
              end
              def to_int; raise "declined"; end
            end
            def attempt(arg)
              puts 7.allbits?(arg)
            rescue StandardError => e
              puts e.class, e.message
            end
            [nil, false, true, "7", :seven, Missing.new, Silent.new, Float::NAN].each { |x| attempt(x) }
            [nil, "7", 7.0].each do |result|
              $result = result
              attempt(Mask.new)
            end
            class Mask
              def to_int; raise "mask failure"; end
            end
            attempt(Mask.new)
            """, """
            TypeError
            no implicit conversion of nil into Integer
            TypeError
            no implicit conversion of false into Integer
            TypeError
            no implicit conversion of true into Integer
            TypeError
            no implicit conversion of String into Integer
            TypeError
            no implicit conversion of Symbol into Integer
            TypeError
            no implicit conversion of Missing into Integer
            [:to_int, true]
            TypeError
            no implicit conversion of Silent into Integer
            FloatDomainError
            NaN
            TypeError
            can't convert Mask to Integer (Mask#to_int gives NilClass)
            TypeError
            can't convert Mask to Integer (Mask#to_int gives String)
            TypeError
            can't convert Mask to Integer (Mask#to_int gives Float)
            RuntimeError
            mask failure
            """ + "\n"),
        ("dispatch", """
            big = 2 ** 125
            class Integer
              def to_int; raise "converted Integer"; end
              def &(x); raise "sent &"; end
              def ==(x); raise "sent =="; end
              def zero?; raise "sent zero?"; end
            end
            def check(n, mask); n.allbits?(mask); end
            puts check(6, 2), check(6, 3), check(big, big), check(big, 1)
            class Integer
              def allbits?(mask); :replaced; end
            end
            puts check(6, 2)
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
            class TypeError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("type")
              end
            end
            class WrongArity
              def to_int(x); 2; end
            end
            def check(*args)
              6.allbits?(*args) { :callee }
            rescue StandardError => e
              puts e.message
            end
            check { :outer }
            check(1,2) { :outer }
            check(WrongArity.new) { :outer }
            check(nil) { :outer }
            puts 6.allbits?(2, **{}) { raise "unused" }
            """, """
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 2, expected 1)
            ASCII-8BIT
            callee
            bound
            wrong number of arguments (given 0, expected 1)
            ASCII-8BIT
            callee
            bound
            no implicit conversion of nil into Integer
            ASCII-8BIT
            callee
            type
            true
            """ + "\n")
    ];
}
