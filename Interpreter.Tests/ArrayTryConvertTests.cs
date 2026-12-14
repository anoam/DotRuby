using System.Collections;
using System.Reflection;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayTryConvertTests
{
    public static IEnumerable<object[]> NativeCases() => NumericNativeCases.Expand(Fixtures);

    [Theory]
    [MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize,
        bool optimizeExits)
    {
        var output = NumericNativeCases.Run(source, json, optimize, optimizeExits,
            name == "subclass" ? SetUpSubclass : null);
        Assert.True(expected == output, $"Unexpected output for {name}:\n{output}");
    }

    // Class#new cannot allocate Array subclasses yet. Supply Sequence.new([1]) through the host.
    private static void SetUpSubclass(RubyInterpreter runtime)
    {
        var subclass = runtime.Execute("class Sequence < Array; end; Sequence");
        var seed = runtime.Execute("$items = [1]");
        const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;
        var type = seed.GetType();
        var buffer = type.GetField("buffer", Internal)!.GetValue(seed)!;
        var items = type.GetConstructors(Internal | BindingFlags.Public).Single().Invoke([subclass, buffer]);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Internal)!.GetValue(runtime)!;
        var wrap = globals["$items"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        globals["$items"] = wrap.Invoke(null, [items]);
    }

    private static readonly (string Name, string Source, string Expected)[] Fixtures =
    [
        ("subclass", """
            class Sequence
              def to_ary; raise "converted subclass"; end
            end
            class Wrapper
              def to_ary; $items; end
              private :to_ary
            end
            puts Array.try_convert($items).equal?($items)
            puts Array.try_convert(Wrapper.new).equal?($items)
            puts $items.class, $items.inspect
            """, """
            true
            true
            Sequence
            [1]
            """ + "\n"),
        ("identity", """
            class Array
              def to_ary; raise "converted array"; end
            end
            a = [1, nil, false]
            a << a
            result = Array.try_convert(a) { raise "unused" }
            puts result.equal?(a), result[3].equal?(a)
            result[0] = 9
            puts a[0]
            """, """
            true
            true
            9
            """ + "\n"),
        ("protocol", """
            class Token
              def to_a; raise "wrong protocol"; end
            end
            token = Token.new
            puts [Array.try_convert(nil), Array.try_convert(14), Array.try_convert(token)].inspect
            class Token
              def to_ary
                begin
                  yield
                rescue LocalJumpError
                  puts :private
                end
                $answer
              end
              private :to_ary
            end
            $answer = [1, 2]
            puts Array.try_convert(token) { raise "forwarded" }.equal?($answer)
            $answer = nil
            puts Array.try_convert(token).inspect
            class Token
              def to_ary; raise "custom"; end
            end
            begin
              Array.try_convert(token)
            rescue RuntimeError => e
              puts e.message
            end
            class << token
              def to_ary; [:overridden]; end
            end
            puts Array.try_convert(token)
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
            puts Array.respond_to?("try_convert")
            puts [].respond_to?(:try_convert)
            class Silent
              def respond_to?(name, priv)
                puts [name, priv].inspect
                false
              end
              def to_ary; raise "ignored"; end
            end
            class Dynamic
              def respond_to_missing?(name, priv)
                puts [name, priv].inspect
                true
              end
              def method_missing(name); [:dynamic]; end
            end
            puts [Array.try_convert(Silent.new), Array.try_convert(Dynamic.new)].inspect
            def convert(value); Array.try_convert(value); end
            puts convert([1]).inspect
            class << Array
              def try_convert(value); value + [2]; end
            end
            puts convert([1]).inspect
            """, """
            true
            false
            [:to_ary, true]
            [:to_ary, true]
            [nil, [:dynamic]]
            [1]
            [1, 2]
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
              def to_ary(x); 9; end
            end
            def convert(*args)
              Array.try_convert(*args) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            convert { :outer }
            convert(1, 2) { :outer }
            convert(Required.new) { :outer }
            puts Array.try_convert([42], **{}) { raise "unused" }
            puts Array.try_convert(key: 1).inspect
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
            42
            nil
            """ + "\n"),
        ("mismatch", """
            class Invalid
              def to_ary; false; end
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
              Array.try_convert(value) { :callee }
            rescue TypeError => error
              puts error.message
            end
            convert(Invalid.new) { :outer }
            class Invalid
              class << self
                def to_s; "Other"; end
              end
              def to_ary; 7; end
            end
            convert(Invalid.new)
            """, """
            can't convert Invalid to Array (Invalid#to_ary gives FalseClass)
            ASCII-8BIT
            callee
            mismatch
            can't convert Other to Array (Other#to_ary gives Integer)
            ASCII-8BIT
            callee
            mismatch
            """ + "\n")
    ];
}
