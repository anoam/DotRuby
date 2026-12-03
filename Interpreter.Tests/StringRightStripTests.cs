using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringRightStripTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WholeStringValidationWhitespaceAndMutationsMatchCruby(bool json, bool optimize)
    {
        const string source = """
            ["UTF-8", "US-ASCII", "ASCII-8BIT", "BINARY"].each do |enc|
             ["", "a", " abc ", "\x00", "abc\x00 \t\n\v\f\r", "x\x08", "x\x0E", "x\x1C", "x\x1F", "x\x7F", "x\x85", "é水😀", "\xFFé ", "\xFFa", "a\xFF", "x\u00A0 ", "x\u0085", "x\u1680", "x\u2000", "x\u2007", "x\u2028", "x\u2029", "x\u202F", "x\u205F", "x\u3000", "x\uFEFF", "\xFF", "\xFF ", "\x80", "\xC3", "\xE1\x80", "x\xE2\x82 ", "\xF0\x9F\x98", "\xC0\xAF", "\xED\xA0\x80", "\xF4\x90\x80\x80", "\xFF\xC3\xA9 ", "\xFF\x00 ", "a\x80", "\xC3\xA9\x80", "\r\x80\n", "\xFFa ", "é\x00é ", " \x00 \x00"].each do |raw|
              s=raw.b.force_encoding(enc);saved=s.b;h={s=>7};before=[s.bytes,s.encoding.name,s.length,s.valid_encoding?,s.inspect]
              begin
               r=s.rstrip {raise "block called"};second=s.rstrip
               puts r.inspect,r.encoding.name,r.length,r.valid_encoding?,r.class
               r << "Z";puts second.inspect,s.rstrip.inspect
              rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
              puts before==[s.bytes,s.encoding.name,s.length,s.valid_encoding?,s.inspect],saved.bytes==s.bytes,h[s]
              begin
               z=s.rstrip! {raise "block called"};puts z==nil,z==s
               unless z==nil;z << "Q";end
              rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
              puts s.inspect,s.encoding.name,s.length,s.valid_encoding?,saved.inspect,h[raw.b.force_encoding(enc)]
             end
            end
            s="";s << " é水😀 ";saved=s.b;h={s=>9};puts s.length,s.inspect
            puts s.rstrip.inspect;s.rstrip!;puts s.inspect,s.length,s.valid_encoding?,saved.inspect,h[" é水😀 "]
            s.setbyte(0,120);puts s.rstrip.inspect;s.setbyte(0,32);s.setbyte(1,255)
            begin;s.rstrip!;rescue Encoding::CompatibilityError=>e;puts e.message;end
            puts s.inspect;s.force_encoding("BINARY");puts s.rstrip.inspect,s.rstrip.encoding.name
            s.force_encoding("US-ASCII");begin;puts s.rstrip.inspect;rescue Encoding::CompatibilityError=>e;puts e.message;end;puts s.encoding.name
            s.replace("\0 \n");puts s.rstrip.inspect;s.rstrip!;puts s.rstrip! == nil
            s << " ";s << "\xC3";s << "\xA9";s.force_encoding("UTF-8");puts s.rstrip.inspect
            """;
        // Exact raw CRuby 3.3.5/3.4.11 stdout retained in r3m6 handoff.
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Prepared repeat retains definitions; override fixture runs once.
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("be5286ed15027c77eab7cebfdeec293cd9e28c2315ab46a5cbeb3a2e793d2750",
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ArityCallbacksAndOrdinaryDispatchMatchCruby(bool json, bool optimize)
    {
        const string source = """
            class Argument
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
            end
            def argument(s);puts "argument evaluated";s.replace(" é水");Argument.new;end
            s="";begin;s.rstrip(argument(s));rescue ArgumentError=>e;puts e.message;end
            begin;s.rstrip!(argument(s));rescue ArgumentError=>e;puts e.message;end
            ["", "x", "\xFF"].each do |value|
             begin;value.rstrip(Argument.new,nil);rescue ArgumentError=>e;puts e.message;end
             begin;value.rstrip!(Argument.new,nil);rescue ArgumentError=>e;puts e.message;end
             begin;value.rstrip(key: 1);rescue ArgumentError=>e;puts e.message;end
             begin;value.rstrip!(key: 1);rescue ArgumentError=>e;puts e.message;end
            end
            class << s
             def strip;raise "strip called";end
             def lstrip;raise "lstrip called";end
             def chop;raise "chop called";end
             def length;raise "length called";end
             def size;raise "size called";end
             def bytes;raise "bytes called";end
             def bytesize;raise "bytesize called";end
             def encoding;raise "encoding called";end
             def valid_encoding?;raise "validity called";end
             def to_str;raise "to_str called";end
             def to_s;raise "to_s called";end
             def marker;7;end
             def rstrip!;raise "bang called";end
            end
            r=s.rstrip;puts r.class,r.inspect
            begin;r.marker;rescue NoMethodError;puts "fresh singleton";end
            t="x ";class << t;def rstrip;raise "nonbang called";end;end
            puts t.rstrip!.inspect
            class << s;def rstrip(*args);"singleton";end;def rstrip!(*args);"bang singleton";end;end
            puts s.rstrip(nil),s.rstrip!(nil)
            class String;def rstrip(*args);"class";end;def rstrip!(*args);"bang class";end;end
            puts "a".rstrip(nil),"a".rstrip!(nil)
            class String;private :rstrip;private :rstrip!;end
            begin;"a".rstrip;rescue NoMethodError;puts "private";end
            begin;"a".rstrip!;rescue NoMethodError;puts "bang private";end
            puts s.rstrip,s.rstrip!
            """;
        // Exact raw CRuby 3.3.5/3.4.11 stdout retained in r3m6 handoff.
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        // Prepared repeat retains definitions; override fixture runs once.
        for (var run = 0; run < 1; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal("10580e799fac1e11b6b1cca613478aedbe84269312b864465a0aed06c8d7f9fc",
                Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesBorrowedStorageSnapshotsCachesAndSubclassIdentity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = Globals(runtime);
        Run("class RightStripSubclass < String;end;$subclass=RightStripSubclass;$seed=' é水😀 '");
        var type = Reference(globals["$seed"]!).GetType();
        var tag = type.GetProperty("Encoding")!.GetValue(Reference(globals["$seed"]!))!;
        var borrowed = Encoding.UTF8.GetBytes(" é水😀 ");
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tag.GetType(), typeof(byte[])], null)!;
        var source = constructor.Invoke([Reference(globals["$subclass"]!), tag, borrowed]);
        globals["$s"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$saved=$s.b;$hash={$s.to_s=>7};puts $s.length,$s.inspect;class << $s;def marker;7;end;end");
        Assert.Equal(" é水😀 ", type.GetProperty("Value")!.GetValue(source));
        Run("""
            $copy=$s.rstrip;$second=$s.rstrip;$result=$s.rstrip!
            puts $copy.class,$copy.inspect,$s.class,$s.inspect,$s.length,$s.valid_encoding?,$s.marker
            begin;$copy.marker;rescue NoMethodError;puts 'fresh singleton';end
            $result_saved=$copy.b;$result_hash={$copy=>9};$copy << '!';$s << 'Z'
            puts $copy.inspect,$s.inspect,$saved.inspect,$hash[' é水😀 '],$second.inspect,$result_saved.inspect,$result_hash[$second]
            """);
        Assert.Same(source, Reference(globals["$result"]!));
        Assert.NotSame(source, Reference(globals["$copy"]!));
        Assert.NotSame(Reference(globals["$copy"]!), Reference(globals["$second"]!));
        Assert.Equal(Encoding.UTF8.GetBytes(" é水😀 "), borrowed);
        Assert.Equal(" é水😀Z", type.GetProperty("Value")!.GetValue(source));
        Assert.Equal("5\n\" é水😀 \"\nString\n\" é水😀\"\nRightStripSubclass\n\" é水😀\"\n4\ntrue\n7\nfresh singleton\n\" é水😀!\"\n\" é水😀Z\"\n\" \\xC3\\xA9\\xE6\\xB0\\xB4\\xF0\\x9F\\x98\\x80 \"\n7\n\" é水😀\"\n\" \\xC3\\xA9\\xE6\\xB0\\xB4\\xF0\\x9F\\x98\\x80\"\n9\n", output.ToString());
        output.GetStringBuilder().Clear();
        Run("$s='';$s << ' é水😀 '");
        var owned = Reference(globals["$s"]!);
        var backing = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(owned)!;
        Assert.True(((byte[])backing.GetType().GetProperty("Bytes")!.GetValue(backing)!).Length > 11);
        Run("$copy=$s.rstrip;$result=$s.rstrip!;puts $s.inspect,$s.bytesize,$s.length;$s.clear;puts $s.rstrip! == nil;$empty=$s.rstrip;$other=$s.rstrip;$empty << '!';puts $empty.inspect,$other.inspect,$s.inspect");
        Assert.NotSame(Reference(globals["$empty"]!), Reference(globals["$other"]!));
        Assert.Equal("\" é水😀\"\n10\n4\ntrue\n\"!\"\n\"\"\n\"\"\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenPrecedesValidationAndNoChangeButFollowsArity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = Globals(runtime);
        foreach (var encoding in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var value in new[] { "", "x", " ", "\\xFF", " \\xFF", "a\\xFF" })
        {
            Run("$s=\"" + value + "\".b.force_encoding('" + encoding + "')");
            var source = Reference(globals["$s"]!);
            var frozen = source.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
            frozen.SetValue(source, true);
            Run("""
                begin;$s.rstrip!(nil);rescue ArgumentError=>e;puts e.message;end
                begin;$s.rstrip!;rescue FrozenError;puts 'frozen';end
                """);
            Assert.Equal("wrong number of arguments (given 1, expected 0)\nfrozen\n", output.ToString());
            output.GetStringBuilder().Clear();
            if (encoding != "BINARY" && value.Contains("\\xFF"))
            {
                Run("begin;$s.rstrip;rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end");
                Assert.Equal("Encoding::CompatibilityError\ninvalid byte sequence in " + encoding + "\n", output.ToString());
            }
            else
            {
                Run("$copy=$s.rstrip;$second=$s.rstrip;$copy << '!';puts $copy.class,$copy.encoding.name");
                var copy = Reference(globals["$copy"]!);
                Assert.NotSame(source, copy);
                Assert.NotSame(copy, Reference(globals["$second"]!));
                Assert.False((bool)frozen.GetValue(copy)!);
                Assert.Equal("String\n" + (encoding == "BINARY" ? "ASCII-8BIT" : encoding) + "\n", output.ToString());
            }
            output.GetStringBuilder().Clear();
        }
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
