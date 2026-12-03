using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringRepeatTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RepeatsRawBytesPreservingEncodingAndSource(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "BINARY"].each do |encoding|
              ["", "ab", "\x00", "é😀", "\xFF", "\xC3", "\xA9", "\xA9\xC3"].each do |value|
                [0, 1, 2, 3, 5, 17].each do |count|
                  source = value.b.force_encoding(encoding)
                  before = [source.bytes, source.encoding.name, source.length, source.valid_encoding?, source.inspect]
                  binary = source.b
                  key = {source => 7}
                  result = source.*(count) { raise "block called" }
                  puts result.inspect, result.encoding.name, result.length, result.bytesize, result.valid_encoding?, result.class
                  puts before == [source.bytes, source.encoding.name, source.length, source.valid_encoding?, source.inspect]
                  source << "S"
                  saved = result.inspect
                  result << "R"
                  puts binary.bytes == value.bytes, result.inspect == saved, key[value.b.force_encoding(encoding)]
                end
              end
            end
            s = "\xA9\xC3"
            r = s * 2
            puts s.valid_encoding?, r.inspect, r.length, r.valid_encoding?
            """;
        // CRuby 3.3.5 baseline; 3.4.11 differs only in long quote spelling.
        const string expected = "\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ab\"\nUTF-8\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"abab\"\nUTF-8\n4\n4\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababab\"\nUTF-8\n6\n6\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababababab\"\nUTF-8\n10\n10\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababababababababababababababababab\"\nUTF-8\n34\n34\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\u0000\"\nUTF-8\n1\n1\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\u0000\\u0000\"\nUTF-8\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\u0000\\u0000\\u0000\"\nUTF-8\n3\n3\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\u0000\\u0000\\u0000\\u0000\\u0000\"\nUTF-8\n5\n5\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\\u0000\"\nUTF-8\n17\n17\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"é😀\"\nUTF-8\n2\n6\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"é😀é😀\"\nUTF-8\n4\n12\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"é😀é😀é😀\"\nUTF-8\n6\n18\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"é😀é😀é😀é😀é😀\"\nUTF-8\n10\n30\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"é😀é😀é😀é😀é😀é😀é😀é😀é😀é😀é😀é😀é😀é😀é😀é😀é😀\"\nUTF-8\n34\n102\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\"\nUTF-8\n1\n1\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\"\nUTF-8\n2\n2\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\"\nUTF-8\n3\n3\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\\xFF\\xFF\"\nUTF-8\n5\n5\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\"\nUTF-8\n17\n17\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\"\nUTF-8\n1\n1\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\"\nUTF-8\n2\n2\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\"\nUTF-8\n3\n3\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\\xC3\\xC3\"\nUTF-8\n5\n5\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\"\nUTF-8\n17\n17\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\"\nUTF-8\n1\n1\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\"\nUTF-8\n2\n2\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\"\nUTF-8\n3\n3\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\\xA9\\xA9\"\nUTF-8\n5\n5\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\"\nUTF-8\n17\n17\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUTF-8\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\"\nUTF-8\n2\n2\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9é\\xC3\"\nUTF-8\n3\n4\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9éé\\xC3\"\nUTF-8\n4\n6\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9éééé\\xC3\"\nUTF-8\n6\n10\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9éééééééééééééééé\\xC3\"\nUTF-8\n18\n34\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ab\"\nUS-ASCII\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"abab\"\nUS-ASCII\n4\n4\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababab\"\nUS-ASCII\n6\n6\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababababab\"\nUS-ASCII\n10\n10\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababababababababababababababababab\"\nUS-ASCII\n34\n34\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\"\nUS-ASCII\n1\n1\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\\x00\"\nUS-ASCII\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\\x00\\x00\"\nUS-ASCII\n3\n3\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\\x00\\x00\\x00\\x00\"\nUS-ASCII\n5\n5\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\"\nUS-ASCII\n17\n17\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nUS-ASCII\n6\n6\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nUS-ASCII\n12\n12\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nUS-ASCII\n18\n18\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nUS-ASCII\n30\n30\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nUS-ASCII\n102\n102\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\"\nUS-ASCII\n1\n1\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\"\nUS-ASCII\n2\n2\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\"\nUS-ASCII\n3\n3\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\\xFF\\xFF\"\nUS-ASCII\n5\n5\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\"\nUS-ASCII\n17\n17\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\"\nUS-ASCII\n1\n1\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\"\nUS-ASCII\n2\n2\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\"\nUS-ASCII\n3\n3\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\\xC3\\xC3\"\nUS-ASCII\n5\n5\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\"\nUS-ASCII\n17\n17\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\"\nUS-ASCII\n1\n1\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\"\nUS-ASCII\n2\n2\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\"\nUS-ASCII\n3\n3\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\\xA9\\xA9\"\nUS-ASCII\n5\n5\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\"\nUS-ASCII\n17\n17\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nUS-ASCII\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\"\nUS-ASCII\n2\n2\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\\xA9\\xC3\"\nUS-ASCII\n4\n4\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\"\nUS-ASCII\n6\n6\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\"\nUS-ASCII\n10\n10\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\"\nUS-ASCII\n34\n34\nfalse\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ab\"\nASCII-8BIT\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"abab\"\nASCII-8BIT\n4\n4\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababab\"\nASCII-8BIT\n6\n6\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababababab\"\nASCII-8BIT\n10\n10\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"ababababababababababababababababab\"\nASCII-8BIT\n34\n34\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\"\nASCII-8BIT\n1\n1\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\\x00\"\nASCII-8BIT\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\\x00\\x00\"\nASCII-8BIT\n3\n3\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\\x00\\x00\\x00\\x00\"\nASCII-8BIT\n5\n5\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\\x00\"\nASCII-8BIT\n17\n17\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nASCII-8BIT\n6\n6\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nASCII-8BIT\n12\n12\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nASCII-8BIT\n18\n18\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nASCII-8BIT\n30\n30\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xC3\\xA9\\xF0\\x9F\\x98\\x80\"\nASCII-8BIT\n102\n102\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\"\nASCII-8BIT\n1\n1\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\"\nASCII-8BIT\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\"\nASCII-8BIT\n3\n3\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\\xFF\\xFF\"\nASCII-8BIT\n5\n5\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\\xFF\"\nASCII-8BIT\n17\n17\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\"\nASCII-8BIT\n1\n1\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\"\nASCII-8BIT\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\"\nASCII-8BIT\n3\n3\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\\xC3\\xC3\"\nASCII-8BIT\n5\n5\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\\xC3\"\nASCII-8BIT\n17\n17\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\"\nASCII-8BIT\n1\n1\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\"\nASCII-8BIT\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\"\nASCII-8BIT\n3\n3\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\\xA9\\xA9\"\nASCII-8BIT\n5\n5\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\\xA9\"\nASCII-8BIT\n17\n17\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\"\nASCII-8BIT\n0\n0\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\"\nASCII-8BIT\n2\n2\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\\xA9\\xC3\"\nASCII-8BIT\n4\n4\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\"\nASCII-8BIT\n6\n6\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\"\nASCII-8BIT\n10\n10\ntrue\nString\ntrue\ntrue\nfalse\n7\n\"\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\\xA9\\xC3\"\nASCII-8BIT\n34\n34\ntrue\nString\ntrue\ntrue\nfalse\n7\nfalse\n\"\\xA9é\\xC3\"\n3\nfalse\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Definitions persist: callbacks/overrides fixtures run only once.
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
    public void ConvertsCountBeforeReadingCurrentReceiverAndChecksRange(bool json, bool optimize)
    {
        const string source = """
            class RepeatCount
              def initialize(value); @value = value; end
              def to_int
                puts "to_int"
                $source.replace("\xA9\xC3").force_encoding("US-ASCII")
                @value
              end
              private :to_int
            end
            $source = "before"
            puts ($source * RepeatCount.new(2)).inspect, $source.encoding.name
            class RepeatClear
              def to_int; $source.clear.force_encoding("BINARY"); 9223372036854775807; end
            end
            puts ($source * RepeatClear.new).inspect, $source.encoding.name
            class RepeatZero
              def to_int; $source.replace("zero").force_encoding("UTF-8"); 0; end
            end
            puts ($source * RepeatZero.new).inspect, $source, $source.encoding.name
            class RepeatNegative
              def to_int; $source.replace("negative"); -1; end
            end
            begin; $source * RepeatNegative.new; rescue ArgumentError => e; puts e.message, $source; end
            class RepeatRaise
              def to_int; $source.replace("effects"); raise "failed"; end
            end
            begin; $source * RepeatRaise.new; rescue RuntimeError => e; puts e.message, $source; end
            class RepeatBad
              def to_int; $source.replace("bad"); 2.0; end
            end
            begin; $source * RepeatBad.new; rescue TypeError => e; puts e.message, $source; end
            class RepeatOnly
              def to_s; raise "to_s called"; end
              def to_str; raise "to_str called"; end
            end
            [nil, true, false, "2", :x, [], {}, Object.new, RepeatOnly.new].each do |count|
              begin; "a" * count; rescue TypeError => e; puts e.class, e.message; end
            end
            [-2, -1, -1.5, -0.5, 0.9, 1.9, 2.9, 4611686018427387904, 9223372036854775807, 9223372036854775808, -9223372036854775808, -9223372036854775809, 1.0e100, -1.0e100, 1.0/0.0, -1.0/0.0, 0.0/0.0, 9223372036854775808.0, -9223372036854775808.0].each do |count|
              ["", "ab"].each do |s|
                begin; puts (s * count).inspect; rescue ArgumentError, RangeError => e; puts e.class, e.message; end
              end
            end
            class RepeatHuge
              def to_int; puts "huge conversion"; 9223372036854775808; end
            end
            begin; "" * RepeatHuge.new; rescue RangeError => e; puts e.message; end
            class Float
              def to_int; raise "Float override called"; end
            end
            class Integer
              def to_int; raise "Integer override called"; end
            end
            puts "a" * 2.9, "a" * 2
            """;
        // CRuby 3.3.5 baseline; 3.4.11 differs only in long quote spelling.
        const string expected = "to_int\n\"\\xA9\\xC3\\xA9\\xC3\"\nUS-ASCII\n\"\"\nASCII-8BIT\n\"\"\nzero\nUTF-8\nnegative argument\nnegative\nfailed\neffects\ncan't convert RepeatBad to Integer (RepeatBad#to_int gives Float)\nbad\nTypeError\nno implicit conversion from nil to integer\nTypeError\nno implicit conversion of true into Integer\nTypeError\nno implicit conversion of false into Integer\nTypeError\nno implicit conversion of String into Integer\nTypeError\nno implicit conversion of Symbol into Integer\nTypeError\nno implicit conversion of Array into Integer\nTypeError\nno implicit conversion of Hash into Integer\nTypeError\nno implicit conversion of Object into Integer\nTypeError\nno implicit conversion of RepeatOnly into Integer\nArgumentError\nnegative argument\nArgumentError\nnegative argument\nArgumentError\nnegative argument\nArgumentError\nnegative argument\nArgumentError\nnegative argument\nArgumentError\nnegative argument\n\"\"\n\"\"\n\"\"\n\"\"\n\"\"\n\"ab\"\n\"\"\n\"abab\"\n\"\"\nArgumentError\nargument too big\n\"\"\nArgumentError\nargument too big\nRangeError\nbignum too big to convert into `long'\nRangeError\nbignum too big to convert into `long'\nArgumentError\nnegative argument\nArgumentError\nnegative argument\nRangeError\nbignum too big to convert into `long'\nRangeError\nbignum too big to convert into `long'\nRangeError\nfloat 1e+100 out of range of integer\nRangeError\nfloat 1e+100 out of range of integer\nRangeError\nfloat -1e+100 out of range of integer\nRangeError\nfloat -1e+100 out of range of integer\nRangeError\nfloat Inf out of range of integer\nRangeError\nfloat Inf out of range of integer\nRangeError\nfloat -Inf out of range of integer\nRangeError\nfloat -Inf out of range of integer\nRangeError\nfloat NaN out of range of integer\nRangeError\nfloat NaN out of range of integer\nRangeError\nfloat 9.223372037e+18 out of range of integer\nRangeError\nfloat 9.223372037e+18 out of range of integer\nArgumentError\nnegative argument\nArgumentError\nnegative argument\nhuge conversion\nbignum too big to convert into `long'\naa\naa\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Definitions persist: callbacks/overrides fixtures run only once.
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
    public void ChecksArityAndOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class RepeatArity
              def to_int; raise "conversion called"; end
            end
            def repeat_argument(s)
              puts "argument evaluated"
              s.replace("changed")
              RepeatArity.new
            end
            s = "a"
            begin; s.*; rescue ArgumentError => e; puts e.message; end
            begin; s.*(repeat_argument(s), 1); rescue ArgumentError => e; puts e.message; end
            puts s
            begin; s.*(value: 1); rescue TypeError => e; puts e.message; end
            class << s
              def *(count); puts count; "singleton"; end
            end
            puts s * 2
            class String
              def *(count); "class override"; end
            end
            puts "a" * 3
            class String
              private :*
            end
            begin; "a" * 1; rescue NoMethodError; puts "private repeat"; end
            """;
        // CRuby 3.3.5 baseline; 3.4.11 differs only in long quote spelling.
        const string expected = "wrong number of arguments (given 0, expected 1)\nargument evaluated\nwrong number of arguments (given 2, expected 1)\nchanged\nno implicit conversion of Hash into Integer\n2\nsingleton\nclass override\nprivate repeat\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Definitions persist: callbacks/overrides fixtures run only once.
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
    public void CopiesLogicalBytesIntoFreshMutableBaseStrings(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Text(string name) => Reference(globals[name]!);
        object Backing(string name) => Text(name).GetType().GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(Text(name))!;
        byte[] Buffer(string name) => (byte[])Backing(name).GetType().GetProperty("Bytes")!.GetValue(Backing(name))!;
        Run("$source=\"\"; $source << \"a\"; class << $source; def marker; 1; end; end");
        var source = Buffer("$source");
        Array.Fill(source, (byte)255, 1, source.Length - 1);
        Run("$zero=$source*0; $one=$source*1; $many=$source*17");
        Assert.Same(source, Buffer("$source"));
        foreach (var (name, count) in new[] { ("$zero", 0), ("$one", 1), ("$many", 17) })
        {
            var result = Text(name);
            Assert.NotSame(Text("$source"), result);
            Assert.Same(((RubyObject)Text("$source")).Class, ((RubyObject)result).Class);
            Assert.Same(Text("$source").GetType().GetProperty("Encoding")!.GetValue(Text("$source")), result.GetType().GetProperty("Encoding")!.GetValue(result));
            Assert.False((bool)result.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(result)!);
            Assert.Null(typeof(RubyObject).GetProperty("SingletonClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(result));
            Assert.Equal(Enumerable.Repeat((byte)97, count).ToArray(), Buffer(name));
        }
        Run("$one_copy=$one.b; $source_copy=$source.b; $many_hash={$many=>7}; $one << \"1\"; $source << \"S\"; $many << \"M\"; $zero << \"Z\"");
        Assert.Equal("a1", Text("$one").GetType().GetProperty("Value")!.GetValue(Text("$one")));
        Assert.Equal("a", Text("$one_copy").GetType().GetProperty("Value")!.GetValue(Text("$one_copy")));
        Assert.Equal("a", Text("$source_copy").GetType().GetProperty("Value")!.GetValue(Text("$source_copy")));
        Assert.Equal("aS", Text("$source").GetType().GetProperty("Value")!.GetValue(Text("$source")));
        Assert.Equal("Z", Text("$zero").GetType().GetProperty("Value")!.GetValue(Text("$zero")));
        Run("raise \"snapshot changed\" if $many_hash[\"aaaaaaaaaaaaaaaaa\"] != 7");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsFrozenSourceWithoutChangingWarmObservations(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        using (var setup = runtime.PrepareBytecode("$hash={\"é\"=>1}", useJson: json))
            setup.Execute();
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var hash = Reference(globals["$hash"]!);
        var entry = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().Single();
        globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
        var text = Reference(globals["$frozen"]!);
        text.GetType().GetProperty("Length", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(text);
        text.GetType().GetProperty("Value")!.GetValue(text);
        var fields = text.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var before = fields.Select(field => field.GetValue(text)).ToArray();
        using var script = runtime.PrepareBytecode("""
            $zero=$frozen*0
            $one=$frozen*1
            $many=$frozen*3
            $one.setbyte(1,170)
            $zero << "!"
            puts $zero, $one, $many, $frozen, $hash["é"]
            """, useJson: json);
        script.Execute();
        Assert.Equal("!\nê\nééé\né\n1\n", output.ToString());
        Assert.NotSame(text, Reference(globals["$one"]!));
        Assert.Equal(before, fields.Select(field => field.GetValue(text)).ToArray());
    }

    [Fact]
    public void RejectsHostArrayLimitWithoutAllocatingRequestedBuffer()
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output).PrepareBytecode($"""
            begin; "ab" * {Array.MaxLength / 2 + 1}; rescue ArgumentError => e; puts e.message; end
            begin; "a" * {Array.MaxLength + 1L}; rescue ArgumentError => e; puts e.message; end
            """);
        script.Execute();
        Assert.Equal("argument too big\nargument too big\n", output.ToString());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
