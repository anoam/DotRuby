using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class Base64PackTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PackUsesByteInputAndWrapsOnCompleteGroups(bool json)
    {
        const string source = """
            wrapped = ["abc\xFF\x00", 99].pack("m4")
            puts wrapped.encoding.name, wrapped.bytesize, wrapped
            strict = ["abc\xFF\x00"].pack("m0")
            puts strict.encoding.name, strict.bytesize, strict
            puts ["abc\xFF\x00"].pack("m9223372036854775807")
            puts [""].pack("m").bytesize
            """;

        Assert.Equal("US-ASCII\n10\nYWJj\n/wA=\nUS-ASCII\n8\nYWJj/wA=\nYWJj/wA=\n0\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnpackReturnsBinaryBytesAndAppliesPaddingRules(bool json)
    {
        const string source = """
            strict = "Qf8=".unpack1("m0")
            puts strict.encoding.name, strict.bytes
            puts "=Q!Q".unpack1("m").bytes
            puts "QQ==Qf8=".unpack1("m").bytes
            puts "Q".unpack1("m").bytesize
            ["QQ", "QR==", "Qf9=", "QQ==\n", "QQ==Qf8=", "Q!Q="].each do |invalid|
              begin
                invalid.unpack1("m0")
              rescue ArgumentError => error
                puts error.message
              end
            end
            """;

        Assert.Equal("ASCII-8BIT\n65\n255\n65\n65\n0\n" + string.Concat(Enumerable.Repeat("invalid base64\n", 6)),
            Run(source, json));
    }

    [Theory]
    [InlineData("['a'].pack", "ArgumentError", "wrong number of arguments (given 0, expected 1)")]
    [InlineData("'QQ=='.unpack1('m', 1)", "ArgumentError", "wrong number of arguments (given 2, expected 1)")]
    [InlineData("[].pack('m')", "ArgumentError", "too few arguments")]
    [InlineData("[nil].pack('m')", "TypeError", "no implicit conversion of nil into String")]
    [InlineData("'QQ=='.unpack1(1)", "TypeError", "no implicit conversion of Integer into String")]
    [InlineData("['a'].pack('m0C')", "ArgumentError", "unsupported pack format")]
    [InlineData("'QQ=='.unpack1('m9223372036854775808')", "RangeError", "pack length too big")]
    public void ReportsRubyErrors(string source, string errorClass, string message)
    {
        var error = Assert.Throws<RubyRaisedException>(() => Run(source, json: false));
        Assert.Equal(errorClass, error.Error.Class.Name);
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void PackCoercesFormatAndDataThroughToStr()
    {
        const string source = """
            class Substitute
              def initialize(text)
                @text = text
              end

              def to_str
                @text
              end
              private :to_str
            end

            format = Substitute.new("m0")
            output = [Substitute.new("A")].pack(format)
            puts output, output.unpack1(format)
            """;

        Assert.Equal("QQ==\nA\n", Run(source, json: false));
    }

    private static string Run(string source, bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);
        script.Execute();
        return output.ToString();
    }
}
