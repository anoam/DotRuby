using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerBitReferenceTests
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
            big = 2 ** 100
            n = big + 45
            puts [45[-1], 45[0], 45[1], 45[2], 45[big], (-1)[big], (-1)[-big]].inspect
            puts [n[100], n[101], (-n)[99], (-n)[100], (-n)[101], (-n)[big], (-n)[-big]].inspect
            puts [45[1,3], 45[-2,5], 45[2,-1], 45[2,0], (-n)[big,5], (-n)[100,-big]].inspect
            puts [n[99..101], 45[1..3], 45[1...3], 45[3..1], 45[-2..1], 45[2..], 45[2...]].inspect
            puts [45[0..0], 45[0...0], 45[-2..-2], (-8)[..2], 8[...3], 7[..-1], 7[...0]].inspect
            puts [(-1)[0,80], (-n)[2,100]].inspect
            """, """
            [0, 1, 0, 1, 0, 1, 0]
            [1, 0, 1, 0, 1, 1, 0]
            [6, 20, 11, 0, 31, -2]
            [2, 6, 2, 5, 4, 11, 11]
            [1, 0, 0, 0, 0, 0, 0]
            [1208925819614629174706175, 950737950171172051122527404020]
            """ + "\n"),
        ("conversion", """
            class Index
              def initialize(mark, n); @mark = mark; @n = n; end
              def to_int; puts @mark; @n; end
              private :to_int
            end
            class Selector
              def respond_to?(name, priv); puts name, priv; true; end
              def begin; 1; end
              def end; 3; end
              def exclude_end?; false; end
              private :begin
              private :end
              private :exclude_end?
            end
            def read(n, *args)
              puts n.[](*args) { raise "forwarded" }
            rescue StandardError => e
              puts e.class, e.message
            end
            big = 2 ** 100
            read(45, Selector.new)
            read(45, Index.new(:offset, -2), Index.new(:length, 5))
            read(45, Index.new(:offset, nil), Index.new(:unused, 2))
            read(-1, Index.new(:small, big))
            read(-big, Index.new(:large, big))
            read(0, 0, big)
            read(9, ..2)
            read(45, 1..Float::INFINITY)
            read(45, nil)
            read(big, nil)
            class Index
              def to_int; raise "replaced"; end
            end
            read(1, Index.new(:changed, 2))
            class Float
              def to_int; 0; end
            end
            read(1, 1.8)
            read(big + 1, 1.8)
            """, """
            begin
            true
            end
            true
            exclude_end?
            true
            6
            offset
            length
            20
            offset
            TypeError
            can't convert Index to Integer (Index#to_int gives NilClass)
            small
            1
            large
            RangeError
            bignum too big to convert into `long'
            RangeError
            shift width too big
            ArgumentError
            The beginless range for Integer#[] results in infinity
            FloatDomainError
            Infinity
            TypeError
            no implicit conversion of nil into Integer
            TypeError
            no implicit conversion from nil to integer
            RuntimeError
            replaced
            1
            0
            """ + "\n"),
        ("dispatch", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name, yield
                super("argument")
              end
            end
            def read(*args)
              puts 45.[](*args) { :callee }
            rescue StandardError => e
              puts e.message
            end
            read { :outer }
            read(1, 2, 3) { :outer }
            read(..2) { :outer }
            class Integer
              def >>(n); raise "unexpected >>"; end
              def <<(n); raise "unexpected <<"; end
              def &(n); raise "unexpected &"; end
              def <=>(n); puts :compare; -1; end
            end
            read(1..3)
            read(2..)
            read(1, 3)
            class Integer
              def [](*args); :replaced; end
            end
            read(1, 3)
            """, """
            wrong number of arguments (given 0, expected 1..2)
            ASCII-8BIT
            callee
            argument
            wrong number of arguments (given 3, expected 1..2)
            ASCII-8BIT
            callee
            argument
            The beginless range for Integer#[] results in infinity
            ASCII-8BIT
            callee
            argument
            compare
            6
            compare
            11
            6
            replaced
            """ + "\n")
    ];
}
