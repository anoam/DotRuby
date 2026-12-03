using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringConcatTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Bytes(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "ASCII-8BIT"].each do |left_encoding|
              ["UTF-8", "US-ASCII", "ASCII-8BIT"].each do |right_encoding|
                ["", "A\x00", "é", "\xFF", "\xC3"].each do |left|
                  ["", "B", "é", "\xFF", "\xA9"].each do |right|
                    s = left.b.force_encoding(left_encoding)
                    source = right.b.force_encoding(right_encoding)
                    snapshot = s.b
                    hash = {s => 7}
                    puts s.inspect, s.length, s.empty?
                    begin
                      $result = s.concat(source) { raise "block called" }
                      puts s.inspect, s.encoding.name, s.length, s.valid_encoding?, s.empty?
                      puts $result == s
                    rescue Encoding::CompatibilityError => e
                      puts e.message
                    end
                    puts snapshot.bytes == left.bytes, hash[left.b.force_encoding(left_encoding)], source.bytes == right.bytes
                  end
                end
              end
            end
            s="\xC3"
            s << "\xA9"
            puts s.inspect, s.length, s.valid_encoding?
            $receiver = "oldé"
            $alias = $receiver
            copy = $receiver.b
            hash = {$receiver => 9}
            puts $receiver, $receiver.length
            $result = $receiver << "😀"
            puts $alias, $receiver.length, copy.inspect, hash["oldé"]
            $receiver.clear
            puts $receiver.empty?
            $result = $receiver.concat(65, "\x00", 0x1F600)
            puts $receiver.inspect, $receiver.length, $receiver.empty?
            s="A"
            source="é"
            s.concat(source)
            source.setbyte(0,255)
            puts s.inspect, source.inspect
            s.setbyte(0,88)
            puts s.inspect, source.inspect
            s="\xFF".force_encoding("US-ASCII")
            s << 128
            puts s.inspect, s.encoding.name, s.valid_encoding?
            """;
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("\"\"\n0\ntrue\n\"\"\nUTF-8\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000B\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000é\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000\\xFF\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000\\xA9\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"éB\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"éé\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"é\\xFF\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"é\\xA9\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFé\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\\xFF\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\\xA9\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3é\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\\xFF\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUTF-8\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000B\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\x00\\xC3\\xA9\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\x00\\xFF\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\x00\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"éB\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: UTF-8 and US-ASCII\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUTF-8\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\u0000B\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\x00\\xC3\\xA9\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\x00\\xFF\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\u0000\"\n2\nfalse\n\"A\\x00\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\n\"éB\"\nUTF-8\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"é\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nUTF-8\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: UTF-8 and ASCII-8BIT\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUS-ASCII\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nUS-ASCII\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00B\"\nUS-ASCII\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\u0000é\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\u0000\\xFF\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\u0000\\xA9\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9B\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: US-ASCII and UTF-8\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUS-ASCII\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nUS-ASCII\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00B\"\nUS-ASCII\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xC3\\xA9\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xFF\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9B\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\\xC3\\xA9\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\\xFF\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\\xC3\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\\xFF\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\\xC3\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\\xFF\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nUS-ASCII\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nUS-ASCII\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nUS-ASCII\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00B\"\nUS-ASCII\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xC3\\xA9\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xFF\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9B\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: US-ASCII and ASCII-8BIT\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nASCII-8BIT\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"é\"\nUTF-8\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nUTF-8\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00B\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\u0000é\"\nUTF-8\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\u0000\\xFF\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\u0000\\xA9\"\nUTF-8\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9B\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and UTF-8\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nASCII-8BIT\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nUS-ASCII\n2\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nUS-ASCII\n1\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00B\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xC3\\xA9\"\nUS-ASCII\n4\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xFF\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xA9\"\nUS-ASCII\n3\nfalse\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9B\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\nincompatible character encodings: ASCII-8BIT and US-ASCII\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\"\nASCII-8BIT\n0\ntrue\ntrue\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"B\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xFF\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\"\n0\ntrue\n\"\\xA9\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00B\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xC3\\xA9\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xFF\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"A\\x00\"\n2\nfalse\n\"A\\x00\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9B\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\\xC3\\xA9\"\nASCII-8BIT\n4\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\\xFF\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\\xA9\"\n2\nfalse\n\"\\xC3\\xA9\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFFB\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\\xC3\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\\xFF\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xFF\"\n1\nfalse\n\"\\xFF\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\"\nASCII-8BIT\n1\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3B\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\\xC3\\xA9\"\nASCII-8BIT\n3\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\\xFF\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"\\xC3\"\n1\nfalse\n\"\\xC3\\xA9\"\nASCII-8BIT\n2\ntrue\nfalse\ntrue\ntrue\n7\ntrue\n\"é\"\n1\ntrue\noldé\n4\noldé😀\n5\n\"old\\xC3\\xA9\"\n9\ntrue\n\"A\\u0000😀\"\n3\nfalse\n\"Aé\"\n\"\\xFF\\xA9\"\n\"Xé\"\n\"\\xFF\\xA9\"\n\"\\xFF\\x80\"\nASCII-8BIT\ntrue\n", output.ToString());
            var globals = Globals(runtime);
            Assert.Same(Reference(globals["$receiver"]!), Reference(globals["$alias"]!));
            Assert.Same(Reference(globals["$receiver"]!), Reference(globals["$result"]!));
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Integers(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "ASCII-8BIT"].each do |enc|
              [-1,0,127,128,255,256,0xD7FF,0xD800,0xDFFF,0xE000,0x10FFFF,0x110000,0xFFFFFFFF,0xFFFFFFFE,4294967296,4611686018427387903,4611686018427387904,-4611686018427387904,-4611686018427387905,1267650600228229401496703205376].each do |value|
                s = "a".force_encoding(enc)
                begin; s << value; rescue RangeError => e; puts e.message; end
                puts s.inspect, s.encoding.name, s.valid_encoding?
              end
            end
            puts "a".force_encoding("US-ASCII").concat("é",256).inspect
            """;
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("-1 out of char range\n\"a\"\nUTF-8\ntrue\n\"a\\u0000\"\nUTF-8\ntrue\n\"a\\u007F\"\nUTF-8\ntrue\n\"a\\u0080\"\nUTF-8\ntrue\n\"aÿ\"\nUTF-8\ntrue\n\"aĀ\"\nUTF-8\ntrue\n\"a\\uD7FF\"\nUTF-8\ntrue\ninvalid codepoint 0xD800 in UTF-8\n\"a\"\nUTF-8\ntrue\ninvalid codepoint 0xDFFF in UTF-8\n\"a\"\nUTF-8\ntrue\n\"a\"\nUTF-8\ntrue\n\"a\\u{10FFFF}\"\nUTF-8\ntrue\n1114112 out of char range\n\"a\"\nUTF-8\ntrue\ninvalid codepoint 0xFFFFFFFF in UTF-8\n\"a\"\nUTF-8\ntrue\ninvalid codepoint 0xFFFFFFFE in UTF-8\n\"a\"\nUTF-8\ntrue\n4294967296 out of char range\n\"a\"\nUTF-8\ntrue\n4611686018427387903 out of char range\n\"a\"\nUTF-8\ntrue\nbignum out of char range\n\"a\"\nUTF-8\ntrue\n-4611686018427387904 out of char range\n\"a\"\nUTF-8\ntrue\nbignum out of char range\n\"a\"\nUTF-8\ntrue\nbignum out of char range\n\"a\"\nUTF-8\ntrue\n-1 out of char range\n\"a\"\nUS-ASCII\ntrue\n\"a\\x00\"\nUS-ASCII\ntrue\n\"a\\x7F\"\nUS-ASCII\ntrue\n\"a\\x80\"\nASCII-8BIT\ntrue\n\"a\\xFF\"\nASCII-8BIT\ntrue\n256 out of char range\n\"a\"\nUS-ASCII\ntrue\n55295 out of char range\n\"a\"\nUS-ASCII\ntrue\n55296 out of char range\n\"a\"\nUS-ASCII\ntrue\n57343 out of char range\n\"a\"\nUS-ASCII\ntrue\n57344 out of char range\n\"a\"\nUS-ASCII\ntrue\n1114111 out of char range\n\"a\"\nUS-ASCII\ntrue\n1114112 out of char range\n\"a\"\nUS-ASCII\ntrue\n4294967295 out of char range\n\"a\"\nUS-ASCII\ntrue\n4294967294 out of char range\n\"a\"\nUS-ASCII\ntrue\n4294967296 out of char range\n\"a\"\nUS-ASCII\ntrue\n4611686018427387903 out of char range\n\"a\"\nUS-ASCII\ntrue\nbignum out of char range\n\"a\"\nUS-ASCII\ntrue\n-4611686018427387904 out of char range\n\"a\"\nUS-ASCII\ntrue\nbignum out of char range\n\"a\"\nUS-ASCII\ntrue\nbignum out of char range\n\"a\"\nUS-ASCII\ntrue\n-1 out of char range\n\"a\"\nASCII-8BIT\ntrue\n\"a\\x00\"\nASCII-8BIT\ntrue\n\"a\\x7F\"\nASCII-8BIT\ntrue\n\"a\\x80\"\nASCII-8BIT\ntrue\n\"a\\xFF\"\nASCII-8BIT\ntrue\n256 out of char range\n\"a\"\nASCII-8BIT\ntrue\n55295 out of char range\n\"a\"\nASCII-8BIT\ntrue\n55296 out of char range\n\"a\"\nASCII-8BIT\ntrue\n57343 out of char range\n\"a\"\nASCII-8BIT\ntrue\n57344 out of char range\n\"a\"\nASCII-8BIT\ntrue\n1114111 out of char range\n\"a\"\nASCII-8BIT\ntrue\n1114112 out of char range\n\"a\"\nASCII-8BIT\ntrue\n4294967295 out of char range\n\"a\"\nASCII-8BIT\ntrue\n4294967294 out of char range\n\"a\"\nASCII-8BIT\ntrue\n4294967296 out of char range\n\"a\"\nASCII-8BIT\ntrue\n4611686018427387903 out of char range\n\"a\"\nASCII-8BIT\ntrue\nbignum out of char range\n\"a\"\nASCII-8BIT\ntrue\n-4611686018427387904 out of char range\n\"a\"\nASCII-8BIT\ntrue\nbignum out of char range\n\"a\"\nASCII-8BIT\ntrue\nbignum out of char range\n\"a\"\nASCII-8BIT\ntrue\n\"aéĀ\"\n", output.ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            class Conversion
              def to_str
                puts "to_str"
                $s.replace("R")
                "X"
              end
              private :to_str
              def to_s; raise "to_s called"; end
              def to_int; raise "to_int called"; end
            end
            class Bad
              def to_str
                $s.replace("changed")
                1
              end
            end
            class Explodes
              def to_str
                $s.replace("changed")
                raise "callback failed"
              end
            end
            class IntOnly
              def to_int; raise "to_int called"; end
            end
            class SelfConversion
              def to_str
                $s << "X"
                $s
              end
            end
            $s="a"
            $s.concat($s,Conversion.new,$s)
            puts $s.inspect
            $s="a"
            $s.concat($s,SelfConversion.new,$s)
            puts $s.inspect
            $s="a"
            $s.concat("b",Conversion.new,"c")
            puts $s.inspect
            $s="é"
            begin; $s.concat("\xFF".b,Conversion.new); rescue Encoding::CompatibilityError => e; puts e.message; end
            puts $s.inspect
            $s="é"
            begin; $s.concat("\xFF".b,"é",Conversion.new); rescue Encoding::CompatibilityError => e; puts e.message; end
            puts $s.inspect
            [nil,true,false,1.5,:a,[],{},Object.new,IntOnly.new,Bad.new,Explodes.new].each do |value|
              $s="a"
              begin; $s.concat("b",value,"c"); rescue TypeError => e; puts e.message; rescue RuntimeError=>e; puts e.message; end
              puts $s.inspect
            end
            $s="a"
            begin; $s.concat("b",-1); rescue RangeError=>e;puts e.message;end
            puts $s.inspect
            $s="a"
            $s << Conversion.new
            puts $s.inspect
            class String
              def to_str; raise "String to_str called"; end
            end
            $s.concat("direct")
            puts $s.inspect
            """;
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("to_str\n\"RaXR\"\n\"aXaaXaX\"\nto_str\n\"RbXc\"\nto_str\n\"R\\xFFX\"\nincompatible character encodings: ASCII-8BIT and UTF-8\n\"é\"\nno implicit conversion of nil into String\n\"a\"\nno implicit conversion of true into String\n\"a\"\nno implicit conversion of false into String\n\"a\"\nno implicit conversion of Float into String\n\"a\"\nno implicit conversion of Symbol into String\n\"a\"\nno implicit conversion of Array into String\n\"a\"\nno implicit conversion of Hash into String\n\"a\"\nno implicit conversion of Object into String\n\"a\"\nno implicit conversion of IntOnly into String\n\"a\"\ncan't convert Bad to String (Bad#to_str gives Integer)\n\"changed\"\ncallback failed\n\"changed\"\n-1 out of char range\n\"a\"\nto_str\n\"RX\"\n\"RXdirect\"\n", output.ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Dispatch(bool json, bool optimize)
    {
        const string source = """
            s="a"
            puts s.concat {raise "block called"}
            s.concat(s,s)
            puts s
            s="a"
            s.concat("x",s,s)
            puts s
            puts (s << "z" << 65)
            def arg; puts "argument evaluated"; "X"; end
            begin; s.<<(arg,arg); rescue ArgumentError=>e;puts e.message;end
            begin; s.<<; rescue ArgumentError=>e;puts e.message;end
            begin; s.concat(value: 1); rescue TypeError=>e;puts e.message;end
            class << s
              def concat(*values); "singleton concat"; end
              def <<(value); "singleton append"; end
            end
            puts s.concat("x"), s << "x"
            class String
              def concat(*values); "class concat"; end
              def <<(value); "class append"; end
            end
            puts "x".concat, "x" << 1
            class String
              private :concat
              private :<<
            end
            begin; "x".concat;rescue NoMethodError;puts "private concat";end
            begin; "x" << 1;rescue NoMethodError;puts "private append";end
            """;
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("a\naaa\naxaa\naxaazA\nargument evaluated\nargument evaluated\nwrong number of arguments (given 2, expected 1)\nwrong number of arguments (given 0, expected 1)\nno implicit conversion of Hash into String\nsingleton concat\nsingleton append\nclass concat\nclass append\nprivate concat\nprivate append\n", output.ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenOrderingAndSnapshotFields(bool json, bool optimize)
    {

        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using (var setup = runtime.PrepareBytecode("$hash = {\"\" => 1, \"\\xFF\\n\".b => 2, \"\\xFF\".force_encoding(\"US-ASCII\") => 3}", useJson: json))
            setup.Execute();
        var globals = Globals(runtime);
        var hash = Reference(globals["$hash"]!);
        var entries = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().ToArray();
        const string source = """
            class FrozenConversion
              def to_str; puts "coerced"; "x"; end
            end
            begin;$frozen.concat;rescue FrozenError=>e;puts e.message;end
            ["",nil,FrozenConversion.new,-1,65,55296,1267650600228229401496703205376].each do |value|
              begin;$frozen.concat(value);rescue FrozenError=>e;puts e.message;end
              begin;$frozen << value;rescue FrozenError=>e;puts e.message;rescue TypeError=>e;puts e.message;rescue RangeError=>e;puts e.message;end
            end
            begin;$frozen.concat("x",FrozenConversion.new);rescue FrozenError=>e;puts e.message;end
            begin;$frozen.<<;rescue ArgumentError=>e;puts e.message;end
            begin;$frozen.<<(FrozenConversion.new,1);rescue ArgumentError=>e;puts e.message;end
            puts $frozen.inspect, $frozen.length, $frozen.encoding.name
            """;

        using var script = runtime.PrepareBytecode(source, useJson: json);
        foreach (var entry in entries)
        {
            globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
            var value = Reference(globals["$frozen"]!);
            value.GetType().GetProperty("Length", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value);
            var fields = value.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var before = fields.Select(field => field.GetValue(value)).ToArray();
            script.Execute();
            Assert.Equal(before, fields.Select(field => field.GetValue(value)).ToArray());
        }
        Assert.Equal("can't modify frozen String: \"\"\ncan't modify frozen String: \"\"\ncan't modify frozen String: \"\"\ncan't modify frozen String: \"\"\nno implicit conversion of nil into String\ncan't modify frozen String: \"\"\ncoerced\ncan't modify frozen String: \"\"\ncan't modify frozen String: \"\"\n-1 out of char range\ncan't modify frozen String: \"\"\ncan't modify frozen String: \"\"\ncan't modify frozen String: \"\"\ninvalid codepoint 0xD800 in UTF-8\ncan't modify frozen String: \"\"\nbignum out of char range\ncan't modify frozen String: \"\"\nwrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\n\"\"\n0\nUTF-8\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\nno implicit conversion of nil into String\ncan't modify frozen String: \"\\xFF\\n\"\ncoerced\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\n-1 out of char range\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\n55296 out of char range\ncan't modify frozen String: \"\\xFF\\n\"\nbignum out of char range\ncan't modify frozen String: \"\\xFF\\n\"\nwrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\n\"\\xFF\\n\"\n2\nASCII-8BIT\ncan't modify frozen String: \"\\xFF\"\ncan't modify frozen String: \"\\xFF\"\ncan't modify frozen String: \"\\xFF\"\ncan't modify frozen String: \"\\xFF\"\nno implicit conversion of nil into String\ncan't modify frozen String: \"\\xFF\"\ncoerced\ncan't modify frozen String: \"\\xFF\"\ncan't modify frozen String: \"\\xFF\"\n-1 out of char range\ncan't modify frozen String: \"\\xFF\"\ncan't modify frozen String: \"\\xFF\"\ncan't modify frozen String: \"\\xFF\"\n55296 out of char range\ncan't modify frozen String: \"\\xFF\"\nbignum out of char range\ncan't modify frozen String: \"\\xFF\"\nwrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\n\"\\xFF\"\n1\nUS-ASCII\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NoArgumentConcatPreservesColdFields(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        using (var setup = runtime.PrepareBytecode("$cold = \"é😀\"", useJson: json))
            setup.Execute();
        var globals = Globals(runtime);
        var value = Reference(globals["$cold"]!);
        var fields = value.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var before = fields.Select(field => field.GetValue(value)).ToArray();
        Assert.Null(value.GetType().GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(value));
        using var script = runtime.PrepareBytecode("$result = $cold.concat { raise \"block called\" }", useJson: json);
        script.Execute();
        Assert.Same(value, Reference(globals["$result"]!));
        Assert.Equal(before, fields.Select(field => field.GetValue(value)).ToArray());
    }

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
