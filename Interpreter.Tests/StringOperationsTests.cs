using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringOperationsTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StringMutationKeepsAliasesAndIsolatesHashKeysAndBinaryCopies(bool json)
    {
        const string source = """
            key = "abc+/=="
            puts key
            alias_key = key
            binary = key.b
            hash = {key => 42}
            puts key.chomp!("==") == key, key.chomp!("==") == nil
            puts key.tr!("+/", "-_") == key, key.tr!("+/", "-_") == nil
            puts alias_key, binary.encoding.name, binary, key.encoding.name
            puts hash["abc+/=="], hash[key] == nil

            raw = "\xFF="
            hash = {raw => 7}
            binary = raw.b
            puts raw.chomp!("=").bytes
            puts raw.valid_encoding?, binary.valid_encoding?
            puts hash["\xFF="], hash[raw] == nil, hash[binary] == nil

            key = "x"
            hash = {key => 8}
            key.tr!("x", "\xFF".b)
            puts key.encoding.name, key.bytes, hash["x"], hash[key] == nil
            """;
        const string expected = "abc+/==\ntrue\ntrue\ntrue\ntrue\nabc-_\nASCII-8BIT\nabc+/==\nUTF-8\n42\ntrue\n" +
            "255\nfalse\ntrue\n7\ntrue\ntrue\nASCII-8BIT\n255\n8\ntrue\n";

        Assert.Equal(expected + expected, Run(source, json, repeat: 2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StringLengthTracksReplacementAfterCaching(bool json)
    {
        const string source = """
            text = "é😀"
            alias_text = text
            puts text.length, text.length
            binary = text.b
            hash = {text => 42}
            text.tr!("é", "")
            puts alias_text.length, binary.length, hash["é😀"]
            text.tr!("😀", "")
            puts text.length, text.length

            raw = "\xE2\x82é="
            puts raw.length, raw.length
            binary = raw.b
            raw.chomp!("=")
            puts raw.length, raw.valid_encoding?, binary.length
            """;
        const string expected = "2\n2\n1\n6\n42\n0\n0\n4\n4\n3\nfalse\n5\n";

        Assert.Equal(expected + expected, Run(source, json, repeat: 2));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SupportsPaddingTranslationAndSplitWithCharacterEncodings(bool json)
    {
        const string source = """
            source = "_w"
            result = source.ljust((source.length + 3) & ~3, "=").tr("-_", "+/")
            puts source, result, source.length % 4 != 0
            puts result.unpack1("m0").bytes
            puts "é".ljust(4, "界_")
            puts "a".ljust(2, "\xFF".b).encoding.name
            puts "é".tr("é", "い")
            puts "a".tr("a", "").bytesize
            puts ("a".tr!("a", "a") == "a")
            copy = "x"
            copy.tr("x", "x").tr!("x", "y")
            copy.ljust(1).tr!("x", "y")
            puts copy
            puts ((2 ** 100 + 11) & ~3)
            puts " \tbase64:  _w==\n".split(" ").last
            puts "a\n終\n\n".split("\n").last
            puts "x:".split(":") == ["x"], "a::b:".split(":") == ["a", "", "b"]
            puts "é界".split("").last
            puts [].last == nil
            """;

        Assert.Equal("_w\n/w==\ntrue\n255\né界_界\nASCII-8BIT\nい\n0\ntrue\nx\n1267650600228229401496703205384\n" +
            "_w==\n終\ntrue\ntrue\n界\ntrue\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void StringOperationsReportRubyErrorsAndPreserveMalformedBytes(bool json)
    {
        const string source = """
            text = "\xFF"
            puts text.ljust(2, "=").bytes, text.end_with?("\xFF")
            begin
              text.tr!("+", "-")
            rescue ArgumentError => error
              puts error.message
            end
            begin
              text.split(":")
            rescue ArgumentError => error
              puts error.message
            end
            begin
              "é".ljust(1, "é".b)
            rescue Encoding::CompatibilityError => error
              puts error.message
            end
            begin
              "x".ljust(0, "")
            rescue ArgumentError => error
              puts error.message
            end
            begin
              "x".tr!("x", nil)
            rescue TypeError => error
              puts error.message
            end
            """;

        Assert.Equal("255\n61\ntrue\ninvalid byte sequence in UTF-8\ninvalid byte sequence in UTF-8\n" +
            "incompatible character encodings: UTF-8 and ASCII-8BIT\nzero width padding\n" +
            "no implicit conversion of nil into String\n", Run(source, json));
    }

    private static string Run(string source, bool json, int repeat = 1)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);
        for (var i = 0; i < repeat; i++)
            script.Execute();
        return output.ToString();
    }
}
