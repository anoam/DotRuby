using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NumericConjugateTests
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
        ("identity", """
            class ConjugateNumber < Numeric
              def real; raise "unexpected real"; end
              def to_f; raise "unexpected conversion"; end
            end
            values = [Numeric.new, ConjugateNumber.new, -20, 2 ** 100, -(2 ** 100), 398.72,
                      -0.0, 0.0, -1.0 / 0.0, 1.0 / 0.0, 0.0 / 0.0]
            puts values.map { |value| value.conjugate.equal?(value) }.inspect
            puts values.map { |value| value.conj.equal?(value) }.inspect
            """, """
            [true, true, true, true, true, true, true, true, true, true, true]
            [true, true, true, true, true, true, true, true, true, true, true]
            """ + "\n"),
        ("lookup", """
            def parts(value)
              [value.conjugate, value.conj]
            end
            module ConjugateWrapper
              def conjugate; [:long, super]; end
              def conj; [:short, super]; end
            end
            Numeric.prepend(ConjugateWrapper)
            puts parts(-2).inspect
            class Numeric
              def conjugate; :first; end
            end
            puts parts(-2).inspect
            class Numeric
              def conj; :second; end
            end
            puts parts(-2).inspect
            class ConjugateNumber < Numeric
              def conj; :own; end
            end
            puts parts(ConjugateNumber.new).inspect
            """, """
            [[:long, -2], [:short, -2]]
            [[:long, :first], [:short, -2]]
            [[:long, :first], [:short, :second]]
            [[:long, :first], :own]
            """ + "\n"),
        ("visibility", """
            class ConjugateNumber < Numeric
              private :conj
              def implicit_conj; conj; end
            end
            value = ConjugateNumber.new
            begin
              value.conj
            rescue NoMethodError
              puts :private_short
            end
            puts [value.implicit_conj.equal?(value), value.conjugate.equal?(value)].inspect
            class Numeric
              private :conjugate
              def implicit_conjugate; conjugate; end
            end
            begin
              42.conjugate
            rescue NoMethodError
              puts :private_long
            end
            puts [42.implicit_conjugate, 42.conj].inspect
            class Numeric
              def conjugate; :replacement; end
            end
            puts [value.conjugate, value.implicit_conj.equal?(value), 42.conj].inspect
            """, """
            private_short
            [true, true]
            private_long
            [42, 42]
            [:replacement, true, 42]
            """ + "\n"),
        ("arguments", """
            value = Numeric.new
            puts value.conjugate(**{}) { raise "unexpected yield" }.equal?(value)
            puts value.conj(**{}) { raise "unexpected yield" }.equal?(value)
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :absent
                end
                super("observed")
              end
            end
            def invalid(value, short)
              if short
                value.conj(1, k: 2) { :callee }
              else
                value.conjugate(k: 2) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            invalid(value, true) { :caller }
            invalid(-1, false) { :caller }
            invalid(0.5, true)
            """, """
            true
            true
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            absent
            observed
            """ + "\n")
    ];
}
