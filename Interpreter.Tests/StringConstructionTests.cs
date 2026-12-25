using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringConstructionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AllocatesIndependentStringStorage(bool json)
    {
        const string source = """
            empty = String.new(**{})
            puts [empty.class, empty.encoding.name, empty.frozen?, empty.bytes].inspect
            original = "abcdefghijklmnopqrstuvwxyz!".b
            original << "?"
            copy = String.new(original)
            original.setbyte(0, 0)
            copy << "."
            puts [original.getbyte(0), original.bytesize, copy.getbyte(0), copy.bytesize].inspect
            puts [copy.encoding.name, copy.frozen?, original.equal?(copy)].inspect
            frozen = "é".freeze
            result = String.new(frozen) { raise "unexpected yield" }
            puts [result.bytes, result.encoding.name, result.frozen?].inspect
            """;
        const string expected = """
            [String, "ASCII-8BIT", false, []]
            [0, 28, 97, 29]
            ["ASCII-8BIT", false, false]
            [[195, 169], "UTF-8", false]
            """;
        AssertOutput(source, expected, json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DispatchesCurrentPrivateInitializeThroughTheConstructor(bool json)
    {
        const string source = """
            class Record < String
              def initialize(prefix, tail, mark:)
                super(prefix)
                self << tail << mark
                yield self
                91
              end
            end
            record = Record.new("a", "b", mark: "c") { |string| string << "d" }
            puts [record.class, record].inspect
            class String
              def initialize(*values)
                yield values
                self << "override"
              end
            end
            class Letter < String; end
            puts Letter.new(1, 2) { |values| puts values.inspect }
            begin
              String.new(1, 2) { raise "unexpected yield" }
            rescue ArgumentError => error
              puts error.message
            end
            """;
        const string expected = """
            [Record, "abcd"]
            [1, 2]
            override
            wrong number of arguments (given 2, expected 0..1)
            """;
        AssertOutput(source, expected, json);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InitializesWithStringValueAndChecksFrozenStateAroundConversion(bool json)
    {
        const string source = """
            class Buffer < String
              def load(*values)
                initialize(*values)
              end
              def replace(string)
                raise "Ruby replace called"
              end
            end
            class Conversion
              def to_str
                puts :to_str
                "\xFF\x00".force_encoding("US-ASCII")
              end
              private :to_str
            end
            class FreezeDuringConversion
              def to_str
                $buffer << "!"
                $buffer.freeze
                "replacement"
              end
            end
            $buffer = Buffer.new("initial")
            puts $buffer.load(Conversion.new).equal?($buffer)
            puts [$buffer.bytes, $buffer.encoding.name, $buffer.valid_encoding?].inspect
            $buffer.load("keep")
            begin
              $buffer.load(FreezeDuringConversion.new)
            rescue FrozenError => error
              puts error.message
            end
            puts [$buffer.load.equal?($buffer), $buffer.frozen?, $buffer].inspect
            begin
              $buffer.load(Conversion.new)
            rescue FrozenError => error
              puts error.message
            end
            begin
              String.new(nil)
            rescue TypeError => error
              puts error.message
            end
            begin
              "private".initialize
            rescue NoMethodError => error
              puts [error.class, error.message.include?("private method"), error.message.include?("initialize")].inspect
            end
            """;
        const string expected = """
            to_str
            true
            [[255, 0], "US-ASCII", false]
            can't modify frozen Buffer: "keep!"
            [true, true, "keep!"]
            can't modify frozen Buffer: "keep!"
            no implicit conversion of nil into String
            [NoMethodError, true, true]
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
