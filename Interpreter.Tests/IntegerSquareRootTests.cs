using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerSquareRootTests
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
        ("roots", """
            puts [0,1,2,8,9,10,24,25,26].map { |n| Integer.sqrt(n) }.inspect
            [2 ** 53, (2 ** 27 - 1) ** 2, 2 ** 62, 2 ** 64, 2 ** 80, 2 ** 116, 2 ** 124, (2 ** 64 - 1) ** 2, 2 ** 128, 2 ** 190].each do |n|
              puts [Integer.sqrt(n - 1), Integer.sqrt(n), Integer.sqrt(n + 1)].inspect
            end
            puts Integer.sqrt(2 ** 124 + 2 ** 99 + 2 ** 72)
            puts [Integer.sqrt(10 ** 400) == 10 ** 200, Integer.sqrt(10 ** 400 - 1) == 10 ** 200 - 1].inspect
            puts Integer.sqrt(2 ** 1024 - 1) == 2 ** 512 - 2 ** 448
            """, """
            [0, 1, 1, 2, 3, 3, 4, 5, 5]
            [94906265, 94906265, 94906265]
            [134217726, 134217727, 134217727]
            [2147483647, 2147483648, 2147483648]
            [4294967295, 4294967296, 4294967296]
            [1099511627775, 1099511627776, 1099511627776]
            [288230376151711743, 288230376151711744, 288230376151711744]
            [4611686018427387903, 18446744073709551615, 4611686018427387904]
            [18446744073709551614, 18446744073709551615, 18446744073709551615]
            [18446744073709551615, 18446744073709551616, 18446744073709551616]
            [39614081257132168796771975167, 79228162514264337589248983040, 39614081257132168796771975168]
            4611686087146864640
            [true, true]
            true
            """ + "\n"),
        ("representation", """
            [2 ** 64 - 1, 2 ** 64, 2 ** 80, 2 ** 124 + 1, 2 ** 128].each do |n|
              x = Integer.sqrt(n)
              y = Integer.sqrt(n)
              z = x + 0
              puts [x.class, x.equal?(y), x.eql?(y), x.equal?(z), x == z, z == x, x.eql?(z), z.eql?(x)].inspect
              puts [x.to_i.equal?(x), x.ord.equal?(x), Integer.try_convert(x).equal?(x)].inspect
            end
            puts Integer.sqrt(Integer.sqrt(2 ** 80)).equal?(2 ** 20)
            """, """
            [Integer, true, true, true, true, true, true, true]
            [true, true, true]
            [Integer, false, true, false, true, true, false, false]
            [true, true, true]
            [Integer, false, true, false, true, true, false, false]
            [true, true, true]
            [Integer, false, true, false, true, true, true, true]
            [true, true, true]
            [Integer, false, true, false, true, true, true, true]
            [true, true, true]
            true
            """ + "\n"),
        ("conversion", """
            class Source
              def to_i; raise "wrong protocol"; end
              def to_int
                begin
                  yield
                rescue LocalJumpError
                  puts :converted
                end
                $value
              end
              private :to_int
            end
            class Masked
              def respond_to?(name, priv)
                puts [name, priv].inspect
                false
              end
              def to_int; raise "masked"; end
            end
            def root(x)
              puts Integer.sqrt(x) { raise "unused" }
            rescue StandardError => e
              puts [e.class, e.message].inspect
            end
            [15.9, -0.5, -1.5, Float::NAN, Float::INFINITY, nil, "4", Masked.new].each { |x| root(x) }
            src = Source.new
            [2 ** 80, -(2 ** 80), nil, 9.0].each do |n|
              $value = n
              root(src)
            end
            class Source
              def to_int; raise "failed"; end
            end
            root(src)
            """, """
            3
            0
            [Math::DomainError, "Numerical argument is out of domain - \"isqrt\""]
            [FloatDomainError, "NaN"]
            [FloatDomainError, "Infinity"]
            [TypeError, "no implicit conversion of nil into Integer"]
            [TypeError, "no implicit conversion of String into Integer"]
            [:to_int, true]
            [TypeError, "no implicit conversion of Masked into Integer"]
            converted
            1099511627776
            converted
            [Math::DomainError, "Numerical argument is out of domain - \"isqrt\""]
            converted
            [TypeError, "can't convert Source to Integer (Source#to_int gives NilClass)"]
            converted
            [TypeError, "can't convert Source to Integer (Source#to_int gives Float)"]
            [RuntimeError, "failed"]
            """ + "\n"),
        ("dispatch", """
            puts [Integer.respond_to?(:sqrt), 4.respond_to?(:sqrt)].inspect
            def root(x); Integer.sqrt(x); end
            n = 2 ** 128
            class Integer
              def to_int; raise "sent to_int"; end
              def negative?; raise "sent negative?"; end
              def /(x); raise "sent /"; end
              def +(x); raise "sent +"; end
            end
            puts root(99), root(n)
            class << Integer
              def sqrt(x); :replaced; end
            end
            puts root(99)
            """, """
            [true, false]
            9
            18446744073709551616
            replaced
            """ + "\n"),
        ("binding", """
            module Report
              def initialize(text)
                puts [self.class, text, text.encoding.name, (begin; yield; rescue LocalJumpError; :none; end)].inspect
                super
              end
            end
            Math::DomainError.prepend(Report)
            TypeError.prepend(Report)
            ArgumentError.prepend(Report)
            class Required
              def to_int(x); 9; end
            end
            def check(*args)
              Integer.sqrt(*args) { :callee }
            rescue StandardError
              nil
            end
            check { :outer }
            check(Required.new, 2) { :outer }
            check(Required.new) { :outer }
            check(nil) { :outer }
            check(-1) { :outer }
            puts Integer.sqrt(16, **{}) { raise "unused" }
            """, """
            [ArgumentError, "wrong number of arguments (given 0, expected 1)", "ASCII-8BIT", :callee]
            [ArgumentError, "wrong number of arguments (given 2, expected 1)", "ASCII-8BIT", :callee]
            [ArgumentError, "wrong number of arguments (given 0, expected 1)", "ASCII-8BIT", :callee]
            [TypeError, "no implicit conversion of nil into Integer", "ASCII-8BIT", :callee]
            [Math::DomainError, "Numerical argument is out of domain - \"isqrt\"", "ASCII-8BIT", :callee]
            4
            """ + "\n"),
        ("keys", """
            x = Integer.sqrt(2 ** 80)
            y = Integer.sqrt(2 ** 80)
            n = 2 ** 40
            h = {x => :root}
            puts [h[n], h[y], {n => :number}[x]].inspect
            h[n] = :number
            h[y] = :updated
            puts [h.size, h[x], h[n], h.keys[0].equal?(x), h.assoc(n)[0].equal?(x)].inspect
            8.times { |i| h[i] = i }
            puts [h.size, h.assoc(n)[1], h.assoc(y)[1], h.assoc(y)[0].equal?(y)].inspect
            h.rehash
            puts [h.delete(n), h.assoc(n)[0].equal?(x), h[x], h[n]].inspect
            h.compare_by_identity
            puts [h[x], h[y], h[n]].inspect
            """, """
            [nil, :root, nil]
            [2, :updated, :number, true, true]
            [10, :number, :updated, true]
            [:number, true, :updated, nil]
            [:updated, nil, nil]
            """ + "\n"),
        ("divisors", """
            x = Integer.sqrt(2 ** 80)
            n = 2 ** 40
            [0, 1, n, -n, n+n, -n-n, n+1, Integer.sqrt(2 ** 80)].each do |y|
              pair = x.gcdlcm(y)
              puts [x.gcd(y).equal?(x), pair[0].equal?(x), y.gcd(x).equal?(x), x.lcm(y).equal?(x), pair[1].equal?(x), y.lcm(x).equal?(x)].inspect
            end
            """, """
            [true, true, true, false, false, false]
            [false, false, false, true, true, true]
            [true, true, false, false, false, true]
            [true, true, false, false, false, false]
            [true, true, false, false, false, false]
            [true, true, false, false, false, false]
            [false, false, false, false, false, false]
            [false, false, false, false, false, true]
            """ + "\n")
    ];
}
