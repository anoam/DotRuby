using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringTryConvertTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits,
            name == "subclass" ? StringSubclassFixture.SetUpBinaryText : null);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("subclass", """
            class Text
              def to_str; raise "converted subclass"; end
            end
            class Wrapper
              def to_str; $text; end
              private :to_str
            end
            puts String.try_convert($text).equal?($text)
            puts String.try_convert(Wrapper.new).equal?($text)
            puts $text.class, $text.bytes.inspect, $text.encoding.name
            """, """
            true
            true
            Text
            [255, 0]
            ASCII-8BIT
            """ + "\n"),
        ("identity", """
            binary = { "\xFF\x00".b => 1 }.keys[0]
            text = "é"
            class String
              def to_str; raise "converted string"; end
            end
            [binary, text].each do |source|
              value = String.try_convert(source) { raise "unused" }
              puts [value.equal?(source), value.bytes, value.encoding.name].inspect
            end
            """, """
            [true, [255, 0], "ASCII-8BIT"]
            [true, [195, 169], "UTF-8"]
            """ + "\n"),
        ("protocol", """
            class Token
              def to_s; raise "wrong protocol"; end
            end
            token = Token.new
            puts [String.try_convert(nil), String.try_convert(14), String.try_convert(token)].inspect
            class Token
              def to_str
                begin
                  yield
                rescue LocalJumpError
                  puts :private
                end
                $answer
              end
              private :to_str
            end
            $answer = "returned"
            puts String.try_convert(token) { raise "forwarded" }.equal?($answer)
            $answer = nil
            puts String.try_convert(token).inspect
            class Token
              def to_str; raise "custom"; end
            end
            begin
              String.try_convert(token)
            rescue RuntimeError => e
              puts e.message
            end
            class << token
              def to_str; "overridden"; end
            end
            puts String.try_convert(token)
            """, """
            [nil, nil, nil]
            private
            true
            private
            nil
            custom
            overridden
            """ + "\n"),
        ("dispatch", """
            puts String.respond_to?("try_convert")
            puts "".respond_to?(:try_convert)
            class Silent
              def respond_to?(name, priv)
                puts [name, priv].inspect
                false
              end
              def to_str; raise "ignored"; end
            end
            class Dynamic
              def respond_to_missing?(name, priv)
                puts [name, priv].inspect
                true
              end
              def method_missing(name); "dynamic"; end
            end
            puts [String.try_convert(Silent.new), String.try_convert(Dynamic.new)].inspect
            def convert(value); String.try_convert(value); end
            puts convert("abc")
            class << String
              def try_convert(value); value + "!"; end
            end
            puts convert("abc")
            """, """
            true
            false
            [:to_str, true]
            [:to_str, true]
            [nil, "dynamic"]
            abc
            abc!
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
              def to_str(x); 9; end
            end
            def convert(*args)
              String.try_convert(*args) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            convert { :outer }
            convert(1, 2) { :outer }
            convert(Required.new) { :outer }
            puts String.try_convert("ok", **{}) { raise "unused" }
            puts String.try_convert(key: 1).inspect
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
            ok
            nil
            """ + "\n"),
        ("mismatch", """
            class Invalid
              def to_str; false; end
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
              String.try_convert(value) { :callee }
            rescue TypeError => error
              puts error.message
            end
            convert(Invalid.new) { :outer }
            class Invalid
              class << self
                def to_s; "Other"; end
              end
              def to_str; 7; end
            end
            convert(Invalid.new)
            """, """
            can't convert Invalid to String (Invalid#to_str gives FalseClass)
            ASCII-8BIT
            callee
            mismatch
            can't convert Other to String (Other#to_str gives Integer)
            ASCII-8BIT
            callee
            mismatch
            """ + "\n")
    ];
}
