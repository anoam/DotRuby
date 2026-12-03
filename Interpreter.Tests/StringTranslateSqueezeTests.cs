using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringTranslateSqueezeTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void GrammarEncodingsAndTranslatedRuns(bool json, bool optimize)
    {
        const string source = """
            raws=["", "aaabbbaa", "axxaaxa", "ééaêê水水火😀😀", "\x00aa", "aa\xFF", "\xC3\xA9\x80", "\xED\xA0\x80"]
            patterns=["", "ab", "^a", "^a水", "aba", "a-c", "z-a", "a-b-c", "\\^", "é-ë", "水火", "😀-😁", "\xFF"]
            replacements=["", "x", "xy", "^x", "xz-a", "x\xFF", "é", "水", "\u{D7FF}-\u{E002}"]
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             raws.each do |raw|
              patterns.each do |pattern|
               replacements.each do |replacement|
                s=raw.b.force_encoding(tag);a=pattern.b.force_encoding(tag);b=replacement.b.force_encoding(tag)
                begin;out=s.tr_s(a,b) {raise "block"};puts out.inspect,out.encoding.name,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                begin;out=s.tr_s!(a,b) {raise "block"};puts out==nil;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?
               end
              end
             end
            end
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             ["UTF-8","US-ASCII","BINARY"].each do |atag|
              ["UTF-8","US-ASCII","BINARY"].each do |btag|
               ["a", "ab", "bb", "\x00", "é"].each do |raw|
                ["a", "z", "^a", "^a水"].each do |pattern|
                 ["x", "é", "\xFF"].each do |replacement|
                  s=raw.b.force_encoding(tag);a=pattern.b.force_encoding(atag);b=replacement.b.force_encoding(btag)
                  begin;out=s.tr_s!(a,b);puts out==nil,s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                 end
                end
               end
              end
             end
            end
            puts "xxaaxxaa".tr_s("a","x"),"aaxxaa".tr_s("a","a"),"水水火火".tr_s("^a","x"),"水水火火".tr_s("^a水","x")
            puts "abcde".tr_s("a-e","\u{D7FF}-\u{E002}").inspect
            # Existing tr-generated states are inputs, never normalized before scalar scanning.
            ["a".tr("^x","é"),"a".tr("^x","Ã")+"a".tr("^x","©"),"bb".tr("a-e","\u{D7FF}-\u{E002}")].each do |s|
             saved=s.b;s.length;s.inspect
             begin;out=s.tr_s!("^a","x");puts out==nil;rescue ArgumentError=>e;puts e.class,e.message;end
             puts s.dump,s.encoding.name,s.valid_encoding?,s.ascii_only?,s.length,saved.dump
            end
            """;
        AssertOracle(source, "9580a3dc6e1d2a60edc81317f13a101f1b2b72aaca9e7ce00c1e6af095884d3c", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CallbacksLazyErrorsAndAtomicity(bool json, bool optimize)
    {
        const string source = """
            class TrPattern
             def initialize(label,value,live,tag);@label=label;@value=value;@live=live;@tag=tag;end
             def to_str;puts @label;$s.replace(@live).force_encoding(@tag);@value;end
             private :to_str
             def to_s;raise "to_s";end
            end
            class TrLater
             def to_str;puts "later";$p.replace("ab");$s.replace("éaa").force_encoding("BINARY");"水";end
            end
            class TrBad
             def to_str;puts "bad";$s.clear;nil;end
            end
            class TrRaises
             def to_str;puts "raise";$s.replace("changed");raise "failure";end
            end
            class TrSelf
             def to_str;puts "self";$s;end
            end
            ["", "abc", "éaa"].each do |initial|
             ["UTF-8", "BINARY", "US-ASCII"].each do |tag|
              ["", "a", "^x", "z-a", "é"].each do |pattern|
               ["", "x", "é", "xz-a", "x\xFF"].each do |replacement|
                $s=initial.b.force_encoding(tag)
                begin;out=$s.tr_s(TrPattern.new("from",pattern,"aaé","UTF-8"),TrPattern.new("to",replacement,"éaa","BINARY"));puts out.inspect,out.encoding.name,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                puts $s.inspect,$s.encoding.name
                $s=initial.b.force_encoding(tag)
                begin;out=$s.tr_s!(TrPattern.new("from",pattern,"aaé","UTF-8"),TrPattern.new("to",replacement,"éaa","BINARY"));puts out==nil,$s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message,$s.inspect;end
               end
              end
             end
            end
            $s="old";$p="z-a";begin;puts $s.tr_s!($p,TrLater.new).inspect;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            $s="abc";begin;$s.tr_s!("z-a",TrRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            $s="";begin;$s.tr_s!(TrBad.new,TrRaises.new);rescue TypeError=>e;puts e.message,$s.inspect;end
            $s="abc";puts $s.tr_s!(TrPattern.new("clear","z-a","","UTF-8"),TrPattern.new("second","z-a","","UTF-8"))==nil
            $s="abc";puts $s.tr_s(TrSelf.new,"x").inspect,$s.inspect
            $s="abc";puts $s.tr_s!(TrSelf.new,"x").inspect,$s.inspect
            ["a", "ab", "", "^a"].each do |a|
             ["xz-a", "x\xFF", "x-\xFF", "^z-a", "\\"].each do |b|
              begin;puts "abé".tr_s(a,b).inspect;rescue ArgumentError=>e;puts e.message;end
             end
            end
            [nil,true,false,1,[],{}].each do |bad|
             begin;"".tr_s(bad,TrRaises.new);rescue TypeError=>e;puts e.message;end
             begin;"".tr_s("z-a",bad);rescue TypeError=>e;puts e.message;end
            end
            ["aaab\xFF", "éab\xFF"].each do |raw|
             s=raw.b.force_encoding("UTF-8");s.length;s.valid_encoding?;saved=s.b;h={s=>7}
             begin;s.tr_s!("a","x");rescue ArgumentError=>e;puts e.message;end
             puts s.inspect,s.length,s.valid_encoding?,s.ascii_only?,saved.inspect,h[saved]
             begin;s.tr_s!("a","");rescue ArgumentError=>e;puts e.message;end
             puts s.inspect,s.length,s.valid_encoding?,s.ascii_only?,saved.inspect,h[saved]
            end
            """;
        AssertOracle(source, "94d4d95c053ed70c80298b9ee69655fc62a875ead8e2b25a8667be44844023ae", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NativeHelpersAndOrdinaryDispatch(bool json, bool optimize)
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
             def count(*args);raise "count";end
             def delete!(*args);raise "delete";end
             def tr(*args);raise "tr";end
             def squeeze!(*args);raise "squeeze";end
             def dup;raise "dup";end
            end
            s="éabcé";puts s.tr_s("a-c","x-z"),s.tr_s!("^a",""),s
            class String;def tr_s!(*args);"override bang";end;end
            puts "abc".tr_s("a-c","x-z")
            class << s
             def tr_s(*args);"singleton";end
            end
            puts s.tr_s("a","b")
            class String;def tr_s(*args);"class";end;end
            puts "abc".tr_s("a","b"),s.tr_s("a","b")
            class String;private :tr_s;end
            begin;"a".tr_s("a","b");rescue NoMethodError;puts "private";end
            puts s.tr_s("a","b")
            """;
        AssertOracle(source, "980a73048349e2ce2da970d00489b76024f2c66117097bab4c7ce338f586cb65", json, optimize);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenIdentitySubclassAndBorrowedStorage(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(string name) => globals[name]!.GetType().GetProperty("Reference")!.GetValue(globals[name])!;
        Run("class TrSubclass < String;end;$subclass=TrSubclass;$seed='';$baseClass=String");
        var type = Reference("$seed").GetType();
        var encoding = type.GetProperty("Encoding")!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), encoding.PropertyType, typeof(byte[])], null)!;
        var frozenProperty = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var tag in new[] { "UTF-8", "US-ASCII", "BINARY" })
        foreach (var raw in new byte[][] { [], [(byte)'a',(byte)'b'], [0xC3,0xA9,(byte)'a'], [(byte)'a',(byte)'b',0xFF] })
        foreach (var frozen in new[] { false, true })
        {
            Run("$seed=''.force_encoding('" + tag + "')");
            var borrowed = raw.ToArray();
            var source = constructor.Invoke([Reference("$subclass"), encoding.GetValue(Reference("$seed")), borrowed]);
            globals["$s"] = wrap.Invoke(null, [source]);
            Run("$s.length;$s.valid_encoding?;$s.ascii_only?;$s.inspect;$saved=$s.b;$base=$s.to_s;$hash={$base=>9}");
            frozenProperty.SetValue(source, frozen);
            Run("""
                ["a", "^x", "z-a", ""].each do |a|
                 ["", "x", "é", "xz-a"].each do |b|
                  begin;out=$s.tr_s(a,b);puts out.inspect,out.class,out.encoding.name,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError,FrozenError=>e;puts e.class;end
                  begin;out=$s.tr_s!(a,b);puts out==nil;rescue ArgumentError,Encoding::CompatibilityError,FrozenError=>e;puts e.class;end
                  puts $s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?
                 end
                end
                puts $saved.inspect,$base.inspect,$hash[$base]
                """);
            Assert.Equal(raw, borrowed);
        }
        Assert.Equal("d4497f9130ab233eb1f7f721d29e4afdf67748ac83e06d55c23ab9016a929398", Hash(output.ToString()));
        output.GetStringBuilder().Clear();
        var original = constructor.Invoke([Reference("$subclass"), encoding.GetValue(Reference("$seed")), new byte[] { (byte)'a' }]);
        frozenProperty.SetValue(original, true);
        globals["$frozen"] = wrap.Invoke(null, [original]);
        Run("$copy=$frozen.tr_s('a','x');$unchanged=$frozen.tr_s('z','y');$copy << 'b'");
        Assert.NotSame(original, Reference("$copy"));
        Assert.NotSame(original, Reference("$unchanged"));
        Assert.Same(Reference("$baseClass"), type.GetProperty("Class")!.GetValue(Reference("$copy")));
        Assert.False((bool)frozenProperty.GetValue(Reference("$copy"))!);
        Run("$s='ab';$out=$s.tr_s!('a','a')");
        Assert.Same(Reference("$s"), Reference("$out"));
        Run("$s='';$s << 'abc';$s.length;$s.inspect;$saved=$s.b;$h={$s=>7};puts $s.tr_s!('a-c','x-z').inspect,$s.length,$saved.inspect,$h['abc'];$s << 'd';puts $s.inspect");
        Assert.Equal("\"xyz\"\n3\n\"abc\"\n7\n\"xyzd\"\n", output.ToString());
    }

    private static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static void AssertOracle(string source, string hash, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null).PrepareBytecode(source, useJson: json);
        script.Execute();
        Assert.Equal(hash, Hash(output.ToString()));
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
