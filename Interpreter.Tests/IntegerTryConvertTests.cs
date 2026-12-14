using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class IntegerTryConvertTests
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
            edge = 2 ** 62
            numbers = [-edge - 1, -edge, 0, edge - 1, edge, 2 ** 200]
            class Integer
              def to_int; raise "converted Integer"; end
            end
            puts numbers.map { |n| Integer.try_convert(n).equal?(n) }.inspect
            puts [Integer.try_convert(3.9), Integer.try_convert(-2.8)].inspect
            [Float::INFINITY, Float::NAN].each do |f|
              begin
                Integer.try_convert(f)
              rescue FloatDomainError => e
                puts e.message
              end
            end
            class Float
              def to_int; 77; end
            end
            puts Integer.try_convert(3.9)
            """, """
            [true, true, true, true, true, true]
            [3, -2]
            Infinity
            NaN
            77
            """ + "\n"),
        ("protocol", """
            class Token
              def to_i; raise "wrong protocol"; end
            end
            token = Token.new
            puts [Integer.try_convert(nil), Integer.try_convert("14"), Integer.try_convert(token)].inspect
            class Token
              def to_int
                begin
                  yield
                rescue LocalJumpError
                  puts :private
                end
                $answer
              end
              private :to_int
            end
            $answer = 2 ** 90
            puts Integer.try_convert(token) { raise "forwarded" }.equal?($answer)
            $answer = nil
            puts Integer.try_convert(token).inspect
            class Token
              def to_int; raise "custom"; end
            end
            begin
              Integer.try_convert(token)
            rescue RuntimeError => e
              puts e.message
            end
            class << token
              def to_int; 21; end
            end
            puts Integer.try_convert(token)
            """, """
            [nil, nil, nil]
            private
            true
            private
            nil
            custom
            21
            """ + "\n"),
        ("dispatch", """
            puts Integer.respond_to?("try_convert")
            puts 1.respond_to?(:try_convert)
            class Silent
              def respond_to?(name, priv)
                puts [name, priv].inspect
                false
              end
              def to_int; raise "ignored"; end
            end
            class Dynamic
              def respond_to_missing?(name, priv)
                puts [name, priv].inspect
                true
              end
              def method_missing(name); 91; end
            end
            puts [Integer.try_convert(Silent.new), Integer.try_convert(Dynamic.new)].inspect
            def convert(value); Integer.try_convert(value); end
            puts convert(3)
            class << Integer
              def try_convert(value); value + 1; end
            end
            puts convert(3)
            """, """
            true
            false
            [:to_int, true]
            [:to_int, true]
            [nil, 91]
            3
            4
            """ + "\n"),
        ("binding", """
            class ArgumentError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :none
                end
                super("bound")
              end
            end
            class Required
              def to_int(x); 9; end
            end
            def convert(*args)
              Integer.try_convert(*args) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            convert { :outer }
            convert(1, 2) { :outer }
            convert(Required.new) { :outer }
            puts Integer.try_convert(8, **{}) { raise "unused" }
            puts Integer.try_convert(key: 1).inspect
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
            8
            nil
            """ + "\n"),
        ("mismatch", """
            class Invalid
              def to_int; false; end
            end
            class TypeError
              def initialize(text)
                puts text, text.encoding.name
                begin
                  puts yield
                rescue LocalJumpError
                  puts :none
                end
                super("mismatch")
              end
            end
            def convert(value)
              Integer.try_convert(value) { :callee }
            rescue TypeError => error
              puts error.message
            end
            convert(Invalid.new) { :outer }
            class Invalid
              class << self
                def to_s; "Other"; end
              end
              def to_int; "7"; end
            end
            convert(Invalid.new)
            """, """
            can't convert Invalid to Integer (Invalid#to_int gives FalseClass)
            ASCII-8BIT
            callee
            mismatch
            can't convert Other to Integer (Other#to_int gives String)
            ASCII-8BIT
            callee
            mismatch
            """ + "\n")
    ];
}
