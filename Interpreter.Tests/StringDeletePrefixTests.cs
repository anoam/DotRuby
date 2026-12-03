using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringDeletePrefixTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ByteAndEncodingMatrixMatchesCruby(bool json, bool optimize)
    {
        const string source = """
            ['UTF-8','US-ASCII','ASCII-8BIT'].each do |encoding|
             ['UTF-8','US-ASCII','ASCII-8BIT'].each do |prefix_encoding|
              ['', 'abc', 'éx', "\xC3", "\xC3\xA9", "\xE2\x82", "\xE2\x82x", "\x80\x80", "\xF0\x80\x80\x80", "\xFFx"].each do |value|
               ['', 'a', 'longer', 'é', "\xC3", "\xC3\xA9", "\xE2", "\xE2\x82", "\x80", "\xF0", "\xFF"].each do |prefix|
                s=value.b.force_encoding(encoding);p=prefix.b.force_encoding(prefix_encoding)
                saved=s.b;h={s=>9};puts s.inspect,s.length,s.valid_encoding?
                begin
                 r=s.delete_prefix(p) {raise 'block called'}
                 puts r.inspect,r.encoding.name,r.length,r.valid_encoding?
                 b=value.b.force_encoding(encoding);z=b.delete_prefix!(p) {raise 'block called'}
                 puts b==r,z==nil
                 r << 'Z';puts s==value.b.force_encoding(encoding)
                rescue Encoding::CompatibilityError=>e;puts e.class
                end
                puts saved.bytes==value.bytes,h[value.b.force_encoding(encoding)],s.bytes==value.bytes
               end
              end
             end
            end
            s='';s << 'abc';saved=s.b;h={s=>7};puts s.length,s.inspect
            r=s.delete_prefix('a');puts r,r.length,s,saved,h['abc'];r.setbyte(0,88);s.setbyte(0,89);puts r,s,saved,h['abc']
            s='abc';r=s.delete_prefix(s);puts r.inspect,s
            s='abc';r=s.delete_prefix!(s);puts r.inspect,s.inspect
            """;
        // Exact 990-row oracle from CRuby 3.3.5 and 3.4.11; raw stdout is
        // retained in the milestone handoff. Hash avoids a 67KB expected literal.
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            var actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant();
            Assert.True(actual == "3a838db80451996888a020de8a9d22f889704887bd4e020b2a985777140c26cd", output.ToString());
        }
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ConversionEffectsAndErrorsMatchCruby(bool json, bool optimize)
    {
        const string source = """
            class Prefix
             def initialize(mode);@mode=mode;end
             def to_str
              puts "coerce #{@mode}"
              if @mode==0;$s.replace('new!');'new'
              elsif @mode==1;$s.clear;'a'
              elsif @mode==2;$s.replace('new!');$s
              elsif @mode==3;$s.replace('éx');$s.force_encoding('ASCII-8BIT');'é'
              elsif @mode==4;$s.replace('effect');nil
              elsif @mode==5;$s.replace('effect');raise 'failure'
              elsif @mode==6;$s.replace("\xE2\x82x");$s.force_encoding('US-ASCII');"\xE2\x82".b.force_encoding('UTF-8')
              elsif @mode==7;$p.replace('new');$s.replace('new!');$p
              else;$s.replace("\xC3\xA9\xFF");$s.force_encoding('UTF-8');"\xC3".b.force_encoding('US-ASCII')
              end
             end
             private :to_str
             def to_s;raise 'to_s called';end
            end
            ['','abc'].each do |initial|
             [0,1,2,3,4,5,6,7,8].each do |mode|
              [false,true].each do |bang|
               $s=initial.b.force_encoding('UTF-8');$p='old';saved=$s.b;h={$s=>7}
               begin
                if bang;r=$s.delete_prefix!(Prefix.new(mode));else;r=$s.delete_prefix(Prefix.new(mode));end
                puts r==nil
                if r!=nil;puts r.inspect,r.encoding.name,r.length,r.valid_encoding?;end
               rescue TypeError,RuntimeError,Encoding::CompatibilityError=>e;puts e.class
               end
               puts $s.inspect,$s.encoding.name,saved.bytes==initial.bytes,h[initial.b.force_encoding('UTF-8')]
              end
             end
            end
            # Broken prefixes use the source's pre-conversion encoding for right boundaries.
            $s='abc'.b;puts $s.delete_prefix(Prefix.new(8)).inspect,$s.encoding.name
            $s='abc'.b;puts $s.delete_prefix!(Prefix.new(8)).inspect,$s.encoding.name
            class WrongPrefix;def to_str;false;end;end
            class OnlyString;def to_s;raise 'to_s called';end;end
            [nil,true,false,1,2.5,:x,[],{},Object.new,OnlyString.new,WrongPrefix.new].each do |p|
             begin;''.delete_prefix(p);rescue TypeError=>e;puts e.message;end
             begin;''.delete_prefix!(p);rescue TypeError=>e;puts e.message;end
            end
            s='a';class << s;def to_str;raise 'String conversion called';end;end
            puts 'abc'.delete_prefix(s);puts 'abc'.delete_prefix!(s)
            begin;''.delete_prefix;rescue ArgumentError=>e;puts e.message;end
            begin;''.delete_prefix!(nil,nil);rescue ArgumentError=>e;puts e.message;end
            begin;''.delete_prefix(prefix:'a');rescue TypeError=>e;puts e.message;end
            """;
        // Exact stdout from CRuby 3.3.5 and 3.4.11.
        const string expected = "coerce 0\nfalse\n\"!\"\nUTF-8\n1\ntrue\n\"new!\"\nUTF-8\ntrue\n7\ncoerce 0\nfalse\n\"!\"\nUTF-8\n1\ntrue\n\"!\"\nUTF-8\ntrue\n7\ncoerce 1\nfalse\n\"\"\nUTF-8\n0\ntrue\n\"\"\nUTF-8\ntrue\n7\ncoerce 1\ntrue\n\"\"\nUTF-8\ntrue\n7\ncoerce 2\nfalse\n\"\"\nUTF-8\n0\ntrue\n\"new!\"\nUTF-8\ntrue\n7\ncoerce 2\nfalse\n\"\"\nUTF-8\n0\ntrue\n\"\"\nUTF-8\ntrue\n7\ncoerce 3\nEncoding::CompatibilityError\n\"\\xC3\\xA9x\"\nASCII-8BIT\ntrue\n7\ncoerce 3\nEncoding::CompatibilityError\n\"\\xC3\\xA9x\"\nASCII-8BIT\ntrue\n7\ncoerce 4\nTypeError\n\"effect\"\nUTF-8\ntrue\n7\ncoerce 4\nTypeError\n\"effect\"\nUTF-8\ntrue\n7\ncoerce 5\nRuntimeError\n\"effect\"\nUTF-8\ntrue\n7\ncoerce 5\nRuntimeError\n\"effect\"\nUTF-8\ntrue\n7\ncoerce 6\nfalse\n\"x\"\nUS-ASCII\n1\ntrue\n\"\\xE2\\x82x\"\nUS-ASCII\ntrue\n7\ncoerce 6\nfalse\n\"x\"\nUS-ASCII\n1\ntrue\n\"x\"\nUS-ASCII\ntrue\n7\ncoerce 7\nfalse\n\"!\"\nUTF-8\n1\ntrue\n\"new!\"\nUTF-8\ntrue\n7\ncoerce 7\nfalse\n\"!\"\nUTF-8\n1\ntrue\n\"!\"\nUTF-8\ntrue\n7\ncoerce 8\nfalse\n\"é\\xFF\"\nUTF-8\n2\nfalse\n\"é\\xFF\"\nUTF-8\ntrue\n7\ncoerce 8\ntrue\n\"é\\xFF\"\nUTF-8\ntrue\n7\ncoerce 0\nfalse\n\"!\"\nUTF-8\n1\ntrue\n\"new!\"\nUTF-8\ntrue\n7\ncoerce 0\nfalse\n\"!\"\nUTF-8\n1\ntrue\n\"!\"\nUTF-8\ntrue\n7\ncoerce 1\nfalse\n\"\"\nUTF-8\n0\ntrue\n\"\"\nUTF-8\ntrue\n7\ncoerce 1\ntrue\n\"\"\nUTF-8\ntrue\n7\ncoerce 2\nfalse\n\"\"\nUTF-8\n0\ntrue\n\"new!\"\nUTF-8\ntrue\n7\ncoerce 2\nfalse\n\"\"\nUTF-8\n0\ntrue\n\"\"\nUTF-8\ntrue\n7\ncoerce 3\nEncoding::CompatibilityError\n\"\\xC3\\xA9x\"\nASCII-8BIT\ntrue\n7\ncoerce 3\nEncoding::CompatibilityError\n\"\\xC3\\xA9x\"\nASCII-8BIT\ntrue\n7\ncoerce 4\nTypeError\n\"effect\"\nUTF-8\ntrue\n7\ncoerce 4\nTypeError\n\"effect\"\nUTF-8\ntrue\n7\ncoerce 5\nRuntimeError\n\"effect\"\nUTF-8\ntrue\n7\ncoerce 5\nRuntimeError\n\"effect\"\nUTF-8\ntrue\n7\ncoerce 6\nfalse\n\"x\"\nUS-ASCII\n1\ntrue\n\"\\xE2\\x82x\"\nUS-ASCII\ntrue\n7\ncoerce 6\nfalse\n\"x\"\nUS-ASCII\n1\ntrue\n\"x\"\nUS-ASCII\ntrue\n7\ncoerce 7\nfalse\n\"!\"\nUTF-8\n1\ntrue\n\"new!\"\nUTF-8\ntrue\n7\ncoerce 7\nfalse\n\"!\"\nUTF-8\n1\ntrue\n\"!\"\nUTF-8\ntrue\n7\ncoerce 8\nfalse\n\"é\\xFF\"\nUTF-8\n2\nfalse\n\"é\\xFF\"\nUTF-8\ntrue\n7\ncoerce 8\ntrue\n\"é\\xFF\"\nUTF-8\ntrue\n7\ncoerce 8\n\"\\xA9\\xFF\"\nUTF-8\ncoerce 8\n\"\\xA9\\xFF\"\nUTF-8\nno implicit conversion of nil into String\nno implicit conversion of nil into String\nno implicit conversion of true into String\nno implicit conversion of true into String\nno implicit conversion of false into String\nno implicit conversion of false into String\nno implicit conversion of Integer into String\nno implicit conversion of Integer into String\nno implicit conversion of Float into String\nno implicit conversion of Float into String\nno implicit conversion of Symbol into String\nno implicit conversion of Symbol into String\nno implicit conversion of Array into String\nno implicit conversion of Array into String\nno implicit conversion of Hash into String\nno implicit conversion of Hash into String\nno implicit conversion of Object into String\nno implicit conversion of Object into String\nno implicit conversion of OnlyString into String\nno implicit conversion of OnlyString into String\ncan't convert WrongPrefix to String (WrongPrefix#to_str gives FalseClass)\ncan't convert WrongPrefix to String (WrongPrefix#to_str gives FalseClass)\nbc\nbc\nwrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\nno implicit conversion of Hash into String\n";
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenOrderAndDispatchMatchCruby(bool json, bool optimize)
    {
        const string source = """
            class FreezingPrefix
             def initialize(p);@p=p;end
             def to_str;puts 'convert';puts 'freeze hook';$s;@p;end
             private :to_str
            end
            ['','abc'].each do |initial|
             ['a','z',''].each do |p|
              [false,true].each do |bang|
               $s=initial.b.force_encoding('UTF-8')
               begin
                if bang;r=$s.delete_prefix!(FreezingPrefix.new(p));else;r=$s.delete_prefix(FreezingPrefix.new(p));end
                puts r==nil
                if r!=nil;r << '!';puts r.inspect;end
               rescue FrozenError=>e;puts e.message
               end
               puts $s.inspect
              end
             end
            end
            $s="\xFF\n".b;puts 'freeze hook';$s
            begin;$s.delete_prefix!(FreezingPrefix.new('x'));rescue FrozenError=>e;puts e.message;end
            begin;$s.delete_prefix!;rescue ArgumentError=>e;puts e.message;end
            begin;$s.delete_prefix!(nil,nil);rescue ArgumentError=>e;puts e.message;end
            r=$s.delete_prefix('x');r << '!';puts r.inspect,$s.inspect
            def prefix_argument(s);puts 'argument';s.replace('new!');'new';end
            s='old';puts s.delete_prefix(prefix_argument(s)),s
            s='abc';class << s;def marker;7;end;end
            r=s.delete_prefix('x');puts r.class
            begin;r.marker;rescue NoMethodError;puts 'fresh singleton';end
            r << '!';puts r,s
            class << s;def delete_prefix(*args);'singleton';end;def delete_prefix!(*args);'bang singleton';end;end
            puts s.delete_prefix(nil),s.delete_prefix!(nil)
            class String;def delete_prefix(*args);'class';end;def delete_prefix!(*args);'bang class';end;end
            puts 'a'.delete_prefix(nil),'a'.delete_prefix!(nil)
            class String;private :delete_prefix;private :delete_prefix!;end
            begin;'a'.delete_prefix('a');rescue NoMethodError;puts 'private';end
            begin;'a'.delete_prefix!('a');rescue NoMethodError;puts 'bang private';end
            """;
        // Exact stdout from CRuby 3.3.5 and 3.4.11.
        const string expected = "convert\nfreeze hook\nfalse\n\"!\"\n\"\"\nconvert\nfreeze hook\ntrue\n\"\"\nconvert\nfreeze hook\nfalse\n\"!\"\n\"\"\nconvert\nfreeze hook\ntrue\n\"\"\nconvert\nfreeze hook\nfalse\n\"!\"\n\"\"\nconvert\nfreeze hook\ntrue\n\"\"\nconvert\nfreeze hook\nfalse\n\"bc!\"\n\"abc\"\nconvert\nfreeze hook\ncan't modify frozen String: \"abc\"\n\"abc\"\nconvert\nfreeze hook\nfalse\n\"abc!\"\n\"abc\"\nconvert\nfreeze hook\ntrue\n\"abc\"\nconvert\nfreeze hook\nfalse\n\"abc!\"\n\"abc\"\nconvert\nfreeze hook\ntrue\n\"abc\"\nfreeze hook\ncan't modify frozen String: \"\\xFF\\n\"\nwrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\n\"\\xFF\\n!\"\n\"\\xFF\\n\"\nargument\n!\nnew!\nString\nfresh singleton\nabc!\nabc\nsingleton\nbang singleton\nclass\nbang class\nprivate\nbang private\n";
        using var output = new FreezingWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        output.Freeze = () => Reference(globals["$s"]!).GetType()
            .GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Reference(globals["$s"]!), true);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(expected, output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesBorrowedStorageSnapshotsAndCachesAndReturnsBaseStrings(bool json)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = Globals(runtime);
        Run("class PrefixSubclass < String;end;$subclass=PrefixSubclass;$seed=\"éx\"");
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var borrowed = new byte[] { 0xc3, 0xa9, 120 };
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var source = constructor.Invoke([Reference(globals["$subclass"]!), encoding, borrowed]);
        globals["$s"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$saved=$s.b;$hash={$s.to_s=>7};puts $s.length,$s.inspect");
        // Populate both cached observations before removal.
        type.GetProperty("Value")!.GetValue(source);
        Run("""
            $copy=$s.delete_prefix('é');$unchanged=$s.delete_prefix('z')
            puts $copy.class,$unchanged.class,$s.inspect,$copy.inspect,$unchanged.inspect
            $result=$s.delete_prefix!('é')
            puts $s.inspect,$s.length,$s.valid_encoding?,$saved.inspect,$hash['éx']
            puts $s.delete_prefix!('z')==nil,$s.delete_prefix!('')==nil
            $copy << '!';$unchanged << '?';$s << 'Z'
            puts $copy.inspect,$unchanged.inspect,$s.inspect,$saved.inspect,$hash['éx']
            """);
        Assert.Same(source, Reference(globals["$result"]!));
        Assert.NotSame(source, Reference(globals["$copy"]!));
        Assert.NotSame(source, Reference(globals["$unchanged"]!));
        Assert.Equal(new byte[] { 0xc3, 0xa9, 120 }, borrowed);
        Assert.Equal("xZ", type.GetProperty("Value")!.GetValue(source));
        Assert.Equal("2\n\"éx\"\nString\nString\n\"éx\"\n\"x\"\n\"éx\"\n\"x\"\n1\ntrue\n\"\\xC3\\xA9x\"\n7\ntrue\ntrue\n\"x!\"\n\"éx?\"\n\"xZ\"\n\"\\xC3\\xA9x\"\n7\n", output.ToString());
        // A frozen subclass still yields fresh, mutable base strings.
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        output.GetStringBuilder().Clear();
        Run("""
            $copy=$s.delete_prefix('x');$unchanged=$s.delete_prefix('z')
            $copy << '!';$unchanged << '?';puts $copy.class,$copy,$unchanged.class,$unchanged,$s
            begin;$s.delete_prefix!(nil);rescue FrozenError=>e;puts e.message;end
            """);
        Assert.Equal("String\nZ!\nString\nxZ?\nxZ\ncan't modify frozen PrefixSubclass: \"xZ\"\n", output.ToString());
    }

    private static IDictionary Globals(RubyInterpreter runtime) =>
        (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    private sealed class FreezingWriter : StringWriter
    {
        public Action? Freeze { get; set; }
        public override void Write(string? value)
        {
            if (value == "freeze hook") Freeze?.Invoke();
            base.Write(value);
        }
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
