using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringSliceBangTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void RemovesNumericRangeAndActualStringSelectors(bool json, bool optimize)
    {
        const string source = """
            def report(s,*args)
             r=s.slice!(*args)
             puts s.inspect,s.encoding.name,s.length,s.valid_encoding?
             if r==nil;puts 'nil';else;puts r.inspect,r.encoding.name,r.length,r.valid_encoding?;r.clear;end
            end
            ['UTF-8','US-ASCII','BINARY'].each do |enc|
             ['', 'abc', 'aé😀z', "a\x00b", "\xFFa", "\xC3", "\xE1\x80", "\xC3\xA9\x80a", "\xED\xA0\x80a", "\xF4\x90\x80\x80a", 'a'*100+"\xC3\xA9\x80", 'a'*100+"\xE1\x80"].each do |raw|
              s=raw.b.force_encoding(enc);copy=s.b;h={s=>7};before=s.inspect
              [-9223372036854775808,-120,-9,-4,-3,-2,-1,0,1,2,3,4,8,120,9223372036854775807,1.9,-1.9].each do |pos|
               report(s.b.force_encoding(enc),pos);report(s.b.force_encoding(enc),pos)
               [-1,0,1,2,5,9223372036854775807].each do |len|;report(s.b.force_encoding(enc),pos,len);report(s.b.force_encoding(enc),pos,len);end
              end
              [(0..1),(0...1),(-2..-1),(4..4),(5..8),(-9..-1),(3..1),(..1),(...1),(1..),(1...),(nil..nil),(nil...nil),(..-10),(..-9223372036854775808),(..1.9),(1.9..)].each do |range|
               report(s.b.force_encoding(enc),range);report(s.b.force_encoding(enc),range)
              end
              ['UTF-8','US-ASCII','BINARY'].each do |nenc|
               ['', 'a','é',"\xFF", "\xA9", "\x80", 'x'*150].each do |nraw|
                n=nraw.b.force_encoding(nenc)
                begin;report(s.b.force_encoding(enc),n);report(s.b.force_encoding(enc),n);rescue Encoding::CompatibilityError=>e;puts e.class;end
               end
              end
              puts s.inspect==before,s==copy,h[copy]
             end
            end
            """;
        AssertOracle(source,"69dd8c6a6132a16a95af0f7dfdfc23f259cfcd22df67ff9b17ffa9560295a1d3",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CapturesRangeCountAndUsesLiveBytesAfterCallbacks(bool json, bool optimize)
    {
        const string source = """
            def report(r);puts r==nil ? 'nil' : r.inspect;puts $s.inspect,$s.encoding.name,$s.length,$s.valid_encoding?;end
            class BangIndex
             def initialize(n,after,tag);@n=n;@after=after;@tag=tag;end
             def to_int;puts @after.inspect;$s.replace(@after).force_encoding(@tag);@n;end
             private :to_int
             def <=>(other);0;end
            end
            ['abc','éab',''].each do |initial|
             ['aé😀z','x','',"\xFFa"].each do |after|
              ['UTF-8','US-ASCII','BINARY'].each do |tag|
               [-5,-3,-2,-1,0,1,2,3,4,6].each do |pos|
                $s=initial.b.force_encoding('UTF-8');report($s.slice!(BangIndex.new(pos,after,tag)))
                $s=initial.b.force_encoding('UTF-8');report($s.slice!(BangIndex.new(pos,after,tag),BangIndex.new(3,'XYZ','UTF-8')))
                $s=initial.b.force_encoding('UTF-8');report($s.slice!((BangIndex.new(pos,after,tag)..BangIndex.new(-1,'XYZ','UTF-8'))))
                $s=initial.b.force_encoding('UTF-8');report($s.slice!((BangIndex.new(pos,after,tag)...)))
                $s=initial.b.force_encoding('UTF-8');report($s.slice!((..BangIndex.new(pos,after,tag))))
               end
              end
             end
            end
            class BangFreeze
             def initialize(n);@n=n;end
             def to_int;puts 'freeze';$s.freeze;@n;end
             def <=>(other);0;end
            end
            ['abc','éab',''].each do |initial|
             [-4,-1,0,1,3,4].each do |n|
              $s=initial.b.force_encoding('UTF-8')
              begin;report($s.slice!(BangFreeze.new(n)));rescue FrozenError=>e;puts e.class,e.message,$s.inspect;end
              [-1,0,1,9].each do |len|
               $s=initial.b.force_encoding('UTF-8')
               begin;report($s.slice!(BangFreeze.new(n),BangFreeze.new(len)));rescue FrozenError=>e;puts e.class,e.message,$s.inspect;end
               $s=initial.b.force_encoding('UTF-8')
               begin;report($s.slice!((BangFreeze.new(n)..BangFreeze.new(len))));rescue FrozenError=>e;puts e.class,e.message,$s.inspect;end
              end
             end
            end
            """;
        AssertOracle(source,"40d351f3995418300a2f36d2295c68913bfc87442626080288205b8cb1bb5257",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void OrdersFrozenArityConversionAndErrorsWithoutRubyDelegation(bool json, bool optimize)
    {
        const string source = """
            class BangBad
             def to_int;puts 'bad';$s.replace('effect');1.0;end
             def to_str;raise 'to_str called';end
            end
            class BangString
             def to_str;raise 'to_str called';end
            end
            class BangGood
             def to_int;puts 'good';$s.replace('after');1;end
             private :to_int
            end
            class BangThrow
             def to_int;$s.replace('effect');raise 'callback error';end
            end
            [nil,true,false,'a',:a,[],{},Object.new,BangBad.new,BangString.new,BangThrow.new,9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |arg|
             [false,true].each do |frozen|
              $s='abc';$s.freeze if frozen
              begin;r=$s.slice!(arg);puts r==nil ? 'nil' : r.inspect;rescue TypeError,RangeError,FrozenError,RuntimeError=>e;puts e.class,e.message;end
              puts $s.inspect
              $s='abc';$s.freeze if frozen
              begin;r=$s.slice!(arg,BangGood.new);puts r==nil ? 'nil' : r.inspect;rescue TypeError,RangeError,FrozenError,RuntimeError=>e;puts e.class,e.message;end
              puts $s.inspect
              $s='abc';$s.freeze if frozen
              begin;r=$s.slice!(BangGood.new,arg);puts r==nil ? 'nil' : r.inspect;rescue TypeError,RangeError,FrozenError,RuntimeError=>e;puts e.class,e.message;end
              puts $s.inspect
             end
            end
            [false,true].each do |frozen|
             $s='abc';$s.freeze if frozen
             begin;$s.slice!;rescue ArgumentError=>e;puts e.message;end
             begin;$s.slice!(BangBad.new,BangGood.new,1);rescue ArgumentError=>e;puts e.message;end
             begin;puts $s.slice!((..'z')).inspect;rescue TypeError,FrozenError=>e;puts e.class,e.message;end
            end
            s='abc';n='a'.b
            class << n;def to_str;raise 'to_str called';end;end
            class << s
             def slice(*a);raise 'slice called';end
             def [](*a);raise 'bracket called';end
             def length;raise 'length called';end
             def bytes;raise 'bytes called';end
             def bytesize;raise 'bytesize called';end
             def index(*a);raise 'index called';end
             def byteslice(*a);raise 'byteslice called';end
            end
            puts s.slice!(n).encoding.name,s.inspect
            puts s.slice!(0).inspect,s.inspect
            puts s.slice!(0,1) { raise 'block called' },s.inspect
            class << s;def slice!(*a);'singleton bang';end;end
            puts s.slice!(0)
            class String;def slice!(*a);'class bang';end;end
            puts 'abc'.slice!(0),'abc'.slice(0),'abc'[0]
            class String;private :slice!;end
            begin;'abc'.slice!(0);rescue NoMethodError;puts 'private bang';end
            puts 'abc'.slice(0),'abc'[0]
            """;
        AssertOracle(source,"329bfcffd2d21840c7041af57711061b71f54591eeb3e2bf1bfdb94669f34a18",json,optimize,1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesReceiverMetadataBorrowedBuffersSnapshotsAndResultIndependence(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute(); }
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class BangSubclass < String;end;$subclass=BangSubclass;$seed='é';$base=String");
        var type=Reference(globals["$seed"]!).GetType();
        var tag=type.GetProperty("Encoding")!.GetValue(Reference(globals["$seed"]!))!;
        var constructor=type.GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(RubyClass),tag.GetType(),typeof(byte[])],null)!;
        var borrowed=new byte[]{0xc3,0xa9,97};
        var text=constructor.Invoke([Reference(globals["$subclass"]!),tag,borrowed]);
        var wrap=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
        globals["$s"]=wrap.Invoke(null,[text]);
        Run("class << $s;def marker;7;end;end;$s.length;$s.inspect;$snapshot=$s.b;$hash={$s.to_s=>9};$receiver=$s;$r=$s.slice!(0);raise 'mutation' if $s!='a' || $r!='é' || $s.length!=1 || $s.marker!=7;$r << '!';raise 'snapshot' if $snapshot.bytes!=[195,169,97] || $hash['éa']!=9;$s << 'z';raise 'result independence' if $r!='é!' || $s!='az';begin;$r.marker;raise 'singleton copied';rescue NoMethodError;end");
        Assert.Same(text,Reference(globals["$s"]!));
        Assert.Same(Reference(globals["$subclass"]!),type.GetProperty("Class")!.GetValue(text));
        Assert.Same(Reference(globals["$base"]!),type.GetProperty("Class")!.GetValue(Reference(globals["$r"]!)));
        Assert.Equal(new byte[]{0xc3,0xa9,97},borrowed);
        Run("$s.replace('abc');$needle='a'.b;$r=$s.slice!($needle);$r << '!';raise 'tag/copy' if $r.encoding.name!='ASCII-8BIT' || $needle!='a' || $s!='bc';$s.replace('éa');$r=$s.slice!($s);raise 'selfselector' if $r!='éa' || $s!='';$r << '!';raise 'self independence' if $s!=''");
        Assert.NotSame(text,Reference(globals["$r"]!));
        Run("$s='';$s << 'aéz';$s.length;$s.inspect");
        text=Reference(globals["$s"]!);
        var backing=type.GetField("backing",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var original=backing.GetValue(text)!;
        var buffer=(byte[])original.GetType().GetProperty("Bytes")!.GetValue(original)!;
        Assert.True(buffer.Length>4);buffer.AsSpan(4).Fill(255);
        Run("$r=$s.slice!(1,1);raise 'logical capacity' if $s!='az' || $r!='é' || $s.length!=2 || !$s.valid_encoding?;$s << 'X';$r << 'Y';raise 'independent' if $s!='azX' || $r!='éY'");
        Assert.Equal(new byte[]{97,195,169,122},buffer[..4]);
        Assert.All(buffer[4..],b=>Assert.Equal((byte)255,b));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void RejectsFrozenWithoutTouchingPrimedFieldsAndKeepsNoopCaches(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute(); }
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("$s='éabc';$s << 'z';$s.length;$s.inspect");
        var text=Reference(globals["$s"]!);var type=text.GetType();
        type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(text,true);
        type.GetProperty("Value")!.GetValue(text);
        var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var before=fields.Select(f=>f.GetValue(text)).ToArray();
        Run("[0,99,'x','',(0..1),(99..99)].each do |selector|;begin;$s.slice!(selector);raise 'frozen missed';rescue FrozenError;end;end;begin;$s.slice!(99,-1);raise 'frozen missed';rescue FrozenError;end");
        Assert.Equal(before,fields.Select(f=>f.GetValue(text)).ToArray());
        Run("$s='éabc';$s << 'z';$s.length;$s.inspect");
        text=Reference(globals["$s"]!);type.GetProperty("Value")!.GetValue(text);
        before=fields.Select(f=>f.GetValue(text)).ToArray();
        Run("raise 'nil' if $s.slice!(99)!=nil || $s.slice!(0,-1)!=nil || $s.slice!('missing')!=nil;raise 'empty' if $s.slice!(5,0)!='' || $s.slice!('')!='';raise 'changed' if $s!='éabcz' || $s.length!=5");
        Assert.Equal(before,fields.Select(f=>f.GetValue(text)).ToArray());
    }
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void CarriesAndResetsNativeBrokenCodeRangeAcrossSupportedApis(bool json,bool optimize)
    {
        const string source = """
            def stale;v="a\xFFb".b.force_encoding('UTF-8');v.slice!(-2);v;end
            def state(s);puts s.inspect,s.valid_encoding?,s.ascii_only?,s.length;end
            [1,-2,1.0,(1..1)].each do |selector|
             s="a\xFFb".b.force_encoding('UTF-8');s.valid_encoding?;r=s.slice!(selector);state(s);state(r)
            end
            s=stale;state(s);state(s.to_s);state(s.b);state(s.ljust(0));state(s.rjust(0));state(s.center(0));state(s.lstrip);begin;s.rstrip;rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end;begin;s.strip;rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end;state(s.slice(0,99));state(s['a']);state(s.chr);state(s.reverse);state(s*1);state(s*2);state(s*0);state(''+s);state(s+'')
            begin;s+"\xFF".b;rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            begin;s.slice!("\xFF".b);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            state(s)
            s=stale;s.force_encoding('UTF-8');state(s);s.force_encoding('BINARY');state(s);s.force_encoding('UTF-8');state(s)
            s=stale;s.replace(s);state(s);s.replace(stale);state(s);s.replace('ab');state(s)
            s=stale;s << '';state(s);s=stale;s << stale;state(s);s='';s << stale;state(s)
            s=stale;s.clear;state(s);s=stale;s.setbyte(0,97);state(s)
            [99,'x','',(0..0)].each do |selector|;s=stale;begin;r=s.slice!(selector);puts r==nil ? 'nil' : r.inspect;rescue TypeError=>e;puts e.message;end;state(s);end
            class BangRecache
             def to_int;$s.replace("a\xFFb".b.force_encoding('UTF-8'));puts $s.length,$s.valid_encoding?,$s.ascii_only?;1;end
            end
            $s='abc';r=$s.slice!(BangRecache.new);state($s);state(r)
            class BangLengthRecache
             def to_int;puts $s.length;1;end
            end
            $s="\xC3\xA9\x80a".b.force_encoding('UTF-8');puts $s.length;r=$s.slice!(1,BangLengthRecache.new);state($s);state(r)
            """;
        AssertOracle(source,"705ab36c9cc5535d4103e2a4b78897bf672023340974fc5fa17b221363502d91",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InterpolationPreservesBrokenMetadataAndSequentialCompatibility(bool json,bool optimize)
    {
        const string source = """
            def show_interp(x)
             puts x.inspect,x.encoding.name,x.valid_encoding?,x.ascii_only?
            end
            s="a\xFFb".b.force_encoding('UTF-8');s.slice!(-2)
            puts 'source';show_interp(s)
            puts 'solo';show_interp("#{s}")
            puts 'prefix';show_interp("x#{s}")
            puts 'empty dynamic';show_interp("#{''}#{s}")
            puts 'binary mixed'
            begin;show_interp("#{s}#{"\xFF".b}");rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
            puts 'priming';puts s;puts s.valid_encoding?,s.ascii_only?
            puts 'warm solo';show_interp("#{s}")
            puts 'warm binary'
            begin;show_interp("#{s}#{"\xFF".b}");rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end

            puts 'prefix stale binary';show_interp("x#{s}#{"\xFF".b}")
            empty='';puts 'dynamic suffix';show_interp("#{s}#{empty}")
            puts 'dynamic suffix binary';show_interp("#{s}#{empty}#{"\xFF".b}")
            puts 'normal symbol',:"#{'abc'}".inspect
            begin;puts :"#{s}".inspect;rescue EncodingError=>e;puts e.class,e.message;end
            puts 'prefixed symbol',:"x#{s}".inspect
            """;
        AssertOracle(source,"1eacffa37f1e0d592ed4797e799e3ca6ccb014be6f51db648e29d217c5a5ea28",json,optimize,2);
    }

    private static void AssertOracle(string source,string hash,bool json,bool optimize,int repeats)
    {
        using var output = new FreezeWriter { NewLine="\n" };
        var runtime = new RubyInterpreter(output,optimize ? new IdentityOptimizer() : null);
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        output.Freeze=()=> { var text=Reference(globals["$s"]!);text.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(text,true); };
        using var script = runtime.PrepareBytecode(source.Replace("$s.freeze","puts '__freeze__'"),useJson:json);
        for(var i=0;i<repeats;i++)
        {
            output.GetStringBuilder().Clear();script.Execute();
            Assert.Equal(hash,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }
    private sealed class FreezeWriter : StringWriter
    {
        public Action? Freeze {get;set;}
        private bool skipNewline;
        public override void Write(string? value)
        {
            if(value=="__freeze__") {Freeze?.Invoke();skipNewline=true;return;}
            base.Write(value);
        }
        public override void Write(char value)
        {
            if(skipNewline && value=='\n') {skipNewline=false;return;}
            base.Write(value);
        }
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
