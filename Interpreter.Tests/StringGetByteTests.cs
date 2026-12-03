using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringGetByteTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadsRawBytesAcrossEncodingsAndBoundariesWithoutChangingObservations(bool json, bool optimize)
    {
        const string source = """
            ["é😀\xFF\x00", "é😀\xFF\x00".b, "é😀\xFF\x00".force_encoding("US-ASCII")].each do |s|
              before = [s.bytes, s.bytesize, s.length, s.encoding, s.valid_encoding?, s.inspect]
              copy = s.b
              hash = {s => 7}
              puts [s.getbyte(0), s.getbyte(1), s.getbyte(6), s.getbyte(7), s.getbyte(-1), s.getbyte(-8)]
              puts s.getbyte(8) == nil, s.getbyte(-9) == nil
              puts s.getbyte(9223372036854775807) == nil, s.getbyte(-9223372036854775808) == nil
              puts before == [s.bytes, s.bytesize, s.length, s.encoding, s.valid_encoding?, s.inspect]
              puts copy.bytes == s.bytes, hash[s]
            end
            puts "".getbyte(0) == nil, "".getbyte(-1) == nil
            puts "é".getbyte(0.9), "é".getbyte(-1.9)
            puts "é".getbyte(-9.223372036854776e18) == nil
            puts "x".getbyte(0) { raise "block called" }
            """;
        AssertRepeated(source, string.Concat(Enumerable.Repeat("195\n169\n255\n0\n0\n195\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\n7\n", 3)) +
            "true\ntrue\n195\n169\ntrue\n120\n", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CoercesOnceBeforeReadingReceiverAndUsesOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class Index
              def to_int
                puts "coerced"
                $target.chomp!("=")
                $target.force_encoding("BINARY")
                -1
              end
              private :to_int
              def to_i; raise "to_i called"; end
            end
            $target = "é="
            copy = $target.b
            hash = {$target => 7}
            puts $target.length, $target
            puts $target.getbyte(Index.new)
            puts $target.bytes, $target.length, $target.encoding.name, copy.bytes, hash["é="]
            class Explodes
              def to_int
                $target.chomp!("x")
                raise "index failed"
              end
            end
            $target = "ax"
            begin
              $target.getbyte(Explodes.new)
            rescue RuntimeError => e
              puts e.message, $target
            end
            class String
              def getbyte(index); index; end
            end
            puts "x".getbyte("override")
            """;
        AssertRepeated(source, "2\né=\ncoerced\n169\n195\n169\n2\nASCII-8BIT\n195\n169\n61\n7\nindex failed\na\noverride\n", json, optimize, repeats: 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReportsRubyConversionRangeAndArityErrors(bool json, bool optimize)
    {
        const string source = """
            class Wrong
              def to_int; 1.0; end
            end
            class Huge
              def to_int; 9223372036854775808; end
            end
            class IntOnly
              def to_i; 0; end
            end
            [nil, true, false, "0", :a, Object.new, Wrong.new, IntOnly.new, Huge.new,
             9223372036854775808, -9223372036854775809, 9.223372036854776e18,
             1e100, -1e100, 1.0 / 0.0, -1.0 / 0.0, 0.0 / 0.0].each do |i|
              begin
                "".getbyte(i)
              rescue TypeError, RangeError => e
                puts e.message
              end
            end
            begin
              "x".getbyte
            rescue ArgumentError => e
              puts e.message
            end
            begin
              "x".getbyte(Object.new, 1)
            rescue ArgumentError => e
              puts e.message
            end
            begin
              "x".getbyte(index: 0)
            rescue TypeError => e
              puts e.message
            end
            """;
        const string expected = "no implicit conversion from nil to integer\nno implicit conversion of true into Integer\n" +
            "no implicit conversion of false into Integer\nno implicit conversion of String into Integer\n" +
            "no implicit conversion of Symbol into Integer\nno implicit conversion of Object into Integer\n" +
            "can't convert Wrong to Integer (Wrong#to_int gives Float)\nno implicit conversion of IntOnly into Integer\n" +
            "bignum too big to convert into `long'\nbignum too big to convert into `long'\nbignum too big to convert into `long'\n" +
            "float 9.223372037e+18 out of range of integer\nfloat 1e+100 out of range of integer\nfloat -1e+100 out of range of integer\n" +
            "float Inf out of range of integer\nfloat -Inf out of range of integer\nfloat NaN out of range of integer\n" +
            "wrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\n" +
            "no implicit conversion of Hash into Integer\n";
        AssertRepeated(source, expected, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenHashKeyCanBeReadWithoutChangingSharedBackingOrCaches(bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using (var setup = runtime.PrepareBytecode("$hash = {\"é\" => 1}", useJson: json))
            setup.Execute();
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var hashValue = globals["$hash"]!;
        var hash = hashValue.GetType().GetProperty("Reference")!.GetValue(hashValue)!;
        var entry = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().Single();
        globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
        var text = globals["$frozen"]!.GetType().GetProperty("Reference")!.GetValue(globals["$frozen"])!;
        var fields = text.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var before = fields.Select(field => field.GetValue(text)).ToArray();
        using var script = runtime.PrepareBytecode("puts $frozen.getbyte(0), $frozen.getbyte(-1), $hash[\"é\"]", useJson: json);
        script.Execute();
        Assert.Equal("195\n169\n1\n", output.ToString());
        Assert.Equal(before, fields.Select(field => field.GetValue(text)).ToArray());
    }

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
