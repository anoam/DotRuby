using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class HashTryConvertTests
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
            class Hash
              def to_hash; raise "converted hash"; end
            end
            h = Hash.new { |hash, key| hash[key] = [] }
            original = h.default_proc
            result = Hash.try_convert(h) { raise "unused" }
            puts result.equal?(h), result.default_proc.equal?(original)
            result[:key] << 9
            puts h[:key].inspect
            """, """
            true
            true
            [9]
            """ + "\n"),
        ("subclass", """
            class Table < Hash
              def to_hash; raise "converted subclass"; end
            end
            class Wrapper
              def to_hash; $table; end
              private :to_hash
            end
            fallback = []
            $table = Table.new(fallback).compare_by_identity
            key = "k"
            $table[key] = 17
            puts Hash.try_convert($table).equal?($table)
            result = Hash.try_convert(Wrapper.new)
            puts result.equal?($table), result.class, result.compare_by_identity?
            puts result[key], result["k"].equal?(fallback)
            """, """
            true
            true
            Table
            true
            17
            true
            """ + "\n"),
        ("protocol", """
            class Token
              def to_h; raise "wrong protocol"; end
            end
            token = Token.new
            puts [Hash.try_convert(nil), Hash.try_convert(14), Hash.try_convert(token)].inspect
            class Token
              def to_hash
                begin
                  yield
                rescue LocalJumpError
                  puts :private
                end
                $answer
              end
              private :to_hash
            end
            $answer = {a: 1}
            puts Hash.try_convert(token) { raise "forwarded" }.equal?($answer)
            $answer = nil
            puts Hash.try_convert(token).inspect
            class Token
              def to_hash; raise "custom"; end
            end
            begin
              Hash.try_convert(token)
            rescue RuntimeError => e
              puts e.message
            end
            class << token
              def to_hash; {a: :overridden}; end
            end
            puts Hash.try_convert(token)[:a]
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
            puts Hash.respond_to?("try_convert")
            puts ({}).respond_to?(:try_convert)
            class Silent
              def respond_to?(name, priv)
                puts [name, priv].inspect
                false
              end
              def to_hash; raise "ignored"; end
            end
            class Dynamic
              def respond_to_missing?(name, priv)
                puts [name, priv].inspect
                true
              end
              def method_missing(name); {key: name}; end
            end
            puts Hash.try_convert(Silent.new).inspect
            puts Hash.try_convert(Dynamic.new)[:key]
            def convert(value); Hash.try_convert(value); end
            puts convert({key: 1})[:key]
            class << Hash
              def try_convert(value); {key: value[:key] + 1}; end
            end
            puts convert({key: 1})[:key]
            """, """
            true
            false
            [:to_hash, true]
            nil
            [:to_hash, true]
            to_hash
            1
            2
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
              def to_hash(x); 9; end
            end
            def convert(*args)
              Hash.try_convert(*args) { :callee }
            rescue ArgumentError => error
              puts error.message
            end
            convert { :outer }
            convert(1, 2) { :outer }
            convert(Required.new) { :outer }
            puts Hash.try_convert({key: 42}, **{}) { raise "unused" }[:key]
            puts Hash.try_convert(key: 1)[:key]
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
            1
            """ + "\n"),
        ("mismatch", """
            class Invalid
              def to_hash; false; end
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
              Hash.try_convert(value) { :callee }
            rescue TypeError => error
              puts error.message
            end
            convert(Invalid.new) { :outer }
            class Invalid
              class << self
                def to_s; "Other"; end
              end
              def to_hash; 7; end
            end
            convert(Invalid.new)
            """, """
            can't convert Invalid to Hash (Invalid#to_hash gives FalseClass)
            ASCII-8BIT
            callee
            mismatch
            can't convert Other to Hash (Other#to_hash gives Integer)
            ASCII-8BIT
            callee
            mismatch
            """ + "\n")
    ];
}
