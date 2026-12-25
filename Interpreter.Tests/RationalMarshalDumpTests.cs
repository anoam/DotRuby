using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class RationalMarshalDumpTests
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
    public void OwnMethodAndShallowInstanceVariableCopy(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        RubyObject Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            return code.Execute();
        }

        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var source = Run("$fraction = Rational(1, 2)");
        var findOwnMethod = typeof(RubyModule).GetMethod("FindOwnMethod", Internal)!;
        var method = findOwnMethod.Invoke(source.Class, ["marshal_dump"]);
        Assert.NotNull(method);
        Assert.Equal(0, (int)method.GetType().GetProperty("Arity", Internal)!.GetValue(method)!);
        Assert.True((bool)method.GetType().GetProperty("IsPrivate")!.GetValue(method)!);

        // A Rational is frozen in Ruby. Seed the optional native instance-variable storage directly.
        var marker = Run("$marker = []");
        var type = typeof(RubyObject);
        var write = type.GetMethod("WriteInstanceVariable", Internal)!;
        var value = write.GetParameters()[1].ParameterType;
        var wrapped = value.GetMethod("op_Implicit", BindingFlags.Public | BindingFlags.Static)!
            .Invoke(null, [marker]);
        write.Invoke(source, ["@marker", wrapped]);

        Run("""
            class Array
              def mark; @marker; end
              def mark=(value); @marker = value; end
            end
            class Rational
              def mark; @marker; end
            end
            first = $fraction.send(:marshal_dump)
            second = $fraction.send(:marshal_dump)
            puts first.mark.equal?($marker), second.mark.equal?($marker)
            first.mark = :changed
            puts first.mark, second.mark.equal?($marker), $fraction.mark.equal?($marker)
            """);
        Assert.Equal("true\ntrue\nchanged\ntrue\ntrue\n", output.ToString());
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("fraction-and-dispatch", """
            value = Rational(24, -36)
            puts value.respond_to?(:marshal_dump), value.respond_to?(:marshal_dump, true)
            begin
              value.marshal_dump
            rescue NoMethodError
              puts :private_call
            end
            begin
              value.public_send(:marshal_dump)
            rescue NoMethodError
              puts :public_send_denied
            end

            wide = 2 ** 100
            with_wide_parts = Rational(wide, wide + 1)
            numerator = with_wide_parts.numerator
            denominator = with_wide_parts.denominator
            class Rational
              def numerator; raise "numerator called"; end
              def denominator; raise "denominator called"; end
            end
            first = value.send(:marshal_dump) { raise "block called" }
            second = value.__send__("marshal_dump", **{})
            first[0] = 77
            first << 66
            puts [first, second, first.equal?(second), second.class].inspect
            parts = with_wide_parts.send(:marshal_dump)
            puts parts[0].equal?(numerator), parts[1].equal?(denominator)

            class Rational
              def implicit_dump; marshal_dump; end
            end
            puts value.implicit_dump.inspect
            module RationalDumpOverride
              def marshal_dump
                super << yield
              end
              private :marshal_dump
            end
            class Rational
              prepend RationalDumpOverride
            end
            puts value.send(:marshal_dump) { :wrapped }.inspect
            """, """
            false
            true
            private_call
            public_send_denied
            [[77, 3, 66], [-2, 3], false, Array]
            true
            true
            [-2, 3]
            [-2, 3, :wrapped]
            """ + "\n"),
        ("arity", """
            target = Rational(0, -7)
            puts target.send(:marshal_dump, **{}).inspect
            class ArgumentError
              def initialize(message)
                puts [message, message.encoding.name].inspect
                puts yield
              rescue LocalJumpError
                puts :no_block
              end
            end
            def calls(target)
              begin
                target.send(:marshal_dump, 1, 2) { :send_block }
              rescue ArgumentError
                puts :positional_rejected
              end
              begin
                target.__send__(:marshal_dump, stamp: true) { :reflective_block }
              rescue ArgumentError
                puts :keyword_rejected
              end
            end
            calls(target) { :caller_block }
            class Rational
              def implicit_bad_dump
                marshal_dump(1) { :implicit_block }
              end
            end
            begin
              target.implicit_bad_dump { :method_block }
            rescue ArgumentError
              puts :implicit_rejected
            end
            """, """
            [0, 1]
            ["wrong number of arguments (given 2, expected 0)", "ASCII-8BIT"]
            send_block
            positional_rejected
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            reflective_block
            keyword_rejected
            ["wrong number of arguments (given 1, expected 0)", "ASCII-8BIT"]
            implicit_block
            implicit_rejected
            """ + "\n"),
    ];
}
