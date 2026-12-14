using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerCeilDivTests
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
        ("quotients", """
            d = 10**99 - 1
            v = 2**80
            s = Integer.sqrt(v)
            puts [0.ceildiv(3), 4.ceildiv(3), 3.ceildiv(3), 4.ceildiv(-3), (-4).ceildiv(3), (-4).ceildiv(-3)].inspect
            puts [(10*d-1).ceildiv(d), (10*d).ceildiv(d), (10*d+1).ceildiv(d), (-(2**62)).ceildiv(-1)].inspect
            puts [1.ceildiv(0.1), 3.ceildiv(1.2), 13.ceildiv(-2.5), 13.ceildiv(2.5), 7.ceildiv(Float::INFINITY)].inspect
            puts [v.ceildiv(-0.5), s.ceildiv(2.5), (2**40).ceildiv(2.5), s.ceildiv(1.0e30)].inspect
            puts 7.ceildiv(3, **{}) { raise "forwarded" }
            class Integer
              def ceildiv(x); [:replaced, self, x, yield]; end
            end
            puts 7.ceildiv(5) { :given }.inspect
            """, """
            [0, 2, 1, -1, -1, 2]
            [10, 10, 11, 4611686018427387904]
            [10, 3, -5, 6, 0]
            [-2417851639229258349412352, 439804651110, 439804651111, 0]
            3
            [:replaced, 7, 5, :given]
            """ + "\n"),
        ("blocks", """
            module Origin
              def initialize(text)
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super(text)
              end
            end
            [ArgumentError, ZeroDivisionError, FloatDomainError, TypeError].each { |k| k.prepend Origin }
            def check(x, *args)
              puts x.ceildiv(*args) { :inner }
            rescue StandardError => e
              puts [e.class, e.message, e.message.encoding.name].inspect
            end
            check(5) { :outer }
            check(5, 1, 2) { :outer }
            check(5, 0) { :outer }
            check(2**80, -0.0)
            check(5, :bad)
            check(5, Float::NAN)
            check(2**1100, 1.0)
            class Integer
              def div; raise "wrong arity"; end
              private :div
            end
            check(5, 2) { :outer }
            class Integer
              def -; raise "wrong arity"; end
            end
            check(5, 2) { :outer }
            """, """
            outer
            [ArgumentError, "wrong number of arguments (given 0, expected 1)", "ASCII-8BIT"]
            outer
            [ArgumentError, "wrong number of arguments (given 2, expected 1)", "ASCII-8BIT"]
            absent
            [ZeroDivisionError, "divided by 0", "ASCII-8BIT"]
            absent
            [ZeroDivisionError, "divided by 0", "ASCII-8BIT"]
            absent
            [TypeError, ":bad can't be coerced into Integer", "ASCII-8BIT"]
            absent
            [FloatDomainError, "NaN", "ASCII-8BIT"]
            absent
            [FloatDomainError, "-Infinity", "ASCII-8BIT"]
            inner
            [ArgumentError, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            inner
            [ArgumentError, "wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            """ + "\n"),
        ("dispatch", """
            class Answer
              def -@
                yield
              rescue LocalJumpError
                :done
              end
            end
            class Integer
              def -(x)
                puts [:minus, self, x].inspect
                19
              end
              def div(x)
                puts [:div, self, x].inspect
                Answer.new
              end
              private :div
            end
            def trace
              puts 42.ceildiv(5) { raise "forwarded" }
            rescue NoMethodError => e
              puts e.message, e.message.encoding.name
            end
            trace
            class Answer
              private :-@
            end
            trace
            class Answer
              def method_missing(name, *args)
                puts [name, args].inspect
                :recovered
              end
            end
            class Integer
              private :-
            end
            trace
            class Integer
              def method_missing(name, x)
                puts [name, self, x].inspect
                :substitute
              end
            end
            trace
            """, """
            [:minus, 0, 5]
            [:div, 42, 19]
            done
            [:minus, 0, 5]
            [:div, 42, 19]
            private method `-@' called for an instance of Answer
            US-ASCII
            private method `-' called for an instance of Integer
            US-ASCII
            [:-, 0, 5]
            [:div, 42, :substitute]
            [:-@, []]
            recovered
            """ + "\n")
    ];
}
