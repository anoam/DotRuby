using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringSqueezeTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeMatrix(bool json, bool optimize)
    {
        const string source = """
            raws=["", "aaabbcccaaa", "a-z^\\", "\x00a\x00", "ééêêëàaa", "水水火火😀😀😁", "e\u{301}", "\xFFa", "abca\xFF", "a\xC3", "\xC3\xA9\x80", "\xED\xA0\x80", "\xE1\x80", "\x80z"]
            patterns=["", "a", "^", "-", "\\", "aa", "ab", "a-z", "^a", "^^", "^-", "^\\", "a-", "-a", "\\^", "\\-", "a\\-z", "a-\\z", "z-a", "a-b-c", "a--", "--a", "^z-a", "é", "é-ë", "ë-é", "^é", "é水", "^水", "水-火", "😀-😁", "\xFF", "\xC3", "a-\xFF"]
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             ["UTF-8","US-ASCII","BINARY"].each do |ptag|
              raws.each do |raw|
               patterns.each do |pat|
                [[],[""],["a-z"],["^a"],["é水"],["^é"]].each do |rest|
                 s=raw.b.force_encoding(tag);p=pat.b.force_encoding(ptag)
                 begin;out=s.squeeze(p,*rest) {raise "block"};puts out.inspect,out.encoding.name,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                 puts s.inspect,s.valid_encoding?,s.ascii_only?
                 begin;out=s.squeeze!(p,*rest) {raise "block"};puts out==s,out==nil;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                 puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?
                end
               end
              end
             end
            end
            # Native high-codepoint table ordering is deliberately not mathematical intersection.
            ["^a","^é","水火","é水"].each do |a|
             ["^a","^é","水火","é水"].each do |b|
              puts "aaéé水水火火".squeeze(a,b).inspect
             end
            end
            # Full byte domain with real UTF8, USASCII and binary tags.
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             i=0
             while i<256
              s="aa";s.setbyte(0,i);s.setbyte(1,i);s.force_encoding(tag)
              begin;puts s.squeeze.inspect;rescue ArgumentError=>e;puts e.class,e.message;end
              ["", "a", "^a",s,s.b].each do |p|
               begin;puts s.squeeze(p).inspect;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
              end
              i=i+1
             end
            end
            """;
        AssertOracle(source, "86212e7517d23286f8aed2fbada966d2f3888bd0dee19b6d4306fc6656ab6e1f", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeCallbacks(bool json, bool optimize)
    {
        const string source = """
            class SqueezePattern
             def initialize(value,replacement,tag);@value=value;@replacement=replacement;@tag=tag;end
             def to_str;puts "coerce";$s.replace(@replacement).force_encoding(@tag);@value;end
             private :to_str
             def to_s;raise "to_s";end
            end
            class SqueezeLater
             def to_str;puts "later";$p.replace("z").force_encoding("BINARY");$s.replace("ééaa").force_encoding("UTF-8");"^a";end
            end
            class SqueezeSelf
             def to_str;puts "self";$s;end
            end
            class SqueezeBad
             def to_str;puts "bad";$s.clear;nil;end
            end
            class SqueezeRaises
             def to_str;puts "raise";$s.replace("changed");raise "conversion failure";end
            end
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             ["", "old", "ééaa", "aaabbb"].each do |initial|
              ["", "a", "é", "^a"].each do |pattern|
               $s=initial.b.force_encoding(tag);begin;out=$s.squeeze(SqueezePattern.new(pattern,"ééaa","UTF-8"));puts out.inspect,out.encoding.name,$s.inspect;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
               $s=initial.b.force_encoding(tag);begin;out=$s.squeeze!(SqueezePattern.new(pattern,"ééaa","UTF-8"));puts out==nil,$s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
              end
             end
            end
            $s="old";$p="éa";puts $s.squeeze($p,SqueezeLater.new).inspect,$s.inspect,$p.inspect
            $s="old";$p="éa";puts $s.squeeze!($p,SqueezeLater.new)==nil,$s.inspect,$p.inspect
            $s="aabb";puts $s.squeeze(SqueezeSelf.new).inspect,$s.inspect
            $s="aabb";puts $s.squeeze!(SqueezeSelf.new).inspect,$s.inspect
            $s="abc";puts $s.squeeze!(SqueezePattern.new("a","","UTF-8"))==nil,$s.inspect
            $s="";begin;$s.squeeze(SqueezeRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            $s="";begin;$s.squeeze!(SqueezeRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            $s="old";begin;$s.squeeze!("z-a",SqueezeRaises.new);rescue ArgumentError=>e;puts e.message,$s.inspect;end
            $s="old";begin;$s.squeeze!(SqueezeBad.new,SqueezeRaises.new);rescue TypeError=>e;puts e.message,$s.inspect;end
            [nil,true,false,1,[],{}].each do |p|
             begin;"".squeeze(p);rescue TypeError=>e;puts e.message;end
            end
            puts "".squeeze.inspect,"".squeeze! == nil,"aaabbb".squeeze.inspect
            # Capture the byte-mode flag before callbacks, then retain the final scan encoding.
            $s="old";puts $s.squeeze!("é",SqueezePattern.new("^x","ééaa","BINARY"))==nil,$s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?
            ["aaabc\xFF", "éébc\xFF", "aaa\xC3"].each do |raw|
             [[],["a"],["^x"]].each do |patterns|
              s=raw.b.force_encoding("UTF-8");s.length;s.inspect;s.valid_encoding?;saved=s.b;hash={s=>7}
              begin;s.squeeze!(*patterns);rescue ArgumentError=>e;puts e.message;end
              puts s.inspect,s.length,s.valid_encoding?,s.ascii_only?,saved.inspect,hash[saved]
             end
            end
            """;
        AssertOracle(source, "a87dd77a26d2123470b9af74fcbddecbaa4d50ec9ac0d037e76f808b49c32144", json, optimize);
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
             def count(*args);raise "count";end
             def dup;raise "dup";end
            end
            s="éaé";puts s.squeeze("é"),s.squeeze!("é"),s
            class String;def squeeze!(*args);"override bang";end;end
            puts "ab".squeeze("a")
            class << s
             def squeeze(*args);"singleton";end
            end
            puts s.squeeze
            class String;def squeeze(*args);"class";end;end
            puts "abc".squeeze,s.squeeze
            class String;private :squeeze;end
            begin;"a".squeeze("a");rescue NoMethodError;puts "private";end
            puts s.squeeze
            """;
        AssertOracle(source, "0e59d735957f499366a980dcbfcce9ca18d34ef053defe0e317dcfddfb270551", json, optimize);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenSubclassBorrowedSnapshotsAndPrimedCaches(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(string name) => globals[name]!.GetType().GetProperty("Reference")!.GetValue(globals[name])!;
        Run("class SqueezeSubclass < String;end;$subclass=SqueezeSubclass;$seed=''");
        var type = Reference("$seed").GetType();
        var encoding = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.PropertyType, typeof(byte[])], null)!;
        var frozenProperty = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var tag in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var raw in new byte[][] { [], [(byte)'a',(byte)'a',(byte)'b'], [0xC3,0xA9,0xC3,0xA9,(byte)'a'], [(byte)'a',(byte)'a',(byte)'b',(byte)'b',0xFF] })
        foreach (var frozen in new[] { false, true })
        {
            Run("$seed=''.force_encoding('" + tag + "')");
            var borrowed = raw.ToArray();
            var source = constructor.Invoke([Reference("$subclass"), encoding.GetValue(Reference("$seed")), borrowed]);
            globals["$s"] = wrap.Invoke(null, [source]);
            Run("$s.length;$s.valid_encoding?;$s.ascii_only?;$s.inspect;$saved=$s.b;$base=$s.to_s;$hash={$base=>9}");
            frozenProperty.SetValue(source, frozen);
            Run("""
                ["a","a-z","^a","","é","z-a"].each do |p|
                 begin;out=$s.squeeze(p);puts out.inspect,out.class,out==nil,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError,FrozenError=>e;puts e.class;end
                end
                ["z-a", "a"].each do |p|
                 begin;out=$s.squeeze!(p);puts out==nil,out==$s;rescue ArgumentError,Encoding::CompatibilityError,FrozenError=>e;puts e.class;end
                end
                begin;out=$s.squeeze!;puts out==nil;rescue ArgumentError,FrozenError=>e;puts e.class;end
                puts $s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?,$saved.inspect,$base.inspect,$hash[$base]
                """);
            Assert.Equal(raw, borrowed);
        }
        Assert.Equal("3a3cb61f8fb1fea26e14056f13918ed881485feab090c53f7bd8c8850f371ee1", Hash(output.ToString()));
        output.GetStringBuilder().Clear();
        // Reference checks do not rely on Ruby equality or unsupported helpers.
        Run("$seed='';$baseClass=String");
        var frozenSource = constructor.Invoke([Reference("$subclass"), encoding.GetValue(Reference("$seed")), new byte[] { (byte)'a', (byte)'a' }]);
        frozenProperty.SetValue(frozenSource, true);
        globals["$frozen"] = wrap.Invoke(null, [frozenSource]);
        Run("$copy=$frozen.squeeze;$unchanged=$frozen.squeeze('');$copy << 'b'");
        Assert.NotSame(frozenSource, Reference("$copy"));
        Assert.NotSame(frozenSource, Reference("$unchanged"));
        Assert.NotSame(Reference("$copy"), Reference("$unchanged"));
        Assert.False((bool)frozenProperty.GetValue(Reference("$copy"))!);
        Assert.Same(Reference("$baseClass"), type.GetProperty("Class")!.GetValue(Reference("$copy")));
        Run("$s='aabb';$out=$s.squeeze!");
        Assert.Same(Reference("$s"), Reference("$out"));
        // Unique owned backing with spare capacity must respect logical length;
        // snapshots and copied Hash keys must survive successful compaction.
        Run("$s='';$s << 'aaabb';$s.length;$s.valid_encoding?;$s.ascii_only?;$s.inspect;$saved=$s.b;$hash={$s=>7};puts $s.squeeze!('a').inspect,$s.length,$saved.inspect,$hash['aaabb'];$s << 'd';puts $s.inspect,$s.squeeze('d').inspect,$s.inspect");
        Assert.Equal("\"abb\"\n3\n\"aaabb\"\n7\n\"abbd\"\n\"abbd\"\n\"abbd\"\n", output.ToString());
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static void AssertOracle(string source, string hash, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null)
            .PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(hash, Hash(output.ToString()));
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
