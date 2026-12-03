using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringStartWithTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesBytesAtCRubyRightBoundariesAcrossEncodings(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8","US-ASCII","BINARY"].each do |enc|
              ["", "abc", "é😀\x00", "\xFF", "\xC3", "\xC3x", "\xE1\x80", "\xE1\x80A", "\xED\xA0\x80", "\xF4\x90\x80\x80", "\x80\x80\x80", "\xC3\xA9\x80\x80\x80\x80"].each do |s|
                s.force_encoding(enc)
                before=[s.bytes,s.encoding,s.length,s.valid_encoding?,s.inspect]
                puts s.start_with?, s.start_with?("",nil), s.start_with?("zzzzzz",s)
                n=0
                while n <= s.bytesize
                  puts s.start_with?(s.byteslice(0,n))
                  n=n+1
                end
                puts before == [s.bytes,s.encoding,s.length,s.valid_encoding?,s.inspect]
              end
            end
            ["UTF-8","US-ASCII","BINARY"].each do |left|
              ["UTF-8","US-ASCII","BINARY"].each do |right|
                ["", "a", "é", "\xFF"].each do |s|
                  ["", "a", "é", "\xFFlong"].each do |p|
                    begin
                      puts s.force_encoding(left).start_with?(p.force_encoding(right))
                    rescue Encoding::CompatibilityError
                      puts "incompatible"
                    end
                  end
                end
              end
            end
            puts "abc".start_with?("ab") { raise "block called" }
            """;
        const string expected = "false\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\nfalse\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\nfalse\nfalse\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\nfalse\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\ntrue\nfalse\ntrue\nfalse\nfalse\nfalse\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\ntrue\nfalse\ntrue\nfalse\nfalse\nfalse\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nincompatible\nincompatible\ntrue\nfalse\nfalse\nfalse\ntrue\ntrue\nfalse\nfalse\ntrue\nfalse\ntrue\nfalse\ntrue\nfalse\nfalse\nfalse\ntrue\n";
        AssertRepeated(source, expected, json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ObservesCoercionOrderMutationsAndErrors(bool json, bool optimize)
    {
        const string source = """
            class Prefix
              def initialize(value, replacement, encoding)
                @value=value; @replacement=replacement; @encoding=encoding
              end
              def to_str
                puts "coerce"
                $s.replace(@replacement)
                $s.force_encoding(@encoding)
                @value
              end
              private :to_str
              def to_s; raise "to_s called"; end
            end
            class Explodes
              def to_str; $s.clear; raise "conversion failed"; end
            end
            $s="ab"
            puts $s.start_with?(Prefix.new("long","longer","UTF-8")), $s
            $s="longer"
            puts $s.start_with?(Prefix.new("long","a","UTF-8")), $s
            $s="ab"
            puts $s.start_with?(Prefix.new("no","x","BINARY"), Prefix.new("yes","yes!","UTF-8"),Explodes.new), $s.encoding.name
            $s="ab"
            puts $s.start_with?("a",Explodes.new), $s
            $s="ab"
            puts $s.start_with?("",Explodes.new)
            $s="ab"
            begin; $s.start_with?(Explodes.new); rescue RuntimeError=>e; puts e.message,$s.inspect; end
            $s="ab"
            begin; $s.start_with?(Prefix.new("é","é","BINARY")); rescue Encoding::CompatibilityError=>e; puts e.class,e.message; end
            $s="é"
            puts $s.start_with?(Prefix.new("\xC3".b,"é","BINARY")), $s.encoding.name
            $s="ab"
            class SelfPrefix
              def to_str; $s.replace("new"); $s; end
            end
            puts $s.start_with?(SelfPrefix.new),$s
            p="ab"
            class << p
              def to_str; raise "String to_str called"; end
            end
            puts "abc".start_with?(p)
            class Wrong
              def initialize(value); @value=value; end
              def to_str; @value; end
            end
            class StringOnly
              def to_s; "a"; end
            end
            [nil,true,false,1,1.2,:a,[],{},Object.new,StringOnly.new,Wrong.new(nil),Wrong.new(1)].each do |p|
              begin; "abc".start_with?(p); rescue TypeError=>e; puts e.class,e.message; end
            end
            begin; "é".start_with?("\xFFlong".b); rescue Encoding::CompatibilityError=>e; puts e.class,e.message; end
            begin; "abc".start_with?(prefix:"a"); rescue TypeError=>e; puts e.message; end
            def argument; puts "evaluated"; nil; end
            puts "abc".start_with?("a",argument)
            """;
        const string expected = "coerce\ntrue\nlonger\ncoerce\nfalse\na\ncoerce\ncoerce\ntrue\nUTF-8\ntrue\nab\ntrue\nconversion failed\n\"\"\ncoerce\nEncoding::CompatibilityError\nincompatible character encodings: ASCII-8BIT and UTF-8\ncoerce\ntrue\nASCII-8BIT\ntrue\nnew\ntrue\nTypeError\nno implicit conversion of nil into String\nTypeError\nno implicit conversion of true into String\nTypeError\nno implicit conversion of false into String\nTypeError\nno implicit conversion of Integer into String\nTypeError\nno implicit conversion of Float into String\nTypeError\nno implicit conversion of Symbol into String\nTypeError\nno implicit conversion of Array into String\nTypeError\nno implicit conversion of Hash into String\nTypeError\nno implicit conversion of Object into String\nTypeError\nno implicit conversion of StringOnly into String\nTypeError\ncan't convert Wrong to String (Wrong#to_str gives NilClass)\nTypeError\ncan't convert Wrong to String (Wrong#to_str gives Integer)\nEncoding::CompatibilityError\nincompatible character encodings: UTF-8 and ASCII-8BIT\nno implicit conversion of Hash into String\nevaluated\ntrue\n";
        AssertRepeated(source, expected, json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void UsesOrdinaryDispatchAndVisibility(bool json, bool optimize)
    {
        const string source = """
            s="abc"
            class << s
              def start_with?(*args); "singleton"; end
            end
            puts s.start_with?(nil)
            class String
              def start_with?(*args); "class override"; end
            end
            puts "abc".start_with?(nil)
            class String
              private :start_with?
            end
            begin; "abc".start_with?("a"); rescue NoMethodError; puts "private"; end
            """;
        const string expected = "singleton\nclass override\nprivate\n";
        AssertRepeated(source, expected, json, optimize, 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadsFrozenSourceWithoutChangingCachesOrSnapshots(bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using (var setup = runtime.PrepareBytecode("$hash = {\"é\" => 1}", useJson: json))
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
            puts $frozen.start_with?, $frozen.start_with?("é"), $frozen.start_with?("\xC3"), $frozen.start_with?("", nil)
            puts $frozen.inspect, $hash["é"]
            """, useJson: json);
        script.Execute();
        Assert.Equal("false\ntrue\nfalse\ntrue\n\"é\"\n1\n", output.ToString());
        Assert.Equal(before, fields.Select(field => field.GetValue(text)).ToArray());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private static void AssertRepeated(string source, string expected, bool json, bool optimize, int repeats)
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
