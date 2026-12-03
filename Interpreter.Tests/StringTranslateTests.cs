using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringTranslateTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeOrderedGrammarAndEncodingMatrix(bool json, bool optimize)
    {
        const string source = """
            raws=["", "abcz-^\\", "éêëa", "水火😀😁", "\x00aa", "ab\xFF", "\xC3\xA9\x80", "\xED\xA0\x80"]
            patterns=["", "a", "^", "^a", "^^", "^-", "a-z", "z-a", "a-b-c", "aba", "baab", "--a", "a-", "-a", "a--", "\\^", "\\-", "a\\-z", "a-\\z", "é-ë", "ë-é", "^é", "水火", "^水", "😀-😁", "\xFF", "a\xFF"]
            replacements=["", "x", "xy", "^x", "a-c", "z-a", "xz-a", "x\xFF", "\\-", "é", "水", "😀-😁", "\u{D7FF}-\u{E001}", "\xFF"]
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             raws.each do |raw|
              patterns.each do |pattern|
               replacements.each do |replacement|
                s=raw.b.force_encoding(tag);a=pattern.b.force_encoding(tag);b=replacement.b.force_encoding(tag)
                begin;out=s.tr(a,b) {raise "block"};puts out.inspect,out.encoding.name,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                begin;out=s.tr!(a,b) {raise "block"};puts out==nil;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?
               end
              end
             end
            end
            # Mixed tags include compatibility checks that observe stale ranges.
            ["UTF-8","US-ASCII","BINARY"].each do |tag|
             ["UTF-8","US-ASCII","BINARY"].each do |atag|
              ["UTF-8","US-ASCII","BINARY"].each do |btag|
               ["a", "é", "\xFF"].each do |raw|
                ["a", "^x", "é"].each do |pattern|
                 ["a", "é", "\xFF"].each do |replacement|
                  s=raw.b.force_encoding(tag);a=pattern.b.force_encoding(atag);b=replacement.b.force_encoding(btag)
                  begin;out=s.tr!(a,b);puts out==nil,s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                 end
                end
               end
              end
             end
            end
            puts "abcde".tr("a-e","\u{D7FF}-\u{E002}").inspect
            puts "\u{D7FE}\u{D7FF}\u{E000}\u{E001}".tr("\u{D7FE}-\u{E001}","abcd").inspect
            """;
        AssertOracle(source, "ff45238f7ac1650c5b805d657fee18188b91dc04d84f59524e52b6ea2a16258d", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeCallbacksAndLazyErrors(bool json, bool optimize)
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
                begin;out=$s.tr(TrPattern.new("from",pattern,"aaé","UTF-8"),TrPattern.new("to",replacement,"éaa","BINARY"));puts out.inspect,out.encoding.name,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
                puts $s.inspect,$s.encoding.name
                $s=initial.b.force_encoding(tag)
                begin;out=$s.tr!(TrPattern.new("from",pattern,"aaé","UTF-8"),TrPattern.new("to",replacement,"éaa","BINARY"));puts out==nil,$s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message,$s.inspect;end
               end
              end
             end
            end
            $s="old";$p="z-a";begin;puts $s.tr!($p,TrLater.new).inspect;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            $s="abc";begin;$s.tr!("z-a",TrRaises.new);rescue RuntimeError=>e;puts e.message,$s.inspect;end
            $s="";begin;$s.tr!(TrBad.new,TrRaises.new);rescue TypeError=>e;puts e.message,$s.inspect;end
            $s="abc";puts $s.tr!(TrPattern.new("clear","z-a","","UTF-8"),TrPattern.new("second","z-a","","UTF-8"))==nil
            $s="abc";puts $s.tr(TrSelf.new,"x").inspect,$s.inspect
            $s="abc";puts $s.tr!(TrSelf.new,"x").inspect,$s.inspect
            ["a", "ab", "", "^a"].each do |a|
             ["xz-a", "x\xFF", "x-\xFF", "^z-a", "\\"].each do |b|
              begin;puts "abé".tr(a,b).inspect;rescue ArgumentError=>e;puts e.message;end
             end
            end
            [nil,true,false,1,[],{}].each do |bad|
             begin;"".tr(bad,TrRaises.new);rescue TypeError=>e;puts e.message;end
             begin;"".tr("z-a",bad);rescue TypeError=>e;puts e.message;end
            end
            ["aaab\xFF", "éab\xFF"].each do |raw|
             s=raw.b.force_encoding("UTF-8");s.length;s.valid_encoding?;saved=s.b;h={s=>7}
             begin;s.tr!("a","x");rescue ArgumentError=>e;puts e.message;end
             puts s.inspect,s.length,s.valid_encoding?,s.ascii_only?,saved.inspect,h[saved]
             begin;s.tr!("a","");rescue ArgumentError=>e;puts e.message;end
             puts s.inspect,s.length,s.valid_encoding?,s.ascii_only?,saved.inspect,h[saved]
            end
            """;
        AssertOracle(source, "12ca2d982661683c2047c21e6bf32a295eaf29d35a88b2a265e916b11f6d2f68", json, optimize);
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
             def count(*args);raise "count";end
             def delete!(*args);raise "delete";end
             def dup;raise "dup";end
            end
            s="éabcé";puts s.tr("a-c","x-z"),s.tr!("^a",""),s
            class String;def tr!(*args);"override bang";end;end
            puts "abc".tr("a-c","x-z")
            class << s
             def tr(*args);"singleton";end
            end
            puts s.tr("a","b")
            class String;def tr(*args);"class";end;end
            puts "abc".tr("a","b"),s.tr("a","b")
            class String;private :tr;end
            begin;"a".tr("a","b");rescue NoMethodError;puts "private";end
            puts s.tr("a","b")
            """;
        AssertOracle(source, "980a73048349e2ce2da970d00489b76024f2c66117097bab4c7ce338f586cb65", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeNewCoderangeInterop(bool json, bool optimize)
    {
        const string source = """
            [0,1,2].each do |kind|
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case0"
             begin;r=s.length;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case1"
             begin;r=s.chr;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case2"
             begin;r=s.reverse;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case3"
             begin;r=(s.reverse!;s);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case4"
             begin;r=s.slice(0);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case5"
             begin;r=s.slice(1);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case6"
             begin;r=s.slice(0,1);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case7"
             begin;r=s.slice(-1);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case8"
             begin;r=s.slice(0..0);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case9"
             begin;r=s.slice!(0);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case10"
             begin;r=s.slice!(1);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case11"
             begin;r=(s[0]="x";s);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case12"
             begin;r=(s[1]="x";s);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case13"
             begin;r=s.index("é");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case14"
             begin;r=s.rindex("é");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case15"
             begin;r=s.insert(1,"x");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case16"
             begin;r=s.ljust(3,"x");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case17"
             begin;r=s.rjust(3,"x");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case18"
             begin;r=s.center(3,"x");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case19"
             begin;r=s.downcase;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case20"
             begin;r=s.upcase;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case21"
             begin;r=s.capitalize;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case22"
             begin;r=s.swapcase;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case23"
             begin;r=s.casecmp("é");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case24"
             begin;r=s.count("é");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case25"
             begin;r=s.delete("é");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case26"
             begin;r=s.squeeze;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case27"
             begin;r=s.b;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case28"
             begin;r="".replace(s);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case29"
             begin;r=s.force_encoding("UTF-8");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case30"
             begin;r="#{s}";if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case31"
             begin;r="x#{s}";if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case32"
             begin;r=s+"é";if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "case33"
             begin;r=(s<<"é";s);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            end
            s="a".tr("^x","é");b=s.b;puts s==b,b==s
            s="AéB";s.valid_encoding?;s.slice!(1,1);b=s.b;puts s==b,b==s
            s="a".tr("^x","Ã")+"a".tr("^x","©");puts s;puts "#{s}";puts s.ascii_only?,s.length
            [0,1,2].each do |kind|
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra0"
             begin;r=s.byteslice(0,1);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra1"
             begin;r=s.byteslice(0,2);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra2"
             begin;r=s.byteslice(1,2);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra3"
             begin;r=s.delete_prefix("");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra4"
             begin;r=s.delete_suffix("");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra5"
             begin;r=(s+"x").delete_suffix("x");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra6"
             begin;r=s.chop;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra7"
             begin;r=s.rstrip;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra8"
             begin;r=s.strip;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra9"
             begin;r=(s+"x").index("x");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra10"
             begin;r=(s+"x").rindex("x");if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra11"
             begin;r="a".ljust(4,s);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra12"
             begin;r="a".rjust(4,s);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra13"
             begin;r="a".center(4,s);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra14"
             begin;r=s.reverse.chr;if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra15"
             begin;r=s.reverse.slice(0);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
             if kind==0;s="a".tr("^x","é");else;if kind==1;s="a".tr("^x","Ã")+"a".tr("^x","©");else;s="bb".tr("a-e","\u{D7FF}-\u{E002}");end;end
             puts "extra16"
             begin;r=s.reverse.slice(1);if r.class==String;puts r.dump,r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length;else;puts r;end;rescue ArgumentError,Encoding::CompatibilityError,IndexError=>e;puts e.class,e.message;end
             puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            end
            # Equal-length unequal bytes still observe comparable encodings before memcmp.
            s="a".tr("a","\u{D7FF}-\u{E001}");t="abc".b;puts t==s,s.ascii_only?,s.valid_encoding?
            s="abcde".tr("a-e","\u{D7FF}-\u{E002}")
            r="bb".tr("a-e","\u{D7FF}-\u{E002}").reverse
            [s,s+"Z",r,r+"Z"].each do |value|
             puts value.index("",1),value.rindex("",-1),value.dump,value.length,value.valid_encoding?,value.ascii_only?
            end
            s=" "+("a".tr("^x","é"))+" "
            begin;r=s.lstrip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","é"))+" "
            begin;r=(s.lstrip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","é"))+" "
            begin;r=s.rstrip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","é"))+" "
            begin;r=(s.rstrip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","é"))+" "
            begin;r=s.strip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","é"))+" "
            begin;r=(s.strip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","é"))+" "
            begin;r=(s.chop!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","é"))+" "
            begin;r=(s.delete_suffix!(" ");s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","Ã")+"a".tr("^x","©"))+" "
            begin;r=s.lstrip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","Ã")+"a".tr("^x","©"))+" "
            begin;r=(s.lstrip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","Ã")+"a".tr("^x","©"))+" "
            begin;r=s.rstrip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","Ã")+"a".tr("^x","©"))+" "
            begin;r=(s.rstrip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","Ã")+"a".tr("^x","©"))+" "
            begin;r=s.strip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","Ã")+"a".tr("^x","©"))+" "
            begin;r=(s.strip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","Ã")+"a".tr("^x","©"))+" "
            begin;r=(s.chop!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("a".tr("^x","Ã")+"a".tr("^x","©"))+" "
            begin;r=(s.delete_suffix!(" ");s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("bb".tr("a-e","\u{D7FF}-\u{E002}"))+" "
            begin;r=s.lstrip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("bb".tr("a-e","\u{D7FF}-\u{E002}"))+" "
            begin;r=(s.lstrip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("bb".tr("a-e","\u{D7FF}-\u{E002}"))+" "
            begin;r=s.rstrip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("bb".tr("a-e","\u{D7FF}-\u{E002}"))+" "
            begin;r=(s.rstrip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("bb".tr("a-e","\u{D7FF}-\u{E002}"))+" "
            begin;r=s.strip;puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("bb".tr("a-e","\u{D7FF}-\u{E002}"))+" "
            begin;r=(s.strip!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("bb".tr("a-e","\u{D7FF}-\u{E002}"))+" "
            begin;r=(s.chop!;s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            s=" "+("bb".tr("a-e","\u{D7FF}-\u{E002}"))+" "
            begin;r=(s.delete_suffix!(" ");s);puts r.dump,r.valid_encoding?,r.ascii_only?,r.length;rescue ArgumentError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts s.dump,s.valid_encoding?,s.ascii_only?,s.length
            """;
        AssertOracle(source, "f13b75874dddb9d5000c796a799b5ebf6194971a11521d441ad0b665b7563a4d", json, optimize);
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
                  begin;out=$s.tr(a,b);puts out.inspect,out.class,out.encoding.name,out.valid_encoding?,out.ascii_only?;rescue ArgumentError,Encoding::CompatibilityError,FrozenError=>e;puts e.class;end
                  begin;out=$s.tr!(a,b);puts out==nil;rescue ArgumentError,Encoding::CompatibilityError,FrozenError=>e;puts e.class;end
                  puts $s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?
                 end
                end
                puts $saved.inspect,$base.inspect,$hash[$base]
                """);
            Assert.Equal(raw, borrowed);
        }
        Assert.Equal("7abd4d7520d825a94214c56644d956c15f06f4246af3d13559d091f717263df9", Hash(output.ToString()));
        output.GetStringBuilder().Clear();
        var original = constructor.Invoke([Reference("$subclass"), encoding.GetValue(Reference("$seed")), new byte[] { (byte)'a' }]);
        frozenProperty.SetValue(original, true);
        globals["$frozen"] = wrap.Invoke(null, [original]);
        Run("$copy=$frozen.tr('a','x');$unchanged=$frozen.tr('z','y');$copy << 'b'");
        Assert.NotSame(original, Reference("$copy"));
        Assert.NotSame(original, Reference("$unchanged"));
        Assert.Same(Reference("$baseClass"), type.GetProperty("Class")!.GetValue(Reference("$copy")));
        Assert.False((bool)frozenProperty.GetValue(Reference("$copy"))!);
        Run("$s='ab';$out=$s.tr!('a','a')");
        Assert.Same(Reference("$s"), Reference("$out"));
        Run("$s='';$s << 'abc';$s.length;$s.inspect;$saved=$s.b;$h={$s=>7};puts $s.tr!('a-c','x-z').inspect,$s.length,$saved.inspect,$h['abc'];$s << 'd';puts $s.inspect");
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
