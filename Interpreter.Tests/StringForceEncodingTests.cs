using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringForceEncodingTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RetaggingPreservesIdentityBytesSnapshotsAndInvalidatesCachedObservations(bool json, bool optimize)
    {
        const string source = """
            value = "é😀"
            other = value
            binary = value.b
            hash = {value => 7}
            puts value, value.length
            bytes = value.bytes
            puts value.force_encoding(Encoding::US_ASCII) == other
            puts value.bytes == bytes, value.encoding.name, value.valid_encoding?, value.length
            puts other.encoding.name, binary.encoding.name, binary.valid_encoding?, binary.length
            puts hash["é😀"], hash[value] == nil, hash
            value.force_encoding("BINARY") { raise "block called" }
            puts value.bytes == bytes, value.encoding.name, value.valid_encoding?, value.length
            value.force_encoding("UTF-8")
            puts value, value.length, value.valid_encoding?, hash[value]
            invalid = "\xE2\x82"
            puts invalid.length, invalid.valid_encoding?
            invalid.force_encoding(Encoding::ASCII_8BIT)
            puts invalid.length, invalid.valid_encoding?
            invalid.force_encoding(Encoding::UTF_8)
            puts invalid.length, invalid.valid_encoding?
            empty = ""
            empty.force_encoding(Encoding::BINARY)
            puts empty.length, empty.valid_encoding?, empty.encoding.name
            """;
        const string expected = "é😀\n2\ntrue\ntrue\nUS-ASCII\nfalse\n6\nUS-ASCII\nASCII-8BIT\ntrue\n6\n" +
            "7\ntrue\n{\"é😀\"=>7}\ntrue\nASCII-8BIT\ntrue\n6\né😀\n2\ntrue\n7\n2\nfalse\n2\ntrue\n2\nfalse\n0\ntrue\nASCII-8BIT\n";
        AssertRepeated(source, expected, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NamesAliasesAndPrivateToStrUseTheSupportedEncodingObjects(bool json, bool optimize)
    {
        const string source = """
            class Name
              def to_str
                puts "coerced"
                "uS-aScIi".b
              end
              private :to_str
              def to_s; raise "unexpected to_s"; end
            end
            value = "\xFF"
            ["UTF-8", "utf-8", "CP65001", "cp65001", "external", "locale", "filesystem"].each do |name|
              value.force_encoding(name)
              puts value.encoding == Encoding::UTF_8, value.valid_encoding?
            end
            ["US-ASCII", "ASCII", "ascii", "ANSI_X3.4-1968", "ansi_x3.4-1968", "646"].each do |name|
              value.force_encoding(name)
              puts value.encoding == Encoding::US_ASCII, value.valid_encoding?
            end
            ["ASCII-8BIT", "ascii-8bit", "BINARY", "binary", "internal"].each do |name|
              value.force_encoding(name)
              puts value.encoding == Encoding::BINARY, value.valid_encoding?
            end
            result = value.force_encoding(Name.new)
            result.force_encoding(Encoding::BINARY)
            puts value.bytes, value.encoding.name
            """;
        AssertRepeated(source, string.Concat(Enumerable.Repeat("true\nfalse\n", 13)) +
            string.Concat(Enumerable.Repeat("true\ntrue\n", 5)) + "coerced\n255\nASCII-8BIT\n", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsLeaveTheReceiverUnchangedAndOverridesUseOrdinaryDispatch(bool json, bool optimize)
    {
        const string source = """
            class Wrong
              def to_str; 1; end
            end
            class Explodes
              def to_str; raise "coercion failed"; end
            end
            class UnknownName
              def to_str; puts "unknown to_str"; "BOGUS"; end
              def to_s; puts "unknown to_s"; "original label"; end
            end
            class DisplayExplodes
              def to_str; "BOGUS"; end
              def to_s; raise "display failed"; end
            end
            value = "é"
            [nil, true, 1, :UTF_8, Object.new, Wrong.new].each do |name|
              begin
                value.force_encoding(name)
              rescue TypeError => error
                puts error.message
              end
            end
            ["UTF8", "US_ASCII", "ASCII_8BIT", "no-such", "", "UTF-8\x00", "é"].each do |name|
              begin
                value.force_encoding(name)
              rescue ArgumentError => error
                puts error.message
              end
            end
            begin
              value.force_encoding(Explodes.new)
            rescue RuntimeError => error
              puts error.message
            end
            begin
              value.force_encoding(UnknownName.new)
            rescue ArgumentError => error
              puts error.message
            end
            begin
              value.force_encoding(DisplayExplodes.new)
            rescue RuntimeError => error
              puts error.message
            end
            begin
              value.force_encoding
            rescue ArgumentError => error
              puts error.message
            end
            begin
              value.force_encoding("UTF-8", "BINARY")
            rescue ArgumentError => error
              puts error.message
            end
            begin
              value.force_encoding(name: "UTF-8")
            rescue TypeError => error
              puts error.message
            end
            puts value, value.encoding.name
            class MutatingName
              def to_str
                $target.force_encoding("BINARY")
                "bad"
              end
            end
            $target = value
            begin
              value.force_encoding(MutatingName.new)
            rescue ArgumentError
              puts value.encoding.name
            end
            class String
              def force_encoding(name); name; end
            end
            puts value.force_encoding("overridden")
            """;
        const string expected = "no implicit conversion of nil into String\nno implicit conversion of true into String\n" +
            "no implicit conversion of Integer into String\nno implicit conversion of Symbol into String\n" +
            "no implicit conversion of Object into String\ncan't convert Wrong to String (Wrong#to_str gives Integer)\n" +
            "unknown encoding name - UTF8\nunknown encoding name - US_ASCII\nunknown encoding name - ASCII_8BIT\n" +
            "unknown encoding name - no-such\nunknown encoding name - \ninvalid encoding name (NUL byte)\nunknown encoding name - é\n" +
            "coercion failed\nunknown to_str\nunknown to_s\nunknown encoding name - original label\ndisplay failed\n" +
            "wrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\n" +
            "no implicit conversion of Hash into String\né\nUTF-8\nASCII-8BIT\noverridden\n";
        AssertRepeated(source, expected, json, optimize, repeats: 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenHashSnapshotRejectsEvenUnchangedTagsBeforeCoercion(bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using (var setup = runtime.PrepareBytecode("$hash = {\"\\xFF\\n\".b => 1}", useJson: json))
            setup.Execute();
        // Hash keys are the runtime's existing frozen Strings. No freeze/keys API
        // is added just to make that otherwise inaccessible object testable.
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var hashValue = globals["$hash"]!;
        var hash = hashValue.GetType().GetProperty("Reference")!.GetValue(hashValue)!;
        var entry = ((IEnumerable)hash.GetType().GetProperty("Entries")!.GetValue(hash)!).Cast<object>().Single();
        globals["$frozen"] = entry.GetType().GetField("Item1")!.GetValue(entry);
        const string source = """
            class Name
              def to_str; raise "coercion called"; end
            end
            [Encoding::BINARY, Encoding::UTF_8, "bad", Name.new, nil].each do |name|
              begin
                $frozen.force_encoding(name)
              rescue FrozenError => error
                puts error.message
              end
            end
            begin
              $frozen.force_encoding
            rescue ArgumentError => error
              puts error.message
            end
            puts $frozen.encoding.name, $frozen.bytes, $hash["\xFF\n".b]
            """;
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(string.Concat(Enumerable.Repeat("can't modify frozen String: \"\\xFF\\n\"\n", 5)) +
            "wrong number of arguments (given 0, expected 1)\nASCII-8BIT\n255\n10\n1\n", output.ToString());
    }

    private static void AssertRepeated(string source, string expected, bool json, bool optimize, int repeats = 2)
    {
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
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
