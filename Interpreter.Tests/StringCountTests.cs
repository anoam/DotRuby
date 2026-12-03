using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringCountTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeMatrix(bool json, bool optimize)
    {
        const string source = """
            raws=["", "abcaba", "a-z^\\", "\x00a\x00", "éêëàa", "水火😀😁", "e\u{301}", "\u{D7FF}\u{E000}\u{10FFFF}", "\xFFa", "a\xC3", "\xC3\xA9\x80", "\xED\xA0\x80", "\xF4\x90\x80\x80", "\xE1\x80", "\x80z", "\xC3\xA9", "\xFF"]
            patterns=["", "a", "^", "-", "\\", "aa", "ab", "a-z", "^a", "^^", "^-", "^\\", "a-", "-a", "\\a", "\\^", "\\-", "\\\\", "a\\-z", "a-\\z", "z-a", "z-\\a", "a-b-c", "a--", "--a", "a-a", "a-^", "^z-a", "a\x00", "\x00-\x7F", "é", "é-ë", "ë-é", "^é", "é水", "^水", "水-火", "😀-😁", "\u{D7FF}-\u{E001}", "\u{0}-\u{10FFFF}", "\xFF", "\xC3", "a\xFF", "a-\xFF"]
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             ["UTF-8","US-ASCII","BINARY"].each do |ptag|
              raws.each do |raw|
               patterns.each do |pat|
                [[],[""],["a-z"],["^a"],["é水"],["^é"]].each do |rest|
                 s=raw.b.force_encoding(tag);p=pat.b.force_encoding(ptag)
                 begin;puts s.count(p,*rest) {raise "block"};rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                 puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?,p.inspect,p.valid_encoding?
                end
               end
              end
             end
            end
            # Three physical encodings, every one-byte value as receiver and pattern.
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             i=0
             while i<256
              s="a";s.setbyte(0,i);s.force_encoding(tag)
              ["a","", "^a", s, s.b].each do |p|
               begin;puts s.count(p);rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
               puts s.valid_encoding?,s.ascii_only?
              end
              i=i+1
             end
            end
            # Native saved VALID/BROKEN state is observable in fastpath and compatibility.
            ["AéB","A\xFFB"].each do |raw|
             ["UTF-8","US-ASCII","BINARY"].each do |tag|
              patterns.each do |pat|
               s=raw.b.force_encoding("UTF-8");s.valid_encoding?;s.slice!(1,1);s.force_encoding(tag)
               begin;puts s.count(pat);rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
               puts s.valid_encoding?,s.ascii_only?
              end
             end
            end
            """;
        AssertOracle(source, "c30e8bceb43838bc54403f9a8120e5e9c4a86f3d7a8c98732b7138a95b2caa95", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeCallbacks(bool json, bool optimize)
    {
        const string source = """
            class CountPattern
             def initialize(value,replacement,tag);@value=value;@replacement=replacement;@tag=tag;end
             def to_str
              puts "coerce"
              $s.replace(@replacement).force_encoding(@tag)
              @value
             end
             private :to_str
             def to_s;raise "to_s";end
            end
            class CountLater
             def to_str
              puts "later"
              $p.replace("z").force_encoding("BINARY")
              $s.replace("éa").force_encoding("UTF-8")
              "^a"
             end
            end
            class CountSelf
             def to_str;puts "self";$s;end
            end
            class CountBad
             def to_str;puts "bad";$s.clear;nil;end
            end
            class CountWrong
             def to_str;puts "wrong";1;end
            end
            class CountRaises
             def to_str;puts "raise";$s.replace("changed");raise "conversion failure";end
            end
            $s="old";puts $s.count(CountPattern.new("é", "éaé", "UTF-8")),$s.inspect
            $s="old";puts $s.count(CountPattern.new("a-z", "abcé", "UTF-8")), $s.inspect
            $s="old";$p="éa";puts $s.count($p,CountLater.new),$s.inspect,$p.inspect
            $s="abc";puts $s.count(CountSelf.new),$s.inspect
            $s="old";begin;puts $s.count("a",CountPattern.new("é".b,"é","UTF-8"));rescue Encoding::CompatibilityError;puts "incompatible";end
            $s="old";begin;$s.count("z-a",CountRaises.new);rescue ArgumentError=>e;puts e.message,$s.inspect;end
            $s="old";begin;$s.count("",CountRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            $s="old";begin;$s.count(CountBad.new,CountRaises.new);rescue TypeError=>e;puts e.message,$s.inspect;end
            begin;"".count(CountWrong.new);rescue TypeError=>e;puts e.message;end
            [nil,true,false,1,[],{}].each do |p|
             begin;"".count(p);rescue TypeError=>e;puts e.message;end
            end
            begin;"".count;rescue ArgumentError=>e;puts e.message;end
            begin;"".count("z-a");rescue ArgumentError=>e;puts e.message;end
            begin;"".count("\xFF");rescue ArgumentError=>e;puts e.message;end
            # Native final decoder uses last compatibility result, after receiver retagging.
            $s="old";puts $s.count("é",CountPattern.new("^x","éaé","BINARY")),$s.inspect
            $s="old";begin;puts $s.count("é",CountPattern.new("^x","éaé","US-ASCII"));rescue ArgumentError=>e;puts e.message;end
            $s=""; $s << "abc"; saved=$s.b;hash={$s=>7};puts $s.count("a-z"),$s.count("\x00"),saved.inspect,hash["abc"]
            """;
        AssertOracle(source, "aedbd1ea0161f57c921798e0f180414447845e0463ffc06efad50688cf61699f", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeDispatch(bool json, bool optimize)
    {
        const string source = """
            class String
             def to_str;raise "to_str";end
             def bytes;raise "bytes";end
             def length;raise "length";end
             def size;raise "size";end
             def encoding;raise "encoding";end
             def valid_encoding?;raise "valid";end
             def ascii_only?;raise "ascii";end
             def include?(*args);raise "include";end
             def tr(*args);raise "tr";end
            end
            s="éaé";puts s.count("é"),s.count("^a","a-ë")
            class << s
             def count(*args);"singleton";end
            end
            puts s.count
            class String;def count(*args);"class";end;end
            puts "abc".count,s.count
            class String;private :count;end
            begin;"a".count("a");rescue NoMethodError;puts "private";end
            puts s.count
            """;
        AssertOracle(source, "e29ee4e720ec7701f648ec9c7f1b2c04a48a996fe290c991b589a063f1789d70", json, optimize);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesFrozenSubclassBorrowedSpareSnapshotsAndPrimedCaches(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(string name) => globals[name]!.GetType().GetProperty("Reference")!.GetValue(globals[name])!;
        Run("class CountSubclass < String;end;$subclass=CountSubclass;$seed=''");
        var type = Reference("$seed").GetType();
        var encoding = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.PropertyType, typeof(byte[])], null)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var tag in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var raw in new byte[][] { [], [(byte)'a',(byte)'b',(byte)'c'], [0xC3,0xA9,(byte)'a',0xC3,0xA9], [(byte)'a',0xFF] })
        {
            Run("$seed=''.force_encoding('" + tag + "')");
            var borrowed = raw.ToArray();
            var source = constructor.Invoke([Reference("$subclass"), encoding.GetValue(Reference("$seed")), borrowed]);
            globals["$s"] = wrap.Invoke(null, [source]);
            Run("class << $s;def marker;7;end;end;$base=$s.to_s;$saved=$s.b;$hash={$base=>9};$s.length;$s.valid_encoding?;$s.ascii_only?;$s.inspect");
            frozen.SetValue(source, true);
            var before = fields.Select(f => f.GetValue(source)).ToArray();
            Run("""
                ["a","a-z","^a","", "é", "\x00"].each do |p|
                 begin;puts $s.count(p);rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                end
                begin;puts $s.count("^x","^z");rescue ArgumentError;puts "invalid";end
                """);
            for (var i = 0; i < fields.Length; i++) Assert.Equal(before[i], fields[i].GetValue(source));
            Assert.Equal(raw, borrowed);
            frozen.SetValue(source, false);
            Run("$s << '!';raise 'snapshot' if $saved.bytes!=$base.bytes;raise 'key' if $hash[$base]!=9;raise 'marker' if $s.marker!=7");
            Assert.Equal(raw, borrowed);
        }
        Assert.Equal("63c60af1d828aa837be7a7eaa2c3f4d8eac99ea46b0792a53ac01189c3f03877",
            Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        output.GetStringBuilder().Clear();
        // Count must not revoke the unique owned buffer merely to read it.
        Run("$s='';$s << 'abc';$s.length;$s.valid_encoding?;$s.ascii_only?;$s.inspect");
        var owned = Reference("$s");
        var ownedBefore = fields.Select(f => f.GetValue(owned)).ToArray();
        Run("puts $s.count('a-z'),$s.count(\"\\x00\"),$s.count('^a','^b')");
        for (var i = 0; i < fields.Length; i++) Assert.Equal(ownedBefore[i], fields[i].GetValue(owned));
        Assert.Equal("3\n0\n1\n", output.ToString());
        output.GetStringBuilder().Clear();
        Run("$s << 'd';puts $s.count('a-z');$old=$s.b;$hash={$s=>9};$s.setbyte(0,90);puts $s.count('a-z'),$old.inspect,$hash['abcd']");
        Assert.Equal("4\n3\n\"abcd\"\n9\n", output.ToString());
    }

    private static void AssertOracle(string source, string hash, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(hash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
