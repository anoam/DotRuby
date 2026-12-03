using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringToIntegerTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeAsciiPrefixRadicesAndArbitraryPrecision(bool json, bool optimize)
    {
        const string source = """
            $values=[]
            $inputs=[""," ","\x09\x0A\x0D\x0B\x0C +123tail","\x00-1","+","-","--12","- 12","0123","09","0_9","00_12","0__12","0_1_2","_12","12_","12__3","12_3","0b1012","0o1778","0d128","0xFfG","0Xff","+0b101","-0xFF","0x_FF","0x0_FF","0x00__f","0x","0b","0o","0d","-0","123\x00456","12\xC3\xA934","\xC3\xBF123","12\xC3\xBF34","\xEF\xBC\x91\xEF\xBC\x92\xEF\xBC\x93","\xD9\xA1\xD9\xA2\xD9\xA3","\xC2\xA012","\xE2\x80\x8312","\xE2\x88\x92123","123.45","1e20","zZ","A_a","99999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999","-99999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999999","2147483647","2147483648","4611686018427387903","4611686018427387904","9223372036854775807","9223372036854775808","18446744073709551615","18446744073709551616","0019","0b19","0B19","0o19","0O19","0d19","0D19","0x19","0X19","0_19","0+19","0-19","0 19","0919","0\x0019","0\xC3\xBF19","+019","+b19","+B19","+o19","+O19","+d19","+D19","+x19","+X19","+_19","++19","+-19","+ 19","+919","+\x0019","+\xC3\xBF19","-019","-b19","-B19","-o19","-O19","-d19","-D19","-x19","-X19","-_19","-+19","--19","- 19","-919","-\x0019","-\xC3\xBF19","_019","_b19","_B19","_o19","_O19","_d19","_D19","_x19","_X19","__19","_+19","_-19","_ 19","_919","_\x0019","_\xC3\xBF19"," 019"," b19"," B19"," o19"," O19"," d19"," D19"," x19"," X19"," _19"," +19"," -19","  19"," 919"," \x0019"," \xC3\xBF19","1019","1b19","1B19","1o19","1O19","1d19","1D19","1x19","1X19","1_19","1+19","1-19","1 19","1919","1\x0019","1\xC3\xBF19","\x00019","\x00b19","\x00B19","\x00o19","\x00O19","\x00d19","\x00D19","\x00x19","\x00X19","\x00_19","\x00+19","\x00-19","\x00 19","\x00919","\x00\x0019","\x00\xC3\xBF19","\xC3\xBF019","\xC3\xBFb19","\xC3\xBFB19","\xC3\xBFo19","\xC3\xBFO19","\xC3\xBFd19","\xC3\xBFD19","\xC3\xBFx19","\xC3\xBFX19","\xC3\xBF_19","\xC3\xBF+19","\xC3\xBF-19","\xC3\xBF 19","\xC3\xBF919","\xC3\xBF\x0019","\xC3\xBF\xC3\xBF19","1_2","1__2","_12","0_1","00_1","0__1","123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ","01_2","01__2","0_12","00_1","000_1","00__1","0123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ","001_2","001__2","00_12","000_1","0000_1","000__1","00123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ","0b1_2","0b1__2","0b_12","0b0_1","0b00_1","0b0__1","0b123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ","0o1_2","0o1__2","0o_12","0o0_1","0o00_1","0o0__1","0o123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ","0d1_2","0d1__2","0d_12","0d0_1","0d00_1","0d0__1","0d123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ","0x1_2","0x1__2","0x_12","0x0_1","0x00_1","0x0__1","0x123456789abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ"]
            $inputs.each do |s|
             ["UTF-8","US-ASCII","BINARY"].each do |tag|
             t=s.b.force_encoding(tag)
             [0,2,3,7,8,10,11,16,17,32,36].each do |base|;$values << t.to_i(base);end
             $values << t.to_i;$values << t.hex;$values << t.oct
             end
            end
            $values.each do |v|;puts v;end
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("9fb59753ca6ce1e0a00159c459a71e10ce6bc85c4d6c8d3b0417944e159b9e54", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeNum2IntPrivateCallbacksErrorsAndLiveBytes(bool json, bool optimize)
    {
        const string source = """
            class Base
             def initialize(s);@s=s;end
             def to_int;puts 'base';@s.replace('0x2a');@s.force_encoding('BINARY');16;end
             private :to_int
            end
            s='123';puts s.to_i(Base.new(s)),s,s.encoding.name
            [nil,true,false,'16',1,-1,37,2147483647,2147483648,-2147483648,-2147483649,4611686018427387904,9223372036854775807,9223372036854775808,-9223372036854775809,10.9,-0.9,2147483648.0,-2147483649.0,9223372036854775808.0].each do |base|
             begin;puts '12'.to_i(base);rescue => e;puts e.class,e.message;end
            end
            class BadBase;def to_int;1.0;end;end
            begin;'12'.to_i(BadBase.new);rescue=>e;puts e.class,e.message;end
            class Integer;def to_int;raise 'integer helper';end;end
            class Float;def to_int;raise 'float helper';end;end
            puts '12'.to_i(10),'12'.to_i(10.8)
            ["", " ", "+", "-", "   +", "  -", " \x00", "+\x00", "0", "0_", " 1"].each do |s|
             [1,37,-1].each do |base|
              begin;puts s.to_i(base);rescue=>e;puts e.class,e.message;end
             end
            end
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("d393f1a5aa44b872a86f58fb4627100e0e8eb37826adbd2932037b20f6693ce6", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadonlyBorrowedFrozenSubclassCoderangesAndSpareCapacity(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string code) { using var script = runtime.PrepareBytecode(code, useJson: json); script.Execute(); }
        Run("class IntegerStringSub < String;end;$subclass=IntegerStringSub;$s='1234';$seed='';$utf='';$ascii=''.force_encoding('US-ASCII');$binary=''.b");
        var type = Reference(globals["$s"]!).GetType();
        var encoding = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.PropertyType, typeof(byte[])], null)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var range = type.GetField("codeRange", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var baseFields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        foreach (var tag in new[] { "$utf", "$ascii", "$binary" })
        foreach (var cache in Enum.GetValues(range.FieldType))
        foreach (var freeze in new[] { false, true })
        {
            byte[] bytes = [(byte)'1', (byte)'2', (byte)'3', (byte)'4', 0xFF];
            var original = (byte[])bytes.Clone();
            var value = (RubyObject)constructor.Invoke([Reference(globals["$subclass"]!), encoding.GetValue(Reference(globals[tag]!)), bytes]);
            globals["$s"] = wrap.Invoke(null, [value]);
            Run("class << $s;def marker;@marker;end;def seed;@marker=7;end;end;$s.seed");
            range.SetValue(value, cache); frozen.SetValue(value, freeze);
            var saved = fields.Select(f => f.GetValue(value)).ToArray();
            var metadata = baseFields.Select(f => f.GetValue(value)).ToArray();
            Run("$r=$s.to_i;$h=$s.hex;$o=$s.oct;raise 'metadata' if $s.marker!=7;raise 'subclass' if $s.class!=IntegerStringSub;raise 'float' if $r.class!=Integer");
            Assert.Equal(new System.Numerics.BigInteger(1234), Number(globals["$r"]!));
            Assert.Equal(original, bytes);
            Assert.Equal(saved, fields.Select(f => f.GetValue(value)).ToArray());
            Assert.Equal(metadata, baseFields.Select(f => f.GetValue(value)).ToArray());
        }
        Run("$s='12';$s << '34';$copy=$s.b");
        var source = Reference(globals["$s"]!);
        var backing = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var storage = backing.GetValue(source)!;
        var raw = (byte[])storage.GetType().GetProperty("Bytes")!.GetValue(storage)!;
        Assert.True(raw.Length > 4);
        Array.Fill(raw, (byte)'9', 4, raw.Length - 4);
        var slots = (byte[])raw.Clone();
        Run("$r=$s.to_i;$h=$s.hex;$o=$s.oct;$other=$copy.to_i");
        Assert.Equal(new System.Numerics.BigInteger(1234), Number(globals["$r"]!)); Assert.Equal(new System.Numerics.BigInteger(1234), Number(globals["$other"]!));
        Assert.Same(storage, backing.GetValue(source)); Assert.Equal(slots, raw);
        Run("$s << '0';raise 'cow' if $copy!='1234'");
        // A text-only source may materialize bytes, but must not observe caches.
        Run("$cold='1234'"); var cold = Reference(globals["$cold"]!);
        var coldRange = range.GetValue(cold);
        var length = type.GetField("cachedUtf8Length", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var coldLength = length.GetValue(cold);
        Run("$r=$cold.to_i;$h=$cold.hex;$o=$cold.oct");
        Assert.Equal(coldRange, range.GetValue(cold)); Assert.Equal(coldLength, length.GetValue(cold));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NativeHelpersBypassOverridesAndIgnoreBlocks(bool json, bool optimize)
    {
        const string source = """
            s='123tail'
            class << s
             def to_str;raise 'to_str';end
             def to_s;raise 'to_s';end
             def bytes;raise 'bytes';end
             def bytesize;raise 'bytesize';end
             def encoding;raise 'encoding';end
             def valid_encoding?;raise 'valid';end
             def ascii_only?;raise 'ascii';end
             def strip;raise 'strip';end
             def to_f;raise 'to_f';end
            end
            puts s.to_i,s.hex,s.oct
            puts s.to_i {raise 'block'},s.hex {raise 'block'},s.oct {raise 'block'}
            begin;s.to_i(1,2);rescue ArgumentError=>e;puts e.class,e.message;end
            begin;s.hex(1);rescue ArgumentError=>e;puts e.class,e.message;end
            begin;s.oct(1);rescue ArgumentError=>e;puts e.class,e.message;end
            class String;def to_i;71;end;def hex;72;end;def oct;73;end;end
            puts s.to_i,s.hex,s.oct
            class << s;def to_i;81;end;def hex;82;end;def oct;83;end;end
            puts s.to_i,s.hex,s.oct
            class String;private :to_i;private :hex;private :oct;end
            begin;'1'.to_i;rescue NoMethodError;puts 'private to_i';end
            begin;'1'.hex;rescue NoMethodError;puts 'private hex';end
            begin;'1'.oct;rescue NoMethodError;puts 'private oct';end
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var script = runtime.PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal("336d23ec972aca6554c04b5cfee8a13d546550e0b6e2542bfd4c5f8c042cbfef", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsFindLateOverridesAndVisibility(bool json, bool optimize)
    {
        foreach (var method in new[] { "to_i", "hex", "oct" })
        {
            var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
            void Run(string code) { using var script = runtime.PrepareBytecode(code, useJson: json); script.Execute(); }
            Run("$s='12'");
            using var call = runtime.PrepareBytecode("$result=$s." + method, useJson: json);
            call.Execute();
            Assert.Equal(new System.Numerics.BigInteger(method == "hex" ? 18 : method == "oct" ? 10 : 12), Number(Globals(runtime)["$result"]!));
            Run("class String;def " + method + ";81;end;end"); call.Execute();
            Assert.Equal(new System.Numerics.BigInteger(81), Number(Globals(runtime)["$result"]!));
            Run("class << $s;def " + method + ";91;end;end"); call.Execute();
            Assert.Equal(new System.Numerics.BigInteger(91), Number(Globals(runtime)["$result"]!));
            Run("class << $s;private :" + method + ";end");
            Assert.Throws<RubyRaisedException>(() => call.Execute());
        }
    }

    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter)
        .GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static System.Numerics.BigInteger Number(object value) => (System.Numerics.BigInteger)value.GetType().GetProperty("Integer")!.GetValue(value)!;
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
