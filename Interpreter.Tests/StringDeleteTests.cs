using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringDeleteTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeMatrix(bool json, bool optimize)
    {
        const string source = """
            raws=["", "abcaba", "a-z^\\", "\x00a\x00", "éêëàa", "水火😀😁", "e\u{301}", "\xFFa", "abca\xFF", "a\xC3", "\xC3\xA9\x80", "\xED\xA0\x80", "\xE1\x80", "\x80z"]
            patterns=["", "a", "^", "-", "\\", "aa", "ab", "a-z", "^a", "^^", "^-", "^\\", "a-", "-a", "\\^", "\\-", "a\\-z", "a-\\z", "z-a", "a-b-c", "a--", "--a", "^z-a", "é", "é-ë", "ë-é", "^é", "é水", "^水", "水-火", "😀-😁", "\xFF", "\xC3", "a-\xFF"]
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             ["UTF-8","US-ASCII","BINARY"].each do |ptag|
              raws.each do |raw|
               patterns.each do |pat|
                [[],[""],["a-z"],["^a"],["é水"],["^é"]].each do |rest|
                 s=raw.b.force_encoding(tag);p=pat.b.force_encoding(ptag)
                 begin;out=s.delete(p,*rest) {raise "block"};puts out.inspect,out.encoding.name,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                 puts s.inspect,s.valid_encoding?,s.ascii_only?
                 begin;out=s.delete!(p,*rest) {raise "block"};puts out==s,out==nil;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                 puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?
                end
               end
              end
             end
            end
            # Native high-codepoint table ordering is deliberately not mathematical intersection.
            ["^a","^é","水火","é水"].each do |a|
             ["^a","^é","水火","é水"].each do |b|
              puts "aé水火".delete(a,b).inspect
             end
            end
            # Full byte domain with real UTF8, USASCII and binary tags.
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             i=0
             while i<256
              s="a";s.setbyte(0,i);s.force_encoding(tag)
              ["", "a", "^a",s,s.b].each do |p|
               begin;puts s.delete(p).inspect;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
              end
              i=i+1
             end
            end
            """;
        AssertOracle(source, "24777ff3bce42d6ea44bc2ba67146d2e86f176f514d87b2957cc7a465d0a3e22", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeCallbacks(bool json, bool optimize)
    {
        const string source = """
            class DeletePattern
             def initialize(value,replacement,tag);@value=value;@replacement=replacement;@tag=tag;end
             def to_str
              puts "coerce"
              $s.replace(@replacement).force_encoding(@tag)
              @value
             end
             private :to_str
             def to_s;raise "to_s";end
            end
            class DeleteLater
             def to_str
              puts "later";$p.replace("z").force_encoding("BINARY");$s.replace("éa").force_encoding("UTF-8");"^a"
             end
            end
            class DeleteSelf
             def to_str;puts "self";$s;end
            end
            class DeleteBad
             def to_str;puts "bad";$s.clear;nil;end
            end
            class DeleteRaises
             def to_str;puts "raise";$s.replace("changed");raise "conversion failure";end
            end
            $s="old";puts $s.delete(DeletePattern.new("é", "éaé", "UTF-8")).inspect,$s.inspect
            $s="old";puts $s.delete!(DeletePattern.new("é", "éaé", "UTF-8")).inspect,$s.inspect
            $s="old";puts $s.delete(DeletePattern.new("a-z", "abcé", "UTF-8")).inspect,$s.inspect
            $s="old";puts $s.delete!(DeletePattern.new("a-z", "abcé", "UTF-8")).inspect,$s.inspect
            $s="old";$p="éa";puts $s.delete($p,DeleteLater.new).inspect,$s.inspect,$p.inspect
            $s="old";$p="éa";puts $s.delete!($p,DeleteLater.new).inspect,$s.inspect,$p.inspect
            $s="abc";puts $s.delete(DeleteSelf.new).inspect,$s.inspect
            $s="abc";puts $s.delete!(DeleteSelf.new).inspect,$s.inspect
            $s="abc";puts $s.delete!(DeletePattern.new("a","","UTF-8"))==nil,$s.inspect
            $s="";puts $s.delete(DeleteRaises.new).inspect,$s.delete!(DeleteRaises.new)==nil
            $s="old";begin;$s.delete!("z-a",DeleteRaises.new);rescue ArgumentError=>e;puts e.message,$s.inspect;end
            $s="old";begin;$s.delete!("",DeleteRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            $s="old";begin;$s.delete!(DeleteBad.new,DeleteRaises.new);rescue TypeError=>e;puts e.message,$s.inspect;end
            [nil,true,false,1,[],{}].each do |p|
             begin;"abc".delete(p);rescue TypeError=>e;puts e.message;end
            end
            puts "".delete.inspect,"".delete! == nil
            begin;"abc".delete;rescue ArgumentError=>e;puts e.message;end
            begin;"abc".delete!;rescue ArgumentError=>e;puts e.message;end
            $s="old";$out=$s.delete!("é",DeletePattern.new("^x","éaé","BINARY"));puts $out==nil,$s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?
            $s="old";begin;puts $s.delete!("é",DeletePattern.new("^x","éaé","US-ASCII"));rescue ArgumentError=>e;puts e.message;end
            # Prime all caches before partial failure, ensuring original length and prefix effects.
            ["abca\xFF", "aébc\xFF", "aaa\xC3"].each do |raw|
             s=raw.b.force_encoding("UTF-8");s.length;s.inspect;s.valid_encoding?;saved=s.b;hash={s=>7}
             begin;s.delete!("a");rescue ArgumentError=>e;puts e.message;end
             puts s.inspect,s.length,s.valid_encoding?,s.ascii_only?,saved.inspect,hash[saved]
            end
            """;
        AssertOracle(source, "55d272eb5af1f461cf1f17b40058fac9f32dfa42f3908a72fa062fc7e0f37b29", json, optimize);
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
            s="éaé";puts s.delete("é"),s.delete!("é"),s
            class String;def delete!(*args);"override bang";end;end
            puts "ab".delete("a")
            class << s
             def delete(*args);"singleton";end
            end
            puts s.delete
            class String;def delete(*args);"class";end;end
            puts "abc".delete,s.delete
            class String;private :delete;end
            begin;"a".delete("a");rescue NoMethodError;puts "private";end
            puts s.delete
            """;
        AssertOracle(source, "b9e8412293ca16ba3a956918b30d0a996c2073f438ad534198aa1438b92d9a0a", json, optimize);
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
        Run("class DeleteSubclass < String;end;$subclass=DeleteSubclass;$seed=''");
        var type = Reference("$seed").GetType();
        var encoding = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.PropertyType, typeof(byte[])], null)!;
        var frozenProperty = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var tag in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var raw in new byte[][] { [], [(byte)'a',(byte)'b',(byte)'c'], [0xC3,0xA9,(byte)'a',0xC3,0xA9], [(byte)'a',(byte)'b',(byte)'c',(byte)'a',0xFF] })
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
                 begin;out=$s.delete(p);puts out.inspect,out.class,out==nil,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError,FrozenError=>e;puts e.class;end
                end
                ["z-a", "a"].each do |p|
                 begin;out=$s.delete!(p);puts out==nil,out==$s;rescue ArgumentError,Encoding::CompatibilityError,FrozenError=>e;puts e.class;end
                end
                begin;out=$s.delete!;puts out==nil;rescue ArgumentError,FrozenError=>e;puts e.class;end
                puts $s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?,$saved.inspect,$base.inspect,$hash[$base]
                """);
            Assert.Equal(raw, borrowed);
        }
        Assert.Equal("e2ef4e9e62f9e41876969be6482e3d7afa308294469bf145b1c1537dba637c81", Hash(output.ToString()));
        output.GetStringBuilder().Clear();
        // Unique owned backing with spare capacity must respect logical length;
        // snapshots and copied Hash keys must survive successful compaction.
        Run("$s='';$s << 'abca';$s.length;$s.valid_encoding?;$s.ascii_only?;$s.inspect;$saved=$s.b;$hash={$s=>7};puts $s.delete!('a').inspect,$s.length,$saved.inspect,$hash['abca'];$s << 'd';puts $s.inspect,$s.delete('d').inspect,$s.inspect");
        Assert.Equal("\"bc\"\n2\n\"abca\"\n7\n\"bcd\"\n\"bc\"\n\"bcd\"\n", output.ToString());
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
