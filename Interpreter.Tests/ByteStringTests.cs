using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ByteStringTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LiteralsRetaggingEqualityAndHashUseBytesAndEncoding(bool json)
    {
        const string source = """
            def record_text(text)
              puts text.bytes, text.encoding.name, text.valid_encoding?, text.length
            end
            record_text("ascii")
            record_text("é")
            record_text("😀")
            record_text("\xDC")
            record_text("\xE2\x82")
            record_text("é\xDC")
            record_text("A\x00Z")
            record_text("é".b)
            record_text("\xDC".b)
            puts Encoding::UTF_8.name, Encoding::BINARY.name, Encoding::ASCII_8BIT.name
            puts Encoding::BINARY == Encoding::ASCII_8BIT
            puts "ascii" == "ascii".b
            puts "é" == "é".b
            puts "\xDC" == "\xDC".b
            puts({"ascii" => 1}["ascii".b])
            puts({"é" => 2}["é".b])
            puts({"\xDC".b => 3}["\xDC".b])
            """;

        Assert.Equal("""
            97
            115
            99
            105
            105
            UTF-8
            true
            5
            195
            169
            UTF-8
            true
            1
            240
            159
            152
            128
            UTF-8
            true
            1
            220
            UTF-8
            false
            1
            226
            130
            UTF-8
            false
            2
            195
            169
            220
            UTF-8
            false
            2
            65
            0
            90
            UTF-8
            true
            3
            195
            169
            ASCII-8BIT
            true
            2
            220
            ASCII-8BIT
            true
            1
            UTF-8
            ASCII-8BIT
            ASCII-8BIT
            true
            true
            false
            false
            1

            3
            """ + "\n", Run(source, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void InterpolationPreservesCompatibleBytesAndRejectsIncompatibleEncodings(bool json)
    {
        const string source = """
            def record(text)
              puts text.encoding.name, text.valid_encoding?, text.bytes
            end
            ascii_binary = "x".b
            byte = "\xDC".b
            invalid_utf8 = "\xDC"
            record("#{ascii_binary}")
            record("static#{ascii_binary}")
            record("#{byte}")
            record("ascii#{byte}tail")
            record("#{invalid_utf8}tail")
            record("\xDC#{'é'}")
            begin
              record("é#{byte}")
            rescue Encoding::CompatibilityError => error
              puts error.class, error.message
            end
            begin
              record("#{byte}é")
            rescue Encoding::CompatibilityError => error
              puts error.class, error.message
            end
            """;

        var lines = Run(source, json).Split('\n');
        Assert.Equal(new[]
        {
            "UTF-8", "true", "120",
            "UTF-8", "true", "115", "116", "97", "116", "105", "99", "120",
            "ASCII-8BIT", "true", "220",
            "ASCII-8BIT", "true", "97", "115", "99", "105", "105", "220", "116", "97", "105", "108",
            "UTF-8", "false", "220", "116", "97", "105", "108",
            "UTF-8", "false", "220", "195", "169"
        }, lines[..39]);
        Assert.Equal("Encoding::CompatibilityError", lines[39]);
        Assert.StartsWith("incompatible character encodings:", lines[40]);
        Assert.Equal("Encoding::CompatibilityError", lines[41]);
        Assert.StartsWith("incompatible character encodings:", lines[42]);
        Assert.Equal("", lines[43]);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void DynamicBinaryInterpolationPreservesValidNonAsciiBytesAndTag(bool json)
    {
        const string source = """
            value = "\xC3\xA9".b
            result = "#{value}"
            puts result.encoding.name, result.valid_encoding?, result.bytes
            """;

        Assert.Equal("ASCII-8BIT\ntrue\n195\n169\n", Run(source, json));
    }

    [Theory]
    [InlineData(false, "US-ASCII", "US-ASCII")]
    [InlineData(true, "US-ASCII", "US-ASCII")]
    [InlineData(false, "ASCII-8BIT", "ASCII-8BIT")]
    [InlineData(true, "ASCII-8BIT", "ASCII-8BIT")]
    public void SourceMagicCommentTagsAsciiLiteralsButEscapesKeepTheirOwnEncoding(bool json,
        string sourceEncoding, string expectedLiteralEncoding)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"dotruby-byte-string-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "source.rb");
            File.WriteAllText(path, $$"""
                # coding: {{sourceEncoding}}

                value = "abc"
                high = "\xDC"
                unicode = "\u00E9"
                puts value.encoding.name, high.encoding.name, unicode.encoding.name
                puts "#{value}".encoding.name, "#{high}".encoding.name, "#{unicode}".encoding.name
                """);

            Assert.Equal($"{expectedLiteralEncoding}\nASCII-8BIT\nUTF-8\n{expectedLiteralEncoding}\nASCII-8BIT\nUTF-8\n",
                RunFile(path, json));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(false, "US-ASCII")]
    [InlineData(true, "US-ASCII")]
    [InlineData(false, "ASCII-8BIT")]
    [InlineData(true, "ASCII-8BIT")]
    public void StaticUnicodeEscapeMakesInterpolationUtf8InAsciiSource(bool json, string sourceEncoding)
    {
        Assert.Equal("UTF-8\ntrue\n195\n169\n33\n", RunTemporaryFile($$"""
            # coding: {{sourceEncoding}}
            suffix = "!"
            result = "\u00e9#{suffix}"
            puts result.encoding.name, result.valid_encoding?, result.bytes
            """, json));
    }

    [Theory]
    [InlineData(false, "US-ASCII", "UTF-8")]
    [InlineData(true, "US-ASCII", "UTF-8")]
    [InlineData(false, "ASCII-8BIT", "ASCII-8BIT")]
    [InlineData(true, "ASCII-8BIT", "ASCII-8BIT")]
    public void InterpolationResolvesAsciiOnlyPartsAgainstTheirEncoding(bool json, string sourceEncoding,
        string expectedUtf8WithLexicalPrefix)
    {
        var directory = Directory.CreateTempSubdirectory("dotruby-byte-string-tests-");
        try
        {
            File.WriteAllText(Path.Combine(directory.FullName, "utf8_values.rb"), """
                $utf8_text = "ascii"
                $empty_utf8_text = ""
                $binary_text = "ascii".b
                """);
            var path = Path.Combine(directory.FullName, "source.rb");
            File.WriteAllText(path, $$"""
                # coding: {{sourceEncoding}}
                require_relative "utf8_values"
                puts "x#{$utf8_text}".encoding.name, "#{$utf8_text}".encoding.name
                puts "#{$utf8_text}x".encoding.name
                puts "x#{$empty_utf8_text}".encoding.name, "x#{$binary_text}".encoding.name
                puts "#{123}".encoding.name, "x#{123}".encoding.name, 123.to_s.encoding.name
                puts "#{1.5}#{true}#{false}#{nil}#{:ascii}".encoding.name
                """);

            Assert.Equal($"{expectedUtf8WithLexicalPrefix}\n{expectedUtf8WithLexicalPrefix}\nUTF-8\n" +
                $"{expectedUtf8WithLexicalPrefix}\nASCII-8BIT\n{sourceEncoding}\n{sourceEncoding}\nUS-ASCII\n{sourceEncoding}\n",
                RunFile(path, json));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BuiltinAsciiStringsAndUnicodeSymbolKeepTheirEncoding(bool json)
    {
        Assert.Equal("US-ASCII\nUS-ASCII\nUS-ASCII\nUS-ASCII\nUS-ASCII\nUS-ASCII\nUTF-8\n", Run("""
            puts Encoding::UTF_8.name.encoding.name
            puts 1.5.to_s.encoding.name, true.to_s.encoding.name, false.to_s.encoding.name
            puts nil.to_s.encoding.name, :ascii.to_s.encoding.name, :é.to_s.encoding.name
            """, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SourceEncodingMetadataHonorsOnlyRubyHeaderPositions(bool json)
    {
        Assert.Equal("US-ASCII\n", RunTemporaryFile("""
            # -*- coding: us-ascii -*-
            puts "emacs".encoding.name
            """, json));
        Assert.Equal("ASCII-8BIT\n", RunTemporaryFile("""
            #!/usr/bin/env ruby
            # coding: ASCII-8BIT
            puts "shebang".encoding.name
            """, json));
        Assert.Equal("UTF-8\n", RunTemporaryFile("""
            value = "before"
            # coding: ASCII-8BIT
            puts value.encoding.name
            """, json));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void UnsupportedSourceEncodingUsesTheSameScopedGuardInBothTransports(bool json)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"dotruby-byte-string-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "unsupported.rb");
            File.WriteAllText(path, "# coding: ISO-8859-1\nputs 'x'\n");
            var interpreter = new RubyInterpreter(TextWriter.Null);

            var error = Assert.Throws<RubyExecutionException>(() =>
            {
                using var script = json ? interpreter.PrepareFileJson(path) : interpreter.PrepareFile(path);
            });
            Assert.Equal("Only UTF-8, US-ASCII, and ASCII-8BIT source encodings are supported.", error.Message);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    private static string Run(string source, bool json)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareJson(source) : interpreter.Prepare(source);
        script.Execute();
        return output.ToString();
    }

    private static string RunFile(string path, bool json)
    {
        using var output = new StringWriter();
        var interpreter = new RubyInterpreter(output);
        using var script = json ? interpreter.PrepareFileJson(path) : interpreter.PrepareFile(path);
        script.Execute();
        return output.ToString();
    }

    private static string RunTemporaryFile(string source, bool json)
    {
        var directory = Path.Combine(Path.GetTempPath(), $"dotruby-byte-string-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "source.rb");
            File.WriteAllText(path, source);
            return RunFile(path, json);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
