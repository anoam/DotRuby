using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringDeleteSuffixTests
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
             ['UTF-8','US-ASCII','ASCII-8BIT'].each do |suffix_encoding|
              ['', 'abc', 'xé', "a\r\n", "a\n\n", "\xC3", "\xC3\xA9", "\xE2\x82", "\xE2\x82x", "\x80\x80", "\xF0\x80\x80\x80", "\xFFx"].each do |value|
               ['', 'a', 'c', "\n", "\r\n", 'longer', 'é', "\xC3", "\xC3\xA9", "\xE2", "\xE2\x82", "\x80", "\xF0", "\xFF"].each do |suffix|
                s=value.b.force_encoding(encoding);p=suffix.b.force_encoding(suffix_encoding)
                saved=s.b;h={s=>9};puts s.inspect,s.length,s.valid_encoding?
                begin
                 r=s.delete_suffix(p) {raise 'block called'}
                 puts r.inspect,r.encoding.name,r.length,r.valid_encoding?
                 b=value.b.force_encoding(encoding);z=b.delete_suffix!(p) {raise 'block called'}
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
            r=s.delete_suffix('c');puts r,r.length,s,saved,h['abc'];r.setbyte(0,88);s.setbyte(0,89);puts r,s,saved,h['abc']
            s='abc';r=s.delete_suffix(s);puts r.inspect,s
            s='abc';r=s.delete_suffix!(s);puts r.inspect,s.inspect
            """;
        // Exact raw stdout from CRuby 3.3.5 and 3.4.11 retained in the milestone handoff.
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        for (var run = 0; run < 2; run++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            var actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant();
            Assert.True(actual == "64ec4b382e564fcfbebd292ca2e5aceea07f8fda85918282873430fd8a7ec236", output.ToString());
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
            class Suffix
             def initialize(mode);@mode=mode;end
             def to_str
              puts "coerce #{@mode}"
              if @mode==0;$s.replace('new!');'!'
              elsif @mode==1;$s.clear;'a'
              elsif @mode==2;$s.replace('new!');$s
              elsif @mode==3;$s.replace('éx');$s.force_encoding('ASCII-8BIT');'é'
              elsif @mode==4;$s.replace('effect');nil
              elsif @mode==5;$s.replace('effect');raise 'failure'
              elsif @mode==6;$s.replace("\xE2\x82x");$s.force_encoding('US-ASCII');"\xE2\x82".b.force_encoding('UTF-8')
              elsif @mode==7;$p.replace('!');$s.replace('new!');$p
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
                if bang;r=$s.delete_suffix!(Suffix.new(mode));else;r=$s.delete_suffix(Suffix.new(mode));end
                puts r==nil
                if r!=nil;puts r.inspect,r.encoding.name,r.length,r.valid_encoding?;end
               rescue TypeError,RuntimeError,Encoding::CompatibilityError=>e;puts e.class
               end
               puts $s.inspect,$s.encoding.name,saved.bytes==initial.bytes,h[initial.b.force_encoding('UTF-8')]
              end
             end
            end
            # Broken suffixes never match; all valid suffixes use current encoding compatibility.
            $s='abc'.b;puts $s.delete_suffix(Suffix.new(8)).inspect,$s.encoding.name
            $s='abc'.b;puts $s.delete_suffix!(Suffix.new(8))==nil,$s.encoding.name
            class WrongSuffix;def to_str;false;end;end
            class OnlyString;def to_s;raise 'to_s called';end;end
            [nil,true,false,1,2.5,:x,[],{},Object.new,OnlyString.new,WrongSuffix.new].each do |p|
             begin;''.delete_suffix(p);rescue TypeError=>e;puts e.message;end
             begin;''.delete_suffix!(p);rescue TypeError=>e;puts e.message;end
            end
            s='a';class << s;def to_str;raise 'String conversion called';end;end
            puts 'abc'.delete_suffix(s);puts 'abc'.delete_suffix!(s)
            begin;''.delete_suffix;rescue ArgumentError=>e;puts e.message;end
            begin;''.delete_suffix!(nil,nil);rescue ArgumentError=>e;puts e.message;end
            begin;''.delete_suffix(suffix:'a');rescue TypeError=>e;puts e.message;end
            """;
        // Exact stdout from CRuby 3.3.5 and 3.4.11.
        using var output = new StringWriter();
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("3f4a0567012ea6cb59f8d7f5a775f6d69a6cb20c2f87ca10f2aef96c340aa6ff", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenOrderAndDispatchMatchCruby(bool json, bool optimize)
    {
        const string source = """
            class FreezingSuffix
             def initialize(p);@p=p;end
             def to_str;puts 'convert';puts 'freeze hook';$s;@p;end
             private :to_str
            end
            ['','abc'].each do |initial|
             ['c','z',''].each do |p|
              [false,true].each do |bang|
               $s=initial.b.force_encoding('UTF-8')
               begin
                if bang;r=$s.delete_suffix!(FreezingSuffix.new(p));else;r=$s.delete_suffix(FreezingSuffix.new(p));end
                puts r==nil
                if r!=nil;r << '!';puts r.inspect;end
               rescue FrozenError=>e;puts e.message
               end
               puts $s.inspect
              end
             end
            end
            $s="\xFF\n".b;puts 'freeze hook';$s
            begin;$s.delete_suffix!(FreezingSuffix.new('x'));rescue FrozenError=>e;puts e.message;end
            begin;$s.delete_suffix!;rescue ArgumentError=>e;puts e.message;end
            begin;$s.delete_suffix!(nil,nil);rescue ArgumentError=>e;puts e.message;end
            r=$s.delete_suffix('x');r << '!';puts r.inspect,$s.inspect
            def suffix_argument(s);puts 'argument';s.replace('new!');'new';end
            s='old';puts s.delete_suffix(suffix_argument(s)),s
            s='abc';class << s;def marker;7;end;end
            r=s.delete_suffix('x');puts r.class
            begin;r.marker;rescue NoMethodError;puts 'fresh singleton';end
            r << '!';puts r,s
            class << s;def delete_suffix(*args);'singleton';end;def delete_suffix!(*args);'bang singleton';end;end
            puts s.delete_suffix(nil),s.delete_suffix!(nil)
            class String;def delete_suffix(*args);'class';end;def delete_suffix!(*args);'bang class';end;end
            puts 'a'.delete_suffix(nil),'a'.delete_suffix!(nil)
            class String;private :delete_suffix;private :delete_suffix!;end
            begin;'a'.delete_suffix('a');rescue NoMethodError;puts 'private';end
            begin;'a'.delete_suffix!('a');rescue NoMethodError;puts 'bang private';end
            """;
        // Exact stdout from CRuby 3.3.5 and 3.4.11.
        using var output = new FreezingWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        output.Freeze = () => Reference(globals["$s"]!).GetType()
            .GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(Reference(globals["$s"]!), true);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("a2d72ce05255fa615861e32444278fd8e35fb42cd0bf1bd985ea751cfdabda9f", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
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
        Run("class SuffixSubclass < String;end;$subclass=SuffixSubclass;$seed=\"xé\"");
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var encoding = type.GetProperty("Encoding")!.GetValue(seed)!;
        var borrowed = new byte[] { 120, 0xc3, 0xa9 };
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.GetType(), typeof(byte[])], null)!;
        var source = constructor.Invoke([Reference(globals["$subclass"]!), encoding, borrowed]);
        globals["$s"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$saved=$s.b;$hash={$s.to_s=>7};puts $s.length,$s.inspect");
        // Populate both cached observations before removal.
        type.GetProperty("Value")!.GetValue(source);
        Run("""
            $copy=$s.delete_suffix('é');$unchanged=$s.delete_suffix('z')
            puts $copy.class,$unchanged.class,$s.inspect,$copy.inspect,$unchanged.inspect
            $result=$s.delete_suffix!('é')
            puts $s.inspect,$s.length,$s.valid_encoding?,$saved.inspect,$hash['xé']
            puts $s.delete_suffix!('z')==nil,$s.delete_suffix!('')==nil
            $copy << '!';$unchanged << '?';$s << 'Z'
            puts $copy.inspect,$unchanged.inspect,$s.inspect,$saved.inspect,$hash['xé']
            """);
        Assert.Same(source, Reference(globals["$result"]!));
        Assert.NotSame(source, Reference(globals["$copy"]!));
        Assert.NotSame(source, Reference(globals["$unchanged"]!));
        Assert.Equal(new byte[] { 120, 0xc3, 0xa9 }, borrowed);
        Assert.Equal("xZ", type.GetProperty("Value")!.GetValue(source));
        Assert.Equal("2\n\"xé\"\nString\nString\n\"xé\"\n\"x\"\n\"xé\"\n\"x\"\n1\ntrue\n\"x\\xC3\\xA9\"\n7\ntrue\ntrue\n\"x!\"\n\"xé?\"\n\"xZ\"\n\"x\\xC3\\xA9\"\n7\n", output.ToString());
        // A frozen subclass still yields fresh, mutable base strings.
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        output.GetStringBuilder().Clear();
        Run("""
            $copy=$s.delete_suffix('Z');$unchanged=$s.delete_suffix('z')
            $copy << '!';$unchanged << '?';puts $copy.class,$copy,$unchanged.class,$unchanged,$s
            begin;$s.delete_suffix!(nil);rescue FrozenError=>e;puts e.message;end
            """);
        Assert.Equal("String\nx!\nString\nxZ?\nxZ\ncan't modify frozen SuffixSubclass: \"xZ\"\n", output.ToString());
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
