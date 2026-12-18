using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class NilNumericConversionsTests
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
                super
              end
            end
            def wrong_arity
              begin
                nil.to_i(1, 2) { :callee }
              rescue ArgumentError => error
                puts error.class
              end
              begin
                nil.to_f(key: 1) { :callee }
              rescue ArgumentError => error
                puts error.class
              end
            end
            wrong_arity { :caller }
            """, """
            wrong number of arguments (given 2, expected 0)
            ASCII-8BIT
            caller
            ArgumentError
            wrong number of arguments (given 1, expected 0)
            ASCII-8BIT
            caller
            ArgumentError
            """ + "\n"),
        ("dispatch", """
            class Integer
              def to_f; raise "integer conversion"; end
            end
            class Float
              def to_i; raise "float conversion"; end
            end
            def read_both
              puts [nil.to_i, nil.to_f].inspect
            end
            read_both
            class NilClass
              def to_f; :float; end
            end
            read_both
            class NilClass
              def to_i; :integer; end
            end
            read_both
            """, """
            [0, 0.0]
            [0, :float]
            [:integer, :float]
            """ + "\n"),
        ("values", """
            puts nil.respond_to?(:to_i), nil.respond_to?(:to_f), nil.respond_to?(:to_int)
            i = nil.to_i { raise "unexpected yield" }
            f = nil.to_f(**{}) { raise "unexpected yield" }
            puts i.class, f.class, [i, f, (1.0 / f).infinite?].inspect
            puts [nil == 0, 0 == nil, nil == 0.0, 0.0 == nil, Integer.try_convert(nil)].inspect
            [0, 0.0].each do |number|
              begin
                puts number.coerce(nil).inspect
              rescue TypeError => error
                puts error.class, error.message
              end
              begin
                puts number + nil
              rescue TypeError => error
                puts error.class, error.message
              end
            end
            class NilClass
              def to_i; :integer; end
            end
            puts [nil.to_i, nil.to_f, nil.to_r].inspect
            """, """
            true
            true
            false
            Integer
            Float
            [0, 0.0, 1]
            [false, false, false, false, nil]
            TypeError
            can't convert nil into Float
            TypeError
            nil can't be coerced into Integer
            TypeError
            can't convert nil into Float
            TypeError
            nil can't be coerced into Float
            [:integer, 0.0, (0/1)]
            """ + "\n")
    ];
}
