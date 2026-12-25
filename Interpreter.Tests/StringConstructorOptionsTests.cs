using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringConstructorOptionsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReservesStorageWithoutAddingBytesAndUsesNativeAppendEncoding(bool json)
    {
        const string source = """
            text = "é\x00"
            retagged = String.new(text, encoding: "ascii")
            reserved = String.new(text, encoding: Encoding::US_ASCII, capacity: 1)
            large = String.new("abc", capacity: 100_000)
            empty = String.new(capacity: -7)
            puts [retagged.bytes, retagged.encoding.name, retagged.length, retagged.valid_encoding?].inspect
            puts [reserved.bytes, reserved.encoding.name, reserved.length, reserved.valid_encoding?].inspect
            text.setbyte(0, 0)
            reserved << "!"
            large << "."
            puts [text.bytes, reserved.bytes, retagged.bytes, large.bytesize, large, empty.bytes, empty.encoding.name].inspect
            puts [String.new("abc", encoding: "binary", capacity: 2).encoding.name, String.new(encoding: "utf-8").encoding.name].inspect
            """;
        const string expected = """
            [[195, 169, 0], "US-ASCII", 3, false]
            [[195, 169, 0], "UTF-8", 2, true]
            [[0, 169, 0], [195, 169, 0, 33], [195, 169, 0], 4, "abc.", [], "ASCII-8BIT"]
            ["ASCII-8BIT", "UTF-8"]
            """;
        AssertOutput(source, expected, json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExactConstructorWithOptionsBypassesInitializeAndSubclassForwardsItsCall(bool json)
    {
        const string source = """
            class String
              def initialize(*values, encoding: nil, capacity: nil)
                puts [values, encoding, capacity].inspect
                yield self
                72
              end
            end
            class OptionChild < String; end
            text = String.new("raw", encoding: "BINARY") { raise "unexpected yield" }
            puts [text.class, text, text.encoding.name].inspect
            text = OptionChild.new("a", "b", encoding: "UTF-8", capacity: 5) { |s| s << "child" }
            puts [text.class, text, text.encoding.name].inspect
            text = String.new(**{}) { |s| s << "no options" }
            puts text
            """;
        const string expected = """
            [String, "raw", "ASCII-8BIT"]
            [["a", "b"], "UTF-8", 5]
            [OptionChild, "child", "ASCII-8BIT"]
            [[], nil, nil]
            no options
            """;
        AssertOutput(source, expected, json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ChecksAndConvertsOptionsInTheOrderOfEachNativeEntryPoint(bool json)
    {
        const string source = """
            class ConstructorSource
              def to_str
                puts :source
                "é"
              end
              private :to_str
            end
            class ConstructorEncoding
              def to_str
                puts :encoding
                "US-ASCII"
              end
            end
            class ConstructorCapacity
              def to_int
                puts :capacity
                2
              end
              private :to_int
            end
            class NativeChild < String
              def read_options(*values, **options)
                initialize(*values, **options)
              end
            end
            src = ConstructorSource.new
            enc = ConstructorEncoding.new
            cap = ConstructorCapacity.new
            puts String.new(src, capacity: cap, encoding: enc).encoding.name
            child = NativeChild.new(src, capacity: cap, encoding: enc)
            puts [child.class, child.bytes, child.encoding.name, child.valid_encoding?].inspect
            puts child.read_options(child, capacity: -2).equal?(child)
            puts child.bytes.inspect
            child.read_options(capacity: nil, encoding: nil)
            puts child.bytes.inspect
            child.read_options(capacity: 9)
            puts [child.bytes, child.encoding.name].inspect
            [
              -> { String.new(src, capacity: cap, bad: true) },
              -> { String.new(src, capacity: cap, encoding: nil) },
              -> { String.new(capacity: nil) },
              -> { String.new(capacity: 2 ** 80) },
              -> { String.new(src, src, encoding: enc) },
              -> { child.freeze.read_options(encoding: "US-ASCII") }
            ].each do |call|
              begin
                call.call
              rescue ArgumentError, TypeError, RangeError, FrozenError => error
                puts [error.class, error.message].inspect
              end
            end
            """;
        const string expected = """
            source
            encoding
            capacity
            UTF-8
            encoding
            capacity
            source
            [NativeChild, [195, 169], "US-ASCII", false]
            true
            [195, 169]
            [195, 169]
            [[], "US-ASCII"]
            [ArgumentError, "unknown keyword: :bad"]
            source
            [TypeError, "no implicit conversion of nil into String"]
            [TypeError, "no implicit conversion from nil to integer"]
            [RangeError, "bignum too big to convert into `long'"]
            [ArgumentError, "wrong number of arguments (given 2, expected 0..1)"]
            [FrozenError, "can't modify frozen NativeChild: \"\""]
            """;
        AssertOutput(source, expected, json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InspectsUnknownKeywordsInOrderAndKeepsTheDiagnosticEncoding(bool json)
    {
        const string source = """
            class BufferForUnknownKeys < String
              def configure(**options)
                initialize(**options)
              end
            end
            class String
              def inspect
                puts :string_key
                "clé"
              end
            end
            class Symbol
              def inspect
                puts :symbol_key
                to_s
              end
            end
            class ArgumentError
              def initialize(message)
                begin
                  puts yield
                rescue LocalJumpError
                  puts :no_block
                end
                super(message)
              end
            end
            begin
              String.new(**{"encoding" => nil, missing: 1}) { :constructor_block }
            rescue ArgumentError => error
              puts error.message.encoding.name
              puts error.message
            end
            begin
              BufferForUnknownKeys.new.configure(encoding: nil, missing: 1)
            rescue ArgumentError => error
              puts error.message.encoding.name
              puts error.message
            end
            """;
        const string expected = """
            string_key
            symbol_key
            constructor_block
            UTF-8
            unknown keywords: clé, missing
            symbol_key
            no_block
            ASCII-8BIT
            unknown keyword: missing
            """;
        AssertOutput(source, expected, json);
    }

    private static void AssertOutput(string source, string expected, bool json)
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected + "\n", output.ToString());
    }
}
