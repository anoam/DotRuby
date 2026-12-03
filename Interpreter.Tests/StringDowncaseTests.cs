using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringDowncaseTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeMatrix(bool json, bool optimize)
    {
        const string source = """
            raws=["", "a", "A", "aBz", "I", "İ", "ı", "Σ", "ΟΣ", "ß", "ẞ", "ᾈ", "Ꭰ", "ꭰ", "𝕬", "\u{10400}", "A\x00B", "\xFF", "A\xC3", "\x80A"]
            options=[[],[:ascii],[:fold],[:turkic],[:lithuanian],[:turkic,:lithuanian],[:lithuanian,:turkic],[:bogus],[nil],[1],["ascii"],[:ascii,:fold],[:fold,:ascii],[:turkic,:turkic],[:lithuanian,:lithuanian],[:turkic,nil],[nil,:turkic],[:ascii,:fold,:turkic]]
            ["UTF-8","US-ASCII","BINARY"].each do |enc|
             raws.each do |raw|
              options.each do |opts|
               [false,true].each do |prime|
                s=raw.b.force_encoding(enc);s.valid_encoding? if prime;s.length;s.inspect
                saved=s.b
                begin;r=s.downcase(*opts) {raise "block"};puts r.inspect,r.encoding.name,r.class,r==s;rescue ArgumentError=>e;puts e.class,e.message;end
                puts s.inspect,s.valid_encoding?,s.ascii_only?
                begin;r=s.downcase!(*opts) {raise "block"};if r;puts r.inspect;else;puts "nil";end;puts r==s;rescue ArgumentError=>e;puts e.class,e.message;end
                puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?,s.length,saved.inspect
               end
              end
             end
             i=0
             while i<256
              s="Aq";s.setbyte(0,i);s.force_encoding(enc)
              [[],[:ascii],[:fold],[:turkic],[:lithuanian]].each do |opts|
               x=s.b.force_encoding(enc)
               begin;puts x.downcase(*opts).inspect;r=x.downcase!(*opts);if r;puts r.inspect;else;puts "nil";end;puts x.inspect,x.valid_encoding?,x.ascii_only?;rescue ArgumentError=>e;puts e.class,e.message,x.inspect;end
              end
              i=i+1
             end
            end
            # stale known VALID and BROKEN after interior deletion, ascii result bytes.
            ["AéB","A\xFFB"].each do |raw|
             options.each do |opts|
              ["UTF-8","US-ASCII","BINARY"].each do |enc|
               s=raw.b.force_encoding("UTF-8");s.valid_encoding?;s.slice!(1,1);s.force_encoding(enc)
               begin;r=s.downcase(*opts);puts r.inspect,r.valid_encoding?,r.ascii_only?;rescue ArgumentError=>e;puts e.message;end
               begin;r=s.downcase!(*opts);if r;puts r.inspect;else;puts "nil";end;puts s.inspect,s.valid_encoding?,s.ascii_only?;rescue ArgumentError=>e;puts e.message;end
              end
             end
            end
            """;
        AssertOracle(source, "4903b38b450d676a2b681c91af1543b99524294f8415ec56afe361bc734bca95", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MatchesNativeUnicode(bool json, bool optimize)
    {
        const string source = """
            raws=["\u{41}","\u{42}","\u{43}","\u{44}","\u{45}","\u{46}","\u{47}","\u{48}","\u{49}","\u{4A}","\u{4B}","\u{4C}","\u{4D}","\u{4E}","\u{4F}","\u{50}","\u{51}","\u{52}","\u{53}","\u{54}","\u{55}","\u{56}","\u{57}","\u{58}","\u{59}","\u{5A}","\u{B5}","\u{C0}","\u{C1}","\u{C2}","\u{C3}","\u{C4}","\u{C5}","\u{C6}","\u{C7}","\u{C8}","\u{C9}","\u{CA}","\u{CB}","\u{CC}","\u{CD}","\u{CE}","\u{CF}","\u{D0}","\u{D1}","\u{D2}","\u{D3}","\u{D4}","\u{D5}","\u{D6}","\u{D8}","\u{D9}","\u{DA}","\u{DB}","\u{DC}","\u{DD}","\u{DE}","\u{DF}","\u{100}","\u{102}","\u{104}","\u{106}","\u{108}","\u{10A}","\u{10C}","\u{10E}","\u{110}","\u{112}","\u{114}","\u{116}","\u{118}","\u{11A}","\u{11C}","\u{11E}","\u{120}","\u{122}","\u{124}","\u{126}","\u{128}","\u{12A}","\u{12C}","\u{12E}","\u{130}","\u{132}","\u{134}","\u{136}","\u{139}","\u{13B}","\u{13D}","\u{13F}","\u{141}","\u{143}","\u{145}","\u{147}","\u{149}","\u{14A}","\u{14C}","\u{14E}","\u{150}","\u{152}","\u{154}","\u{156}","\u{158}","\u{15A}","\u{15C}","\u{15E}","\u{160}","\u{162}","\u{164}","\u{166}","\u{168}","\u{16A}","\u{16C}","\u{16E}","\u{170}","\u{172}","\u{174}","\u{176}","\u{178}","\u{179}","\u{17B}","\u{17D}","\u{17F}","\u{181}","\u{182}","\u{184}","\u{186}","\u{187}","\u{189}","\u{18A}","\u{18B}","\u{18E}","\u{18F}","\u{190}","\u{191}","\u{193}","\u{194}","\u{196}","\u{197}","\u{198}","\u{19C}","\u{19D}","\u{19F}","\u{1A0}","\u{1A2}","\u{1A4}","\u{1A6}","\u{1A7}","\u{1A9}","\u{1AC}","\u{1AE}","\u{1AF}","\u{1B1}","\u{1B2}","\u{1B3}","\u{1B5}","\u{1B7}","\u{1B8}","\u{1BC}","\u{1C4}","\u{1C5}","\u{1C7}","\u{1C8}","\u{1CA}","\u{1CB}","\u{1CD}","\u{1CF}","\u{1D1}","\u{1D3}","\u{1D5}","\u{1D7}","\u{1D9}","\u{1DB}","\u{1DE}","\u{1E0}","\u{1E2}","\u{1E4}","\u{1E6}","\u{1E8}","\u{1EA}","\u{1EC}","\u{1EE}","\u{1F0}","\u{1F1}","\u{1F2}","\u{1F4}","\u{1F6}","\u{1F7}","\u{1F8}","\u{1FA}","\u{1FC}","\u{1FE}","\u{200}","\u{202}","\u{204}","\u{206}","\u{208}","\u{20A}","\u{20C}","\u{20E}","\u{210}","\u{212}","\u{214}","\u{216}","\u{218}","\u{21A}","\u{21C}","\u{21E}","\u{220}","\u{222}","\u{224}","\u{226}","\u{228}","\u{22A}","\u{22C}","\u{22E}","\u{230}","\u{232}","\u{23A}","\u{23B}","\u{23D}","\u{23E}","\u{241}","\u{243}","\u{244}","\u{245}","\u{246}","\u{248}","\u{24A}","\u{24C}","\u{24E}","\u{345}","\u{370}","\u{372}","\u{376}","\u{37F}","\u{386}","\u{388}","\u{389}","\u{38A}","\u{38C}","\u{38E}","\u{38F}","\u{390}","\u{391}","\u{392}","\u{393}","\u{394}","\u{395}","\u{396}","\u{397}","\u{398}","\u{399}","\u{39A}","\u{39B}","\u{39C}","\u{39D}","\u{39E}","\u{39F}","\u{3A0}","\u{3A1}","\u{3A3}","\u{3A4}","\u{3A5}","\u{3A6}","\u{3A7}","\u{3A8}","\u{3A9}","\u{3AA}","\u{3AB}","\u{3B0}","\u{3C2}","\u{3CF}","\u{3D0}","\u{3D1}","\u{3D5}","\u{3D6}","\u{3D8}","\u{3DA}","\u{3DC}","\u{3DE}","\u{3E0}","\u{3E2}","\u{3E4}","\u{3E6}","\u{3E8}","\u{3EA}","\u{3EC}","\u{3EE}","\u{3F0}","\u{3F1}","\u{3F4}","\u{3F5}","\u{3F7}","\u{3F9}","\u{3FA}","\u{3FD}","\u{3FE}","\u{3FF}","\u{400}","\u{401}","\u{402}","\u{403}","\u{404}","\u{405}","\u{406}","\u{407}","\u{408}","\u{409}","\u{40A}","\u{40B}","\u{40C}","\u{40D}","\u{40E}","\u{40F}","\u{410}","\u{411}","\u{412}","\u{413}","\u{414}","\u{415}","\u{416}","\u{417}","\u{418}","\u{419}","\u{41A}","\u{41B}","\u{41C}","\u{41D}","\u{41E}","\u{41F}","\u{420}","\u{421}","\u{422}","\u{423}","\u{424}","\u{425}","\u{426}","\u{427}","\u{428}","\u{429}","\u{42A}","\u{42B}","\u{42C}","\u{42D}","\u{42E}","\u{42F}","\u{460}","\u{462}","\u{464}","\u{466}","\u{468}","\u{46A}","\u{46C}","\u{46E}","\u{470}","\u{472}","\u{474}","\u{476}","\u{478}","\u{47A}","\u{47C}","\u{47E}","\u{480}","\u{48A}","\u{48C}","\u{48E}","\u{490}","\u{492}","\u{494}","\u{496}","\u{498}","\u{49A}","\u{49C}","\u{49E}","\u{4A0}","\u{4A2}","\u{4A4}","\u{4A6}","\u{4A8}","\u{4AA}","\u{4AC}","\u{4AE}","\u{4B0}","\u{4B2}","\u{4B4}","\u{4B6}","\u{4B8}","\u{4BA}","\u{4BC}","\u{4BE}","\u{4C0}","\u{4C1}","\u{4C3}","\u{4C5}","\u{4C7}","\u{4C9}","\u{4CB}","\u{4CD}","\u{4D0}","\u{4D2}","\u{4D4}","\u{4D6}","\u{4D8}","\u{4DA}","\u{4DC}","\u{4DE}","\u{4E0}","\u{4E2}","\u{4E4}","\u{4E6}","\u{4E8}","\u{4EA}","\u{4EC}","\u{4EE}","\u{4F0}","\u{4F2}","\u{4F4}","\u{4F6}","\u{4F8}","\u{4FA}","\u{4FC}","\u{4FE}","\u{500}","\u{502}","\u{504}","\u{506}","\u{508}","\u{50A}","\u{50C}","\u{50E}","\u{510}","\u{512}","\u{514}","\u{516}","\u{518}","\u{51A}","\u{51C}","\u{51E}","\u{520}","\u{522}","\u{524}","\u{526}","\u{528}","\u{52A}","\u{52C}","\u{52E}","\u{531}","\u{532}","\u{533}","\u{534}","\u{535}","\u{536}","\u{537}","\u{538}","\u{539}","\u{53A}","\u{53B}","\u{53C}","\u{53D}","\u{53E}","\u{53F}","\u{540}","\u{541}","\u{542}","\u{543}","\u{544}","\u{545}","\u{546}","\u{547}","\u{548}","\u{549}","\u{54A}","\u{54B}","\u{54C}","\u{54D}","\u{54E}","\u{54F}","\u{550}","\u{551}","\u{552}","\u{553}","\u{554}","\u{555}","\u{556}","\u{587}","\u{10A0}","\u{10A1}","\u{10A2}","\u{10A3}","\u{10A4}","\u{10A5}","\u{10A6}","\u{10A7}","\u{10A8}","\u{10A9}","\u{10AA}","\u{10AB}","\u{10AC}","\u{10AD}","\u{10AE}","\u{10AF}","\u{10B0}","\u{10B1}","\u{10B2}","\u{10B3}","\u{10B4}","\u{10B5}","\u{10B6}","\u{10B7}","\u{10B8}","\u{10B9}","\u{10BA}","\u{10BB}","\u{10BC}","\u{10BD}","\u{10BE}","\u{10BF}","\u{10C0}","\u{10C1}","\u{10C2}","\u{10C3}","\u{10C4}","\u{10C5}","\u{10C7}","\u{10CD}","\u{13A0}","\u{13A1}","\u{13A2}","\u{13A3}","\u{13A4}","\u{13A5}","\u{13A6}","\u{13A7}","\u{13A8}","\u{13A9}","\u{13AA}","\u{13AB}","\u{13AC}","\u{13AD}","\u{13AE}","\u{13AF}","\u{13B0}","\u{13B1}","\u{13B2}","\u{13B3}","\u{13B4}","\u{13B5}","\u{13B6}","\u{13B7}","\u{13B8}","\u{13B9}","\u{13BA}","\u{13BB}","\u{13BC}","\u{13BD}","\u{13BE}","\u{13BF}","\u{13C0}","\u{13C1}","\u{13C2}","\u{13C3}","\u{13C4}","\u{13C5}","\u{13C6}","\u{13C7}","\u{13C8}","\u{13C9}","\u{13CA}","\u{13CB}","\u{13CC}","\u{13CD}","\u{13CE}","\u{13CF}","\u{13D0}","\u{13D1}","\u{13D2}","\u{13D3}","\u{13D4}","\u{13D5}","\u{13D6}","\u{13D7}","\u{13D8}","\u{13D9}","\u{13DA}","\u{13DB}","\u{13DC}","\u{13DD}","\u{13DE}","\u{13DF}","\u{13E0}","\u{13E1}","\u{13E2}","\u{13E3}","\u{13E4}","\u{13E5}","\u{13E6}","\u{13E7}","\u{13E8}","\u{13E9}","\u{13EA}","\u{13EB}","\u{13EC}","\u{13ED}","\u{13EE}","\u{13EF}","\u{13F0}","\u{13F1}","\u{13F2}","\u{13F3}","\u{13F4}","\u{13F5}","\u{13F8}","\u{13F9}","\u{13FA}","\u{13FB}","\u{13FC}","\u{13FD}","\u{1C80}","\u{1C81}","\u{1C82}","\u{1C83}","\u{1C84}","\u{1C85}","\u{1C86}","\u{1C87}","\u{1C88}","\u{1C90}","\u{1C91}","\u{1C92}","\u{1C93}","\u{1C94}","\u{1C95}","\u{1C96}","\u{1C97}","\u{1C98}","\u{1C99}","\u{1C9A}","\u{1C9B}","\u{1C9C}","\u{1C9D}","\u{1C9E}","\u{1C9F}","\u{1CA0}","\u{1CA1}","\u{1CA2}","\u{1CA3}","\u{1CA4}","\u{1CA5}","\u{1CA6}","\u{1CA7}","\u{1CA8}","\u{1CA9}","\u{1CAA}","\u{1CAB}","\u{1CAC}","\u{1CAD}","\u{1CAE}","\u{1CAF}","\u{1CB0}","\u{1CB1}","\u{1CB2}","\u{1CB3}","\u{1CB4}","\u{1CB5}","\u{1CB6}","\u{1CB7}","\u{1CB8}","\u{1CB9}","\u{1CBA}","\u{1CBD}","\u{1CBE}","\u{1CBF}","\u{1E00}","\u{1E02}","\u{1E04}","\u{1E06}","\u{1E08}","\u{1E0A}","\u{1E0C}","\u{1E0E}","\u{1E10}","\u{1E12}","\u{1E14}","\u{1E16}","\u{1E18}","\u{1E1A}","\u{1E1C}","\u{1E1E}","\u{1E20}","\u{1E22}","\u{1E24}","\u{1E26}","\u{1E28}","\u{1E2A}","\u{1E2C}","\u{1E2E}","\u{1E30}","\u{1E32}","\u{1E34}","\u{1E36}","\u{1E38}","\u{1E3A}","\u{1E3C}","\u{1E3E}","\u{1E40}","\u{1E42}","\u{1E44}","\u{1E46}","\u{1E48}","\u{1E4A}","\u{1E4C}","\u{1E4E}","\u{1E50}","\u{1E52}","\u{1E54}","\u{1E56}","\u{1E58}","\u{1E5A}","\u{1E5C}","\u{1E5E}","\u{1E60}","\u{1E62}","\u{1E64}","\u{1E66}","\u{1E68}","\u{1E6A}","\u{1E6C}","\u{1E6E}","\u{1E70}","\u{1E72}","\u{1E74}","\u{1E76}","\u{1E78}","\u{1E7A}","\u{1E7C}","\u{1E7E}","\u{1E80}","\u{1E82}","\u{1E84}","\u{1E86}","\u{1E88}","\u{1E8A}","\u{1E8C}","\u{1E8E}","\u{1E90}","\u{1E92}","\u{1E94}","\u{1E96}","\u{1E97}","\u{1E98}","\u{1E99}","\u{1E9A}","\u{1E9B}","\u{1E9E}","\u{1EA0}","\u{1EA2}","\u{1EA4}","\u{1EA6}","\u{1EA8}","\u{1EAA}","\u{1EAC}","\u{1EAE}","\u{1EB0}","\u{1EB2}","\u{1EB4}","\u{1EB6}","\u{1EB8}","\u{1EBA}","\u{1EBC}","\u{1EBE}","\u{1EC0}","\u{1EC2}","\u{1EC4}","\u{1EC6}","\u{1EC8}","\u{1ECA}","\u{1ECC}","\u{1ECE}","\u{1ED0}","\u{1ED2}","\u{1ED4}","\u{1ED6}","\u{1ED8}","\u{1EDA}","\u{1EDC}","\u{1EDE}","\u{1EE0}","\u{1EE2}","\u{1EE4}","\u{1EE6}","\u{1EE8}","\u{1EEA}","\u{1EEC}","\u{1EEE}","\u{1EF0}","\u{1EF2}","\u{1EF4}","\u{1EF6}","\u{1EF8}","\u{1EFA}","\u{1EFC}","\u{1EFE}","\u{1F08}","\u{1F09}","\u{1F0A}","\u{1F0B}","\u{1F0C}","\u{1F0D}","\u{1F0E}","\u{1F0F}","\u{1F18}","\u{1F19}","\u{1F1A}","\u{1F1B}","\u{1F1C}","\u{1F1D}","\u{1F28}","\u{1F29}","\u{1F2A}","\u{1F2B}","\u{1F2C}","\u{1F2D}","\u{1F2E}","\u{1F2F}","\u{1F38}","\u{1F39}","\u{1F3A}","\u{1F3B}","\u{1F3C}","\u{1F3D}","\u{1F3E}","\u{1F3F}","\u{1F48}","\u{1F49}","\u{1F4A}","\u{1F4B}","\u{1F4C}","\u{1F4D}","\u{1F50}","\u{1F52}","\u{1F54}","\u{1F56}","\u{1F59}","\u{1F5B}","\u{1F5D}","\u{1F5F}","\u{1F68}","\u{1F69}","\u{1F6A}","\u{1F6B}","\u{1F6C}","\u{1F6D}","\u{1F6E}","\u{1F6F}","\u{1F80}","\u{1F81}","\u{1F82}","\u{1F83}","\u{1F84}","\u{1F85}","\u{1F86}","\u{1F87}","\u{1F88}","\u{1F89}","\u{1F8A}","\u{1F8B}","\u{1F8C}","\u{1F8D}","\u{1F8E}","\u{1F8F}","\u{1F90}","\u{1F91}","\u{1F92}","\u{1F93}","\u{1F94}","\u{1F95}","\u{1F96}","\u{1F97}","\u{1F98}","\u{1F99}","\u{1F9A}","\u{1F9B}","\u{1F9C}","\u{1F9D}","\u{1F9E}","\u{1F9F}","\u{1FA0}","\u{1FA1}","\u{1FA2}","\u{1FA3}","\u{1FA4}","\u{1FA5}","\u{1FA6}","\u{1FA7}","\u{1FA8}","\u{1FA9}","\u{1FAA}","\u{1FAB}","\u{1FAC}","\u{1FAD}","\u{1FAE}","\u{1FAF}","\u{1FB2}","\u{1FB3}","\u{1FB4}","\u{1FB6}","\u{1FB7}","\u{1FB8}","\u{1FB9}","\u{1FBA}","\u{1FBB}","\u{1FBC}","\u{1FBE}","\u{1FC2}","\u{1FC3}","\u{1FC4}","\u{1FC6}","\u{1FC7}","\u{1FC8}","\u{1FC9}","\u{1FCA}","\u{1FCB}","\u{1FCC}","\u{1FD2}","\u{1FD3}","\u{1FD6}","\u{1FD7}","\u{1FD8}","\u{1FD9}","\u{1FDA}","\u{1FDB}","\u{1FE2}","\u{1FE3}","\u{1FE4}","\u{1FE6}","\u{1FE7}","\u{1FE8}","\u{1FE9}","\u{1FEA}","\u{1FEB}","\u{1FEC}","\u{1FF2}","\u{1FF3}","\u{1FF4}","\u{1FF6}","\u{1FF7}","\u{1FF8}","\u{1FF9}","\u{1FFA}","\u{1FFB}","\u{1FFC}","\u{2126}","\u{212A}","\u{212B}","\u{2132}","\u{2160}","\u{2161}","\u{2162}","\u{2163}","\u{2164}","\u{2165}","\u{2166}","\u{2167}","\u{2168}","\u{2169}","\u{216A}","\u{216B}","\u{216C}","\u{216D}","\u{216E}","\u{216F}","\u{2183}","\u{24B6}","\u{24B7}","\u{24B8}","\u{24B9}","\u{24BA}","\u{24BB}","\u{24BC}","\u{24BD}","\u{24BE}","\u{24BF}","\u{24C0}","\u{24C1}","\u{24C2}","\u{24C3}","\u{24C4}","\u{24C5}","\u{24C6}","\u{24C7}","\u{24C8}","\u{24C9}","\u{24CA}","\u{24CB}","\u{24CC}","\u{24CD}","\u{24CE}","\u{24CF}","\u{2C00}","\u{2C01}","\u{2C02}","\u{2C03}","\u{2C04}","\u{2C05}","\u{2C06}","\u{2C07}","\u{2C08}","\u{2C09}","\u{2C0A}","\u{2C0B}","\u{2C0C}","\u{2C0D}","\u{2C0E}","\u{2C0F}","\u{2C10}","\u{2C11}","\u{2C12}","\u{2C13}","\u{2C14}","\u{2C15}","\u{2C16}","\u{2C17}","\u{2C18}","\u{2C19}","\u{2C1A}","\u{2C1B}","\u{2C1C}","\u{2C1D}","\u{2C1E}","\u{2C1F}","\u{2C20}","\u{2C21}","\u{2C22}","\u{2C23}","\u{2C24}","\u{2C25}","\u{2C26}","\u{2C27}","\u{2C28}","\u{2C29}","\u{2C2A}","\u{2C2B}","\u{2C2C}","\u{2C2D}","\u{2C2E}","\u{2C2F}","\u{2C60}","\u{2C62}","\u{2C63}","\u{2C64}","\u{2C67}","\u{2C69}","\u{2C6B}","\u{2C6D}","\u{2C6E}","\u{2C6F}","\u{2C70}","\u{2C72}","\u{2C75}","\u{2C7E}","\u{2C7F}","\u{2C80}","\u{2C82}","\u{2C84}","\u{2C86}","\u{2C88}","\u{2C8A}","\u{2C8C}","\u{2C8E}","\u{2C90}","\u{2C92}","\u{2C94}","\u{2C96}","\u{2C98}","\u{2C9A}","\u{2C9C}","\u{2C9E}","\u{2CA0}","\u{2CA2}","\u{2CA4}","\u{2CA6}","\u{2CA8}","\u{2CAA}","\u{2CAC}","\u{2CAE}","\u{2CB0}","\u{2CB2}","\u{2CB4}","\u{2CB6}","\u{2CB8}","\u{2CBA}","\u{2CBC}","\u{2CBE}","\u{2CC0}","\u{2CC2}","\u{2CC4}","\u{2CC6}","\u{2CC8}","\u{2CCA}","\u{2CCC}","\u{2CCE}","\u{2CD0}","\u{2CD2}","\u{2CD4}","\u{2CD6}","\u{2CD8}","\u{2CDA}","\u{2CDC}","\u{2CDE}","\u{2CE0}","\u{2CE2}","\u{2CEB}","\u{2CED}","\u{2CF2}","\u{A640}","\u{A642}","\u{A644}","\u{A646}","\u{A648}","\u{A64A}","\u{A64C}","\u{A64E}","\u{A650}","\u{A652}","\u{A654}","\u{A656}","\u{A658}","\u{A65A}","\u{A65C}","\u{A65E}","\u{A660}","\u{A662}","\u{A664}","\u{A666}","\u{A668}","\u{A66A}","\u{A66C}","\u{A680}","\u{A682}","\u{A684}","\u{A686}","\u{A688}","\u{A68A}","\u{A68C}","\u{A68E}","\u{A690}","\u{A692}","\u{A694}","\u{A696}","\u{A698}","\u{A69A}","\u{A722}","\u{A724}","\u{A726}","\u{A728}","\u{A72A}","\u{A72C}","\u{A72E}","\u{A732}","\u{A734}","\u{A736}","\u{A738}","\u{A73A}","\u{A73C}","\u{A73E}","\u{A740}","\u{A742}","\u{A744}","\u{A746}","\u{A748}","\u{A74A}","\u{A74C}","\u{A74E}","\u{A750}","\u{A752}","\u{A754}","\u{A756}","\u{A758}","\u{A75A}","\u{A75C}","\u{A75E}","\u{A760}","\u{A762}","\u{A764}","\u{A766}","\u{A768}","\u{A76A}","\u{A76C}","\u{A76E}","\u{A779}","\u{A77B}","\u{A77D}","\u{A77E}","\u{A780}","\u{A782}","\u{A784}","\u{A786}","\u{A78B}","\u{A78D}","\u{A790}","\u{A792}","\u{A796}","\u{A798}","\u{A79A}","\u{A79C}","\u{A79E}","\u{A7A0}","\u{A7A2}","\u{A7A4}","\u{A7A6}","\u{A7A8}","\u{A7AA}","\u{A7AB}","\u{A7AC}","\u{A7AD}","\u{A7AE}","\u{A7B0}","\u{A7B1}","\u{A7B2}","\u{A7B3}","\u{A7B4}","\u{A7B6}","\u{A7B8}","\u{A7BA}","\u{A7BC}","\u{A7BE}","\u{A7C0}","\u{A7C2}","\u{A7C4}","\u{A7C5}","\u{A7C6}","\u{A7C7}","\u{A7C9}","\u{A7D0}","\u{A7D6}","\u{A7D8}","\u{A7F5}","\u{AB70}","\u{AB71}","\u{AB72}","\u{AB73}","\u{AB74}","\u{AB75}","\u{AB76}","\u{AB77}","\u{AB78}","\u{AB79}","\u{AB7A}","\u{AB7B}","\u{AB7C}","\u{AB7D}","\u{AB7E}","\u{AB7F}","\u{AB80}","\u{AB81}","\u{AB82}","\u{AB83}","\u{AB84}","\u{AB85}","\u{AB86}","\u{AB87}","\u{AB88}","\u{AB89}","\u{AB8A}","\u{AB8B}","\u{AB8C}","\u{AB8D}","\u{AB8E}","\u{AB8F}","\u{AB90}","\u{AB91}","\u{AB92}","\u{AB93}","\u{AB94}","\u{AB95}","\u{AB96}","\u{AB97}","\u{AB98}","\u{AB99}","\u{AB9A}","\u{AB9B}","\u{AB9C}","\u{AB9D}","\u{AB9E}","\u{AB9F}","\u{ABA0}","\u{ABA1}","\u{ABA2}","\u{ABA3}","\u{ABA4}","\u{ABA5}","\u{ABA6}","\u{ABA7}","\u{ABA8}","\u{ABA9}","\u{ABAA}","\u{ABAB}","\u{ABAC}","\u{ABAD}","\u{ABAE}","\u{ABAF}","\u{ABB0}","\u{ABB1}","\u{ABB2}","\u{ABB3}","\u{ABB4}","\u{ABB5}","\u{ABB6}","\u{ABB7}","\u{ABB8}","\u{ABB9}","\u{ABBA}","\u{ABBB}","\u{ABBC}","\u{ABBD}","\u{ABBE}","\u{ABBF}","\u{FB00}","\u{FB01}","\u{FB02}","\u{FB03}","\u{FB04}","\u{FB05}","\u{FB06}","\u{FB13}","\u{FB14}","\u{FB15}","\u{FB16}","\u{FB17}","\u{FF21}","\u{FF22}","\u{FF23}","\u{FF24}","\u{FF25}","\u{FF26}","\u{FF27}","\u{FF28}","\u{FF29}","\u{FF2A}","\u{FF2B}","\u{FF2C}","\u{FF2D}","\u{FF2E}","\u{FF2F}","\u{FF30}","\u{FF31}","\u{FF32}","\u{FF33}","\u{FF34}","\u{FF35}","\u{FF36}","\u{FF37}","\u{FF38}","\u{FF39}","\u{FF3A}","\u{10400}","\u{10401}","\u{10402}","\u{10403}","\u{10404}","\u{10405}","\u{10406}","\u{10407}","\u{10408}","\u{10409}","\u{1040A}","\u{1040B}","\u{1040C}","\u{1040D}","\u{1040E}","\u{1040F}","\u{10410}","\u{10411}","\u{10412}","\u{10413}","\u{10414}","\u{10415}","\u{10416}","\u{10417}","\u{10418}","\u{10419}","\u{1041A}","\u{1041B}","\u{1041C}","\u{1041D}","\u{1041E}","\u{1041F}","\u{10420}","\u{10421}","\u{10422}","\u{10423}","\u{10424}","\u{10425}","\u{10426}","\u{10427}","\u{104B0}","\u{104B1}","\u{104B2}","\u{104B3}","\u{104B4}","\u{104B5}","\u{104B6}","\u{104B7}","\u{104B8}","\u{104B9}","\u{104BA}","\u{104BB}","\u{104BC}","\u{104BD}","\u{104BE}","\u{104BF}","\u{104C0}","\u{104C1}","\u{104C2}","\u{104C3}","\u{104C4}","\u{104C5}","\u{104C6}","\u{104C7}","\u{104C8}","\u{104C9}","\u{104CA}","\u{104CB}","\u{104CC}","\u{104CD}","\u{104CE}","\u{104CF}","\u{104D0}","\u{104D1}","\u{104D2}","\u{104D3}","\u{10570}","\u{10571}","\u{10572}","\u{10573}","\u{10574}","\u{10575}","\u{10576}","\u{10577}","\u{10578}","\u{10579}","\u{1057A}","\u{1057C}","\u{1057D}","\u{1057E}","\u{1057F}","\u{10580}","\u{10581}","\u{10582}","\u{10583}","\u{10584}","\u{10585}","\u{10586}","\u{10587}","\u{10588}","\u{10589}","\u{1058A}","\u{1058C}","\u{1058D}","\u{1058E}","\u{1058F}","\u{10590}","\u{10591}","\u{10592}","\u{10594}","\u{10595}","\u{10C80}","\u{10C81}","\u{10C82}","\u{10C83}","\u{10C84}","\u{10C85}","\u{10C86}","\u{10C87}","\u{10C88}","\u{10C89}","\u{10C8A}","\u{10C8B}","\u{10C8C}","\u{10C8D}","\u{10C8E}","\u{10C8F}","\u{10C90}","\u{10C91}","\u{10C92}","\u{10C93}","\u{10C94}","\u{10C95}","\u{10C96}","\u{10C97}","\u{10C98}","\u{10C99}","\u{10C9A}","\u{10C9B}","\u{10C9C}","\u{10C9D}","\u{10C9E}","\u{10C9F}","\u{10CA0}","\u{10CA1}","\u{10CA2}","\u{10CA3}","\u{10CA4}","\u{10CA5}","\u{10CA6}","\u{10CA7}","\u{10CA8}","\u{10CA9}","\u{10CAA}","\u{10CAB}","\u{10CAC}","\u{10CAD}","\u{10CAE}","\u{10CAF}","\u{10CB0}","\u{10CB1}","\u{10CB2}","\u{118A0}","\u{118A1}","\u{118A2}","\u{118A3}","\u{118A4}","\u{118A5}","\u{118A6}","\u{118A7}","\u{118A8}","\u{118A9}","\u{118AA}","\u{118AB}","\u{118AC}","\u{118AD}","\u{118AE}","\u{118AF}","\u{118B0}","\u{118B1}","\u{118B2}","\u{118B3}","\u{118B4}","\u{118B5}","\u{118B6}","\u{118B7}","\u{118B8}","\u{118B9}","\u{118BA}","\u{118BB}","\u{118BC}","\u{118BD}","\u{118BE}","\u{118BF}","\u{16E40}","\u{16E41}","\u{16E42}","\u{16E43}","\u{16E44}","\u{16E45}","\u{16E46}","\u{16E47}","\u{16E48}","\u{16E49}","\u{16E4A}","\u{16E4B}","\u{16E4C}","\u{16E4D}","\u{16E4E}","\u{16E4F}","\u{16E50}","\u{16E51}","\u{16E52}","\u{16E53}","\u{16E54}","\u{16E55}","\u{16E56}","\u{16E57}","\u{16E58}","\u{16E59}","\u{16E5A}","\u{16E5B}","\u{16E5C}","\u{16E5D}","\u{16E5E}","\u{16E5F}","\u{1E900}","\u{1E901}","\u{1E902}","\u{1E903}","\u{1E904}","\u{1E905}","\u{1E906}","\u{1E907}","\u{1E908}","\u{1E909}","\u{1E90A}","\u{1E90B}","\u{1E90C}","\u{1E90D}","\u{1E90E}","\u{1E90F}","\u{1E910}","\u{1E911}","\u{1E912}","\u{1E913}","\u{1E914}","\u{1E915}","\u{1E916}","\u{1E917}","\u{1E918}","\u{1E919}","\u{1E91A}","\u{1E91B}","\u{1E91C}","\u{1E91D}","\u{1E91E}","\u{1E91F}","\u{1E920}","\u{1E921}"]
            raws.each do |s|
             [[],[:fold],[:ascii],[:turkic],[:lithuanian],[:turkic,:lithuanian],[:lithuanian,:turkic]].each do |opts|
              puts s.downcase(*opts).inspect,("I"+s+"Σİ").downcase(*opts).inspect
              x=s+"";r=x.downcase!(*opts);if r;puts r.inspect;else;puts "nil";end;puts x.inspect
             end
            end
            """;
        AssertOracle(source, "86b84ede122648900856e9f20116555909c644e5cc486379e5f16c1e30308f47", json, optimize);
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
             def to_str;raise "to_str called";end
             def bytes;raise "bytes called";end
             def encoding;raise "encoding called";end
            end
            s="IİΣẞ";saved=s.b
            class << s
             def downcase(*opts);"singleton";end
            end
            puts s.downcase(:ascii),s.downcase!.inspect,s.inspect,saved.inspect
            class String
             def downcase(*opts);"class override";end
             def downcase!(*opts);"class bang";end
            end
            puts "X".downcase,"X".downcase!,s.downcase,s.downcase!
            class String;private :downcase;private :downcase!;end
            begin;"X".downcase;rescue NoMethodError;puts "private";end
            begin;"X".downcase!;rescue NoMethodError;puts "private bang";end
            """;
        AssertOracle(source, "679c73080647fd0bef9b191115ba8bdc1f546a1a7cc83309cf464f08b60be9b0", json, optimize);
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
