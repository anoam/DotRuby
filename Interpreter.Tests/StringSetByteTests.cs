using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringSetByteTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WritesRawBytesAcrossEncodingsAndInvalidatesCachesWithoutChangingSnapshots(bool json, bool optimize)
    {
        const string source = """
            ["é😀\xFF\x00", "é😀\xFF\x00".b, "é😀\xFF\x00".force_encoding("US-ASCII")].each do |s|
              original = "é😀\xFF\x00".force_encoding(s.encoding)
              copy = s.b
              hash = {s => 7}
              other = s
              puts s.length, s.inspect
              puts s.setbyte(0, 65), s.setbyte(-1, -1) { raise "block called" }
              puts other.bytes, s.bytesize, s.length, s.valid_encoding?, s.encoding.name
              puts copy.bytes == original.bytes, hash[original], hash[s] == nil
              s.setbyte(0, 195)
              s.setbyte(-1, 0)
              puts s == original, hash[s]
            end
            s = "é"
            puts s, s.length
            s.setbyte(1, 170)
            puts s, s.length, s.valid_encoding?
            s.setbyte(0, 65)
            puts s.inspect, s.length, s.valid_encoding?
            s.setbyte(1, 66)
            puts s, s.length, s.valid_encoding?
            """;
        AssertRepeated(source, ExpectedBytes, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ValueConversionUsesArbitraryIntegerModuloAndReturnsOriginalArgument(bool json, bool optimize)
    {
        const string source = """
            class Value
              def to_int; puts "value"; 9223372036854775809; end
              private :to_int
              def to_i; raise "to_i called"; end
              def marker; "original"; end
            end
            s = "x"
            [0, 255, 256, -1, 257, 2147483648, -2147483649, 4294967296,
             9223372036854775808, -9223372036854775809, 1e100, -1e100, 1.9, -1.9].each do |v|
              puts s.setbyte(0, v) == v, s.getbyte(0)
            end
            puts s.setbyte(0, Value.new).marker, s.getbyte(0)
            class Float
              def to_int; puts "float callback"; 259; end
            end
            puts s.setbyte(0, 1.5), s.getbyte(0)
            class Integer
              def to_int; raise "integer callback"; end
            end
            puts s.setbyte(0, 257), s.getbyte(0)
            class String
              def setbyte(index, value); value; end
            end
            puts s.setbyte(nil, "override")
            """;
        AssertRepeated(source, ExpectedValues, json, optimize, repeats: 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ChecksIndexBeforeValueAndKeepsCallbackMutationsAndOriginalOffset(bool json, bool optimize)
    {
        const string source = """
            class Index
              def to_int
                puts "index"
                $target.chomp!("=")
                -1
              end
              private :to_int
            end
            class Value
              def to_int
                puts "value"
                $target.chomp!("=")
                $target.force_encoding("BINARY")
                255
              end
            end
            $target = "a=="
            puts $target.length, $target.inspect
            $target.setbyte(Index.new, Value.new)
            puts $target.bytes, $target.encoding.name, $target.length
            [0, 1, -1, -2].each do |i|
              $target = "a="
              $target.setbyte(i, Value.new)
              puts $target.bytes, $target.length
            end
            class Explodes
              def to_int
                $target.chomp!("=")
                raise "value failed"
              end
            end
            $target = "a="
            begin
              $target.setbyte(0, Explodes.new)
            rescue RuntimeError => e
              puts e.message, $target
            end
            begin
              $target.setbyte(1, Explodes.new)
            rescue IndexError => e
              puts e.message, $target
            end
            """;
        AssertRepeated(source, ExpectedCallbacks, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReportsArityIndexTypeRangeAndFloatDomainErrors(bool json, bool optimize)
    {
        const string source = """
            class Wrong
              def to_int; 1.0; end
            end
            class IntOnly
              def to_i; 0; end
            end
            [nil, true, false, "0", :a, Object.new, Wrong.new, IntOnly.new,
             9223372036854775808, -9223372036854775809, 9.223372036854776e18,
             1e100, 1.0 / 0.0].each do |i|
              begin
                "x".setbyte(i, nil)
              rescue TypeError, RangeError => e
                puts e.message
              end
            end
            [nil, true, false, "0", :a, Object.new, Wrong.new, IntOnly.new].each do |v|
              begin
                "x".setbyte(0, v)
              rescue TypeError => e
                puts e.message
              end
            end
            [1.0 / 0.0, -1.0 / 0.0, 0.0 / 0.0].each do |v|
              begin
                "x".setbyte(0, v)
              rescue FloatDomainError => e
                puts e.message
              end
            end
            [2, -3, 9223372036854775807, -9223372036854775808].each do |i|
              begin
                "é".setbyte(i, nil)
              rescue IndexError => e
                puts e.message
              end
            end
            begin
              "".setbyte(0, nil)
            rescue IndexError => e
              puts e.message
            end
            begin
              "x".setbyte
            rescue ArgumentError => e
              puts e.message
            end
            begin
              "x".setbyte(Object.new)
            rescue ArgumentError => e
              puts e.message
            end
            begin
              "x".setbyte(Object.new, Object.new, 1)
            rescue ArgumentError => e
              puts e.message
            end
            begin
              "x".setbyte(0, value: 1)
            rescue TypeError => e
              puts e.message
            end
            """;
        AssertRepeated(source, ExpectedErrors, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenSnapshotChecksConversionsBeforeFrozenErrorAndPreservesFields(bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using (var setup = runtime.PrepareBytecode("$hash = {\"\\xFF\\n\".b => 1}", useJson: json))
            setup.Execute();
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var hash = globals["$hash"]!.GetType().GetProperty("Reference")!.GetValue(globals["$hash"])!;
        var entry = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().Single();
        globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
        var text = globals["$frozen"]!.GetType().GetProperty("Reference")!.GetValue(globals["$frozen"])!;
        var fields = text.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var before = fields.Select(field => field.GetValue(text)).ToArray();
        const string source = """
            class Index
              def to_int; puts "index"; -1; end
            end
            class Value
              def to_int; puts "value"; 10; end
            end
            begin
              $frozen.setbyte(Index.new, Value.new)
            rescue FrozenError => e
              puts e.message
            end
            begin
              $frozen.setbyte(0, 255)
            rescue FrozenError => e
              puts e.message
            end
            begin
              $frozen.setbyte(2, Value.new)
            rescue IndexError => e
              puts e.message
            end
            begin
              $frozen.setbyte(nil, Value.new)
            rescue TypeError => e
              puts e.message
            end
            begin
              $frozen.setbyte(0, nil)
            rescue TypeError => e
              puts e.message
            end
            begin
              $frozen.setbyte(Index.new)
            rescue ArgumentError => e
              puts e.message
            end
            puts $hash["\xFF\n".b]
            """;
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(ExpectedFrozen, output.ToString());
        Assert.Equal(before, fields.Select(field => field.GetValue(text)).ToArray());
    }

    private const string ExpectedBytes = "4\n\"é😀\\xFF\\u0000\"\n65\n-1\n65\n169\n240\n159\n152\n128\n255\n255\n8\n5\nfalse\nUTF-8\ntrue\n7\ntrue\ntrue\n7\n8\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\n65\n-1\n65\n169\n240\n159\n152\n128\n255\n255\n8\n8\ntrue\nASCII-8BIT\ntrue\n7\ntrue\ntrue\n7\n8\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\n65\n-1\n65\n169\n240\n159\n152\n128\n255\n255\n8\n8\nfalse\nUS-ASCII\ntrue\n7\ntrue\ntrue\n7\né\n1\nê\n1\ntrue\n\"A\\xAA\"\n2\nfalse\nAB\n2\ntrue\n";
    private const string ExpectedValues = "true\n0\ntrue\n255\ntrue\n0\ntrue\n255\ntrue\n1\ntrue\n0\ntrue\n255\ntrue\n0\ntrue\n0\ntrue\n255\ntrue\n0\ntrue\n0\ntrue\n1\ntrue\n255\nvalue\noriginal\n1\nfloat callback\n1.5\n3\n257\n1\noverride\n";
    private const string ExpectedCallbacks = "3\n\"a==\"\nindex\nvalue\n97\nASCII-8BIT\n1\nvalue\n255\n1\nvalue\n97\n1\nvalue\n97\n1\nvalue\n255\n1\nvalue failed\na\nindex 1 out of string\na\n";
    private const string ExpectedErrors = "no implicit conversion from nil to integer\nno implicit conversion of true into Integer\nno implicit conversion of false into Integer\nno implicit conversion of String into Integer\nno implicit conversion of Symbol into Integer\nno implicit conversion of Object into Integer\ncan't convert Wrong to Integer (Wrong#to_int gives Float)\nno implicit conversion of IntOnly into Integer\nbignum too big to convert into `long'\nbignum too big to convert into `long'\nfloat 9.223372037e+18 out of range of integer\nfloat 1e+100 out of range of integer\nfloat Inf out of range of integer\nno implicit conversion of nil into Integer\nno implicit conversion of true into Integer\nno implicit conversion of false into Integer\nno implicit conversion of String into Integer\nno implicit conversion of Symbol into Integer\nno implicit conversion of Object into Integer\ncan't convert Wrong to Integer (Wrong#to_int gives Float)\nno implicit conversion of IntOnly into Integer\nInfinity\n-Infinity\nNaN\nindex 2 out of string\nindex -3 out of string\nindex 9223372036854775807 out of string\nindex -9223372036854775808 out of string\nindex 0 out of string\nwrong number of arguments (given 0, expected 2)\nwrong number of arguments (given 1, expected 2)\nwrong number of arguments (given 3, expected 2)\nno implicit conversion of Hash into Integer\n";
    private const string ExpectedFrozen = "index\nvalue\ncan't modify frozen String: \"\\xFF\\n\"\ncan't modify frozen String: \"\\xFF\\n\"\nindex 2 out of string\nno implicit conversion from nil to integer\nno implicit conversion of nil into Integer\nwrong number of arguments (given 1, expected 2)\n1\n";

    private static void AssertRepeated(string source, string expected, bool json, bool optimize, int repeats = 2)
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null).PrepareBytecode(source, useJson: json);
        for (var run = 0; run < repeats; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expected, output.ToString());
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
