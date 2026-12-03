using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringPrependTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreservesBytesEncodingCachesAndSnapshots(bool json, bool optimize)
    {
        const string source = """
            ['UTF-8','US-ASCII','ASCII-8BIT'].each do |encoding|
             ['UTF-8','US-ASCII','ASCII-8BIT'].each do |source_encoding|
              ['', "A\x00", 'é', "\xA9"].each do |value|
               ['', "B\x00", 'é', "\xC3"].each do |leading|
                s=value.b.force_encoding(encoding)
                t=leading.b.force_encoding(source_encoding)
                saved=s.b; h={s=>7}
                puts s.inspect,s.length,s.empty?
                begin
                 $result=s.prepend(t) {raise 'block called'}
                 puts s.inspect,s.encoding.name,s.length,s.valid_encoding?,s.empty?,$result==s
                rescue Encoding::CompatibilityError => e
                 puts e.message
                end
                puts saved.bytes==value.bytes,h[value.b.force_encoding(encoding)],t.bytes==leading.bytes
               end
              end
             end
            end
            s="\xA9";puts s.length,s.prepend("\xC3").inspect,s.length,s.valid_encoding?
            s='';s << 'a';s.prepend('x','y');puts s.inspect,s.length,s.empty?
            s='a';t='b';s.prepend(t);t.setbyte(0,88);s.setbyte(1,89);puts s,t
            """;
        // CRuby 3.3.5 baseline; 3.4.11 changes only binary encoding diagnostics.
        const string expected = "\"\"\n0\ntrue\n\"\"\nUTF-8\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"B\\u0000A\\u0000\"\nUTF-8\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"éA\\u0000\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"\\xC3A\\u0000\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"B\\u0000é\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"éé\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"\\xC3é\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\u0000\\xA9\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"é\\xA9\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUTF-8\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"B\\u0000A\\u0000\"\nUTF-8\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"\\xC3\\xA9A\\x00\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"\\xC3A\\x00\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"B\\u0000é\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\u0000\\xA9\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUTF-8\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"B\\u0000A\\u0000\"\nUTF-8\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"\\xC3\\xA9A\\x00\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"\\xC3A\\x00\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"B\\u0000é\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\u0000\\xA9\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUS-ASCII\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"B\\x00A\\x00\"\nUS-ASCII\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"éA\\u0000\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3A\\u0000\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"B\\x00\\xC3\\xA9\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\x00\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUS-ASCII\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"B\\x00A\\x00\"\nUS-ASCII\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3\\xA9A\\x00\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3A\\x00\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"B\\x00\\xC3\\xA9\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\\xC3\\xA9\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xC3\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\x00\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xC3\\xA9\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUS-ASCII\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"B\\x00A\\x00\"\nUS-ASCII\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3\\xA9A\\x00\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3A\\x00\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"B\\x00\\xC3\\xA9\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\x00\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nASCII-8BIT\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"B\\x00A\\x00\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"éA\\u0000\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3A\\u0000\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"B\\x00\\xC3\\xA9\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\x00\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nASCII-8BIT\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"B\\x00A\\x00\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3\\xA9A\\x00\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3A\\x00\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"B\\x00\\xC3\\xA9\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\x00\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nASCII-8BIT\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"B\\x00A\\x00\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3\\xA9A\\x00\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"\\xC3A\\x00\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"B\\x00\\xC3\\xA9\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\\xC3\\xA9\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xC3\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xA9\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"B\\x00\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xC3\\xA9\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xA9\"\n1\nfalse\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n1\n\"é\"\n1\ntrue\n\"xya\"\n3\nfalse\nbY\nX\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expected, output.ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void StagesPrefixAndObservesLiveCallbacks(bool json, bool optimize)
    {
        const string source = """
            class PrefixConversion
             def initialize(mode);@mode=mode;end
             def to_str
              puts "convert #{@mode}"
              if @mode==0; $s.replace('R');'X'
              elsif @mode==1;$s.replace('R');$s
              elsif @mode==2;$s.replace('effects');raise 'conversion failed'
              elsif @mode==3;$s.replace('bad');nil
              elsif @mode==4;$s.replace('é').force_encoding('ASCII-8BIT');'X'
              elsif @mode==5;$pending.replace('changed');$s.replace('R');'X'
              elsif @mode==6;$s.force_encoding('US-ASCII');'X'
              else;'X';end
             end
             private :to_str
            end
            $s='a';puts $s.prepend($s,$s)
            $s='a';puts $s.prepend('x',$s,$s)
            $s='a';puts $s.prepend($s,PrefixConversion.new(0),$s)
            $s='a';puts $s.prepend($s,PrefixConversion.new(1),$s)
            $s='a';puts $s.prepend(PrefixConversion.new(0))
            $s='a';puts $s.prepend(PrefixConversion.new(1))
            $s='a';$pending='old';puts $s.prepend($pending,PrefixConversion.new(5)), $pending
            $s='a';puts $s.prepend(PrefixConversion.new(4)).inspect, $s.encoding.name
            $s='a';puts $s.prepend('a',PrefixConversion.new(6)), $s.encoding.name
            [2,3].each do |mode|
             $s='a';begin;$s.prepend('x',PrefixConversion.new(mode),'y');rescue RuntimeError,TypeError=>e;puts e.class,e.message,$s;end
            end
            $s='é';begin;$s.prepend("\xFF".b,PrefixConversion.new(7));rescue Encoding::CompatibilityError=>e;puts e.message,$s;end
            $s='a';begin;$s.prepend("\xFF".b,'é',PrefixConversion.new(7));rescue Encoding::CompatibilityError=>e;puts e.message,$s;end
            class PrefixOnly
             def to_s;raise 'to_s called';end
             def to_int;raise 'to_int called';end
            end
            class PrefixBad
             def to_str;false;end
            end
            [nil,true,false,65,9223372036854775808,2.0,:x,[],{},Object.new,PrefixOnly.new,PrefixBad.new].each do |value|
             $s='a';begin;$s.prepend('x',value);rescue TypeError=>e;puts e.message,$s;end
            end
            s='direct';class << s;def to_str;raise 'String conversion called';end;end
            puts 'a'.prepend(s)
            class Integer
             def to_str;'integer';end
            end
            puts 'a'.prepend(65)
            """;
        // CRuby 3.3.5 baseline; 3.4.11 changes only binary encoding diagnostics.
        const string expected = "aaa\nxaaa\nconvert 0\naXRR\nconvert 1\naRRR\nconvert 0\nXR\nconvert 1\nRR\nconvert 5\noldXR\nchanged\nconvert 4\n\"X\\xC3\\xA9\"\nASCII-8BIT\nconvert 6\naXa\nUS-ASCII\nconvert 2\nRuntimeError\nconversion failed\neffects\nconvert 3\nTypeError\ncan't convert PrefixConversion to String (PrefixConversion#to_str gives NilClass)\nbad\nconvert 7\nincompatible character encodings: UTF-8 and ASCII-8BIT\né\nincompatible character encodings: ASCII-8BIT and UTF-8\na\nno implicit conversion of nil into String\na\nno implicit conversion of true into String\na\nno implicit conversion of false into String\na\nno implicit conversion of Integer into String\na\nno implicit conversion of Integer into String\na\nno implicit conversion of Float into String\na\nno implicit conversion of Symbol into String\na\nno implicit conversion of Array into String\na\nno implicit conversion of Hash into String\na\nno implicit conversion of Object into String\na\nno implicit conversion of PrefixOnly into String\na\ncan't convert PrefixBad to String (PrefixBad#to_str gives FalseClass)\na\ndirecta\nintegera\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expected, output.ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UsesOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            s='a';puts s.prepend {raise 'block called'}
            s.prepend('x','y');puts s
            begin;s.prepend(value:1);rescue TypeError=>e;puts e.message;end
            def prefix_argument(s);puts 'argument evaluated';s.replace('R');'X';end
            puts s.prepend(prefix_argument(s),s)
            class << s
             def marker; 'same singleton';end
            end
            puts s.prepend('p').marker
            class << s
             def prepend(*values);'singleton override';end
            end
            puts s.prepend('x')
            class String
             def prepend(*values);'class override';end
            end
            puts 'a'.prepend('x')
            class String
             private :prepend
            end
            begin;'a'.prepend;rescue NoMethodError;puts 'private prepend';end
            """;
        // CRuby 3.3.5 baseline; 3.4.11 changes only binary encoding diagnostics.
        const string expected = "a\nxya\nno implicit conversion of Hash into String\nargument evaluated\nXRR\nsame singleton\nsingleton override\nclass override\nprivate prepend\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expected, output.ToString());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CopiesLogicalBytesAndKeepsReceiverIdentity(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Text(string name) => Reference(globals[name]!);
        object Backing(string name) => Text(name).GetType().GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Text(name))!;
        byte[] Buffer(string name) => (byte[])Backing(name).GetType().GetProperty("Bytes")!.GetValue(Backing(name))!;
        Run("$s=\"\"; $s << \"a\"; $p=\"\"; $p << \"b\"; class << $s; def marker; 7; end; end");
        var receiver = Text("$s");
        var singleton = typeof(RubyObject).GetProperty("SingletonClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(receiver);
        var receiverBuffer = Buffer("$s");
        var prefixBuffer = Buffer("$p");
        Array.Fill(receiverBuffer, (byte)255, 1, receiverBuffer.Length - 1);
        Array.Fill(prefixBuffer, (byte)254, 1, prefixBuffer.Length - 1);
        Run("$snapshot=$s.b; $hash={$s=>9}; $prefix_snapshot=$p.b; $result=$s.prepend($p,$s)");
        Assert.Same(receiver, Text("$result"));
        Assert.Same(singleton, typeof(RubyObject).GetProperty("SingletonClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(receiver));
        Assert.Equal(new byte[] { 98, 97, 97 }, Buffer("$s"));
        Assert.Same(receiverBuffer, Buffer("$snapshot"));
        Assert.Same(prefixBuffer, Buffer("$prefix_snapshot"));
        Run("raise \"metadata lost\" if $s.marker != 7; raise \"snapshot changed\" if $hash[\"a\"] != 9; $s << \"!\"; $p << \"?\"; raise \"source changed\" if $s != \"baa!\"");
        Assert.Equal("a", Text("$snapshot").GetType().GetProperty("Value")!.GetValue(Text("$snapshot")));
        Assert.Equal("b", Text("$prefix_snapshot").GetType().GetProperty("Value")!.GetValue(Text("$prefix_snapshot")));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ZeroArgumentsPreserveColdFieldsAndRejectFrozenBeforeConversion(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("$cold=\"é\"; $hash={\"é\"=>7}");
        var cold = Reference(globals["$cold"]!);
        var fields = cold.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var before = fields.Select(field => field.GetValue(cold)).ToArray();
        Run("$result=$cold.prepend {raise \"block called\"}");
        Assert.Same(cold, Reference(globals["$result"]!));
        Assert.Equal(before, fields.Select(field => field.GetValue(cold)).ToArray());
        var hash = Reference(globals["$hash"]!);
        var entry = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().Single();
        globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
        var frozen = Reference(globals["$frozen"]!);
        frozen.GetType().GetProperty("Value")!.GetValue(frozen);
        frozen.GetType().GetProperty("Length", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(frozen);
        before = fields.Select(field => field.GetValue(frozen)).ToArray();
        Run("""
            class FrozenPrefix
              def to_str; raise "conversion called"; end
            end
            begin; $frozen.prepend; rescue FrozenError => e; puts e.message; end
            begin; $frozen.prepend(nil); rescue FrozenError => e; puts e.message; end
            begin; $frozen.prepend("x",FrozenPrefix.new); rescue FrozenError => e; puts e.message; end
            """);
        Assert.Equal("can't modify frozen String: \"é\"\ncan't modify frozen String: \"é\"\ncan't modify frozen String: \"é\"\n", output.ToString());
        Assert.Equal(before, fields.Select(field => field.GetValue(frozen)).ToArray());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
