using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class FloatToFTests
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
    [InlineData("1.5")]
    [InlineData("-0.0")]
    [InlineData("0.0 / 0.0")]
    public void ReturnsOriginalRubyFloat(string expression)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        var original = Assert.IsType<RubyFloat>(runtime.Execute("$original = " + expression));
        Assert.Same(original, runtime.Execute("$original.to_f"));
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("identity", """
            nan = 0.0 / 0.0
            infinity = 1.0 / 0.0
            tiny = 0.0.next_float
            values = [-500.3, 267.51, 1.1412, 0.0, -0.0, tiny, infinity, -infinity, nan]
            puts values.map { |value| value.to_f.equal?(value) }.inspect
            puts [(1.0 / values[3].to_f).infinite?, (1.0 / values[4].to_f).infinite?, nan.to_f.nan?].inspect
            """, """
            [true, true, true, true, true, true, true, true, true]
            [1, -1, true]
            """ + "\n"),
        ("lookup", """
            def convert(x)
              x.to_f
            end
            class Numeric
              def to_f; :ancestor; end
            end
            class OtherNumber < Numeric; end
            x = 0.0 / 0.0
            puts [convert(OtherNumber.new), convert(x).equal?(x)].inspect
            module Wrapper
              def to_f; [:via_super, super]; end
            end
            Float.prepend(Wrapper)
            wrapped = convert(x)
            puts [wrapped[0], wrapped[1].equal?(x)].inspect
            class Float
              def to_f; :replacement; end
            end
            puts convert(x).inspect
            """, """
            [:ancestor, true]
            [:via_super, true]
            [:via_super, :replacement]
            """ + "\n"),
        ("arity", """
            puts 1.5.to_f(**{}) { raise "unexpected yield" }
            class ArgumentError
              def initialize(message)
                puts message, message.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts "no block"
                end
                super("observed")
              end
            end
            def attempt(mixed)
              if mixed
                1.5.to_f(1, key: 2) { :callee }
              else
                1.5.to_f(key: 1) { :callee }
              end
            rescue ArgumentError => error
              puts error.message
            end
            attempt(true) { :caller }
            attempt(false)
            """, """
            1.5
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            observed
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            no block
            observed
            """ + "\n"),
        ("coerce", """
            class Float
              def to_f; :replacement; end
            end
            class Source
              private def to_f
                puts "source"
                1.25
              end
            end
            class InvalidSource
              def to_f; 7; end
            end
            x = 0.0 / 0.0
            y = 0.0.next_float
            pair = x.coerce(y)
            puts [y.to_f, pair[0].equal?(y), pair[1].equal?(x)].inspect
            puts 2.5.coerce(Source.new).inspect
            begin
              2.5.coerce(InvalidSource.new)
            rescue TypeError => e
              puts e.message
            end
            """, """
            [:replacement, true, true]
            source
            [1.25, 2.5]
            can't convert InvalidSource to Float (InvalidSource#to_f gives Integer)
            """ + "\n")
    ];
}
