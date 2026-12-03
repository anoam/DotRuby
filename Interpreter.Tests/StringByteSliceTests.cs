using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringByteSliceTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void SlicesRawBytesAndRangesPreservingEncodingAndSource(bool json, bool optimize)
    {
        const string source = """
            def show_slice(s,start,length)
              r = s.byteslice(start,length)
              puts r == nil ? "nil" : r.inspect
              if r != nil
                puts r.encoding == s.encoding
                r.force_encoding("BINARY")
                r.clear
              end
            end
            ["é😀\xFF\x00", "é😀\xFF\x00".b, "é😀\xFF\x00".force_encoding("US-ASCII"), "", "".b, "".force_encoding("US-ASCII")].each do |s|
              before = [s.bytes, s.encoding, s.length, s.valid_encoding?, s.inspect]
              copy = s.b
              hash = {s => 7}
              [-9, -8, -1, 0, 1, 7, 8, 9, 9223372036854775807, -9223372036854775808].each do |i|
                r = s.byteslice(i)
                puts r == nil ? "nil" : r.inspect
                if r != nil
                  puts r.encoding == s.encoding, r.valid_encoding?, r.length
                  r.clear
                end
              end
              show_slice(s,-9,1)
              show_slice(s,-8,2)
              show_slice(s,-1,2)
              show_slice(s,0,0)
              show_slice(s,0,-1)
              show_slice(s,1,2)
              show_slice(s,7,10)
              show_slice(s,8,0)
              show_slice(s,8,10)
              show_slice(s,9,0)
              show_slice(s,0,9223372036854775807)
              [(0..1),(0...1),(-2..-1),(8..8),(9..10),(-9..-1),(5..2),(..1),(...1),(1..),(1...), (nil..nil),
               (..-10), (0..9223372036854775807), (1..9223372036854775807), (..-9223372036854775808)].each do |range|
                r = s.byteslice(range)
                puts r == nil ? "nil" : r.inspect
                if r != nil
                  puts r.encoding == s.encoding
                  r.clear
                end
              end
              puts before == [s.bytes, s.encoding, s.length, s.valid_encoding?, s.inspect], copy.bytes == s.bytes, hash[s]
            end
            puts "é".byteslice(0.9).inspect, "é".byteslice(-1.9, 1.9).inspect
            puts "abc".byteslice(0,3) { raise "block called" }
            puts "abc".byteslice((..1.9)).inspect, "abc".byteslice((1.9..)).inspect
            """;
        const string expected = "nil\n\"\\xC3\"\ntrue\nfalse\n1\n\"\\u0000\"\ntrue\ntrue\n1\n\"\\xC3\"\ntrue\nfalse\n1\n\"\\xA9\"\ntrue\nfalse\n1\n\"\\u0000\"\ntrue\ntrue\n1\nnil\nnil\nnil\nnil\nnil\n\"é\"\ntrue\n\"\\u0000\"\ntrue\n\"\"\ntrue\nnil\n\"\\xA9\\xF0\"\ntrue\n\"\\u0000\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\n\"é😀\\xFF\\u0000\"\ntrue\n\"é\"\ntrue\n\"\\xC3\"\ntrue\n\"\\xFF\\u0000\"\ntrue\n\"\"\ntrue\nnil\nnil\n\"\"\ntrue\n\"é\"\ntrue\n\"\\xC3\"\ntrue\n\"\\xA9😀\\xFF\\u0000\"\ntrue\n\"\\xA9😀\\xFF\\u0000\"\ntrue\n\"é😀\\xFF\\u0000\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\n\"\\xA9😀\\xFF\\u0000\"\ntrue\n\"\"\ntrue\ntrue\ntrue\n7\nnil\n\"\\xC3\"\ntrue\ntrue\n1\n\"\\x00\"\ntrue\ntrue\n1\n\"\\xC3\"\ntrue\ntrue\n1\n\"\\xA9\"\ntrue\ntrue\n1\n\"\\x00\"\ntrue\ntrue\n1\nnil\nnil\nnil\nnil\nnil\n\"\\xC3\\xA9\"\ntrue\n\"\\x00\"\ntrue\n\"\"\ntrue\nnil\n\"\\xA9\\xF0\"\ntrue\n\"\\x00\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\\xC3\\xA9\"\ntrue\n\"\\xC3\"\ntrue\n\"\\xFF\\x00\"\ntrue\n\"\"\ntrue\nnil\nnil\n\"\"\ntrue\n\"\\xC3\\xA9\"\ntrue\n\"\\xC3\"\ntrue\n\"\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\n\"\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\"\ntrue\ntrue\ntrue\n7\nnil\n\"\\xC3\"\ntrue\nfalse\n1\n\"\\x00\"\ntrue\ntrue\n1\n\"\\xC3\"\ntrue\nfalse\n1\n\"\\xA9\"\ntrue\nfalse\n1\n\"\\x00\"\ntrue\ntrue\n1\nnil\nnil\nnil\nnil\nnil\n\"\\xC3\\xA9\"\ntrue\n\"\\x00\"\ntrue\n\"\"\ntrue\nnil\n\"\\xA9\\xF0\"\ntrue\n\"\\x00\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\\xC3\\xA9\"\ntrue\n\"\\xC3\"\ntrue\n\"\\xFF\\x00\"\ntrue\n\"\"\ntrue\nnil\nnil\n\"\"\ntrue\n\"\\xC3\\xA9\"\ntrue\n\"\\xC3\"\ntrue\n\"\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\\xC3\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\n\"\\xA9\\xF0\\x9F\\x98\\x80\\xFF\\x00\"\ntrue\n\"\"\ntrue\ntrue\ntrue\n7\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\nnil\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\n\"\"\ntrue\ntrue\ntrue\n7\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\nnil\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\n\"\"\ntrue\ntrue\ntrue\n7\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\nnil\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\nnil\nnil\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\nnil\nnil\n\"\"\ntrue\n\"\"\ntrue\n\"\"\ntrue\nnil\n\"\"\ntrue\ntrue\ntrue\n7\n\"\\xC3\"\n\"\\xA9\"\nabc\n\"ab\"\n\"bc\"\n";
        AssertRepeated(source, expected, json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ObservesCoercionSequenceAndReceiverChanges(bool json, bool optimize)
    {
        const string source = """
            def show(value); value == nil ? "nil" : value.inspect; end
            class Index
              def initialize(n, action); @n=n; @action=action; end
              def to_int
                puts @action
                $target.replace(@action)
                $target.force_encoding("BINARY")
                @n
              end
              private :to_int
              def to_i; raise "to_i called"; end
              def <=>(other); 0; end
            end
            $target = "ab"
            puts show($target.byteslice(Index.new(-1,"abcdef"))), $target.encoding.name
            $target = "ab"
            puts show($target.byteslice(Index.new(-1,"abcdef"), Index.new(3,"XYZ")))
            $target = "ab"
            puts show($target.byteslice((Index.new(-1,"abcdef")..Index.new(-1,"XYZ"))))
            $target = "ab"
            puts show($target.byteslice((Index.new(0,"abcdef")..Index.new(-1,"XYZ"))))
            $target = "ab"
            puts show($target.byteslice((Index.new(4,"abcdef")..Index.new(5,"XYZ"))))
            $target = "ab"
            puts show($target.byteslice((Index.new(-1,"abcdef")..)))
            $target = "ab"
            puts show($target.byteslice((..Index.new(-1,"XYZ"))))
            $target = "ab"
            puts show($target.byteslice(Index.new(999,"first"), Index.new(-1,"second")))
            class Explodes
              def to_int
                $target.clear
                raise "conversion failed"
              end
            end
            $target = "ab"
            begin; $target.byteslice(Explodes.new); rescue RuntimeError => e; puts e.message, $target.inspect; end
            class Wrong
              def to_int; puts "wrong conversion"; 1.0; end
            end
            $target = "ab"
            begin; $target.byteslice(Wrong.new, Index.new(1,"never")); rescue TypeError => e; puts e.message; end
            """;
        const string expected = "abcdef\n\"f\"\nASCII-8BIT\nabcdef\nXYZ\n\"Z\"\nabcdef\nXYZ\n\"Y\"\nabcdef\nXYZ\n\"XY\"\nabcdef\nXYZ\nnil\nabcdef\n\"b\"\nXYZ\n\"XY\"\nfirst\nsecond\nnil\nconversion failed\n\"\"\nwrong conversion\ncan't convert Wrong to Integer (Wrong#to_int gives Float)\n";
        AssertRepeated(source, expected, json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReportsConversionOverflowAndArityErrors(bool json, bool optimize)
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
            [nil,true,false,"0",:a,Object.new,Wrong.new,IntOnly.new,Huge.new,9223372036854775808,-9223372036854775809,
             9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |a|
              begin; "abc".byteslice(a); rescue TypeError,RangeError => e; puts e.class,e.message; end
              begin; "abc".byteslice(999,a); rescue TypeError,RangeError => e; puts e.class,e.message; end
            end
            [("a".."z"), (.."z"), (9223372036854775808..), (..9223372036854775808)].each do |a|
              begin; "abc".byteslice(a); rescue TypeError,RangeError => e; puts e.class,e.message; end
            end
            begin; "abc".byteslice; rescue ArgumentError => e; puts e.message; end
            begin; "abc".byteslice(Object.new, 1, 2); rescue ArgumentError => e; puts e.message; end
            begin; "abc".byteslice(index:0); rescue TypeError => e; puts e.message; end
            """;
        const string expected = "TypeError\nno implicit conversion from nil to integer\nTypeError\nno implicit conversion from nil to integer\nTypeError\nno implicit conversion of true into Integer\nTypeError\nno implicit conversion of true into Integer\nTypeError\nno implicit conversion of false into Integer\nTypeError\nno implicit conversion of false into Integer\nTypeError\nno implicit conversion of String into Integer\nTypeError\nno implicit conversion of String into Integer\nTypeError\nno implicit conversion of Symbol into Integer\nTypeError\nno implicit conversion of Symbol into Integer\nTypeError\nno implicit conversion of Object into Integer\nTypeError\nno implicit conversion of Object into Integer\nTypeError\ncan't convert Wrong to Integer (Wrong#to_int gives Float)\nTypeError\ncan't convert Wrong to Integer (Wrong#to_int gives Float)\nTypeError\nno implicit conversion of IntOnly into Integer\nTypeError\nno implicit conversion of IntOnly into Integer\nRangeError\nbignum too big to convert into `long'\nRangeError\nbignum too big to convert into `long'\nRangeError\nbignum too big to convert into `long'\nRangeError\nbignum too big to convert into `long'\nRangeError\nbignum too big to convert into `long'\nRangeError\nbignum too big to convert into `long'\nRangeError\nfloat 9.223372037e+18 out of range of integer\nRangeError\nfloat 9.223372037e+18 out of range of integer\nRangeError\nfloat 1e+100 out of range of integer\nRangeError\nfloat 1e+100 out of range of integer\nRangeError\nfloat -1e+100 out of range of integer\nRangeError\nfloat -1e+100 out of range of integer\nRangeError\nfloat Inf out of range of integer\nRangeError\nfloat Inf out of range of integer\nRangeError\nfloat -Inf out of range of integer\nRangeError\nfloat -Inf out of range of integer\nRangeError\nfloat NaN out of range of integer\nRangeError\nfloat NaN out of range of integer\nTypeError\nno implicit conversion of String into Integer\nTypeError\nno implicit conversion of String into Integer\nRangeError\nbignum too big to convert into `long'\nRangeError\nbignum too big to convert into `long'\nwrong number of arguments (given 0, expected 1..2)\nwrong number of arguments (given 3, expected 1..2)\nno implicit conversion of Hash into Integer\n";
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
            s = "abc"
            class << s
              def byteslice(a); a; end
            end
            puts s.byteslice("singleton override")
            class String
              def byteslice(a,b=1); puts "class override"; a; end
            end
            puts "abc".byteslice("argument", 2)
            class String
              private :byteslice
            end
            begin; "abc".byteslice(0); rescue NoMethodError; puts "private byteslice"; end
            """;
        const string expected = "singleton override\nclass override\nargument\nprivate byteslice\n";
        AssertRepeated(source, expected, json, optimize, 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenSourceAndCachesRemainUnchangedWhileResultIsIndependent(bool json, bool optimize)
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
            $slice = $frozen.byteslice(0,2)
            puts $slice.encoding.name, $slice.inspect
            $slice.setbyte(1,170)
            puts $slice.inspect, $frozen.inspect, $hash["é"]
            puts $frozen.byteslice(2,0).inspect, $frozen.byteslice(2) == nil
            """, useJson: json);
        script.Execute();
        Assert.NotSame(text, Reference(globals["$slice"]!));
        Assert.Equal("UTF-8\n\"é\"\n\"ê\"\n\"é\"\n1\n\"\"\ntrue\n", output.ToString());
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
