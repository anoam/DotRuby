using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class StringElementWriteTests
{
    [Theory]
    [InlineData(false,false)] [InlineData(false,true)] [InlineData(true,false)] [InlineData(true,true)]
    public void WritesNumericRangeAndStringSelectorsAcrossByteEncodings(bool json,bool optimize)
    {
        const string source = """
            def report(s,args,v)
             copy=s.b;h={s=>7};before=s.inspect
             begin;r=s.[]=(*args,v) {raise 'block called'};puts r==v,s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?,s.length;rescue IndexError,RangeError,Encoding::CompatibilityError=>e;puts e.class,e.message,s.inspect;end
             puts copy.inspect==before,h[copy]
            end
            ['UTF-8','US-ASCII','BINARY'].each do |tag|
             ['', 'abc','aé😀z',"a\x00b","\xFFa","\xC3","\xE1\x80","\xC3\xA9\x80a","\xED\xA0\x80a",'a'*100+"\xC3\xA9\x80"].each do |raw|
              ['UTF-8','US-ASCII','BINARY'].each do |vtag|
               ['', 'X','é',"\xFF","\xA9"].each do |value|
                v=value.b.force_encoding(vtag)
                [-9223372036854775808,-9,-3,-1,0,1,2,3,4,120,9223372036854775807,1.9,-1.9].each do |pos|
                 report(raw.b.force_encoding(tag),[pos],v)
                 [-1,0,1,3,9223372036854775807].each do |len|;report(raw.b.force_encoding(tag),[pos,len],v);end
                end
                [(0..1),(0...1),(-2..-1),(3..3),(4..4),(-9..0),(3..1),(..1),(...1),(1..),(1...),(nil..nil),(nil...nil),(..-9223372036854775808),(0..9223372036854775807),(1..9223372036854775807)].each do |range|;report(raw.b.force_encoding(tag),[range],v);end
                ['UTF-8','US-ASCII','BINARY'].each do |ntag|
                 ['', 'a','é',"\xFF","\xA9","\x80",'x'*150].each do |needle|;report(raw.b.force_encoding(tag),[needle.b.force_encoding(ntag)],v);end
                end
               end
              end
              [-3,-1,0,1,3,9].each do |pos|
               s=raw.b.force_encoding(tag);begin;r=s.[]=(pos,s);puts r==s,s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?;rescue IndexError=>e;puts e.message;end
               s=raw.b.force_encoding(tag);begin;s[pos,2]=s;puts s.inspect;rescue IndexError=>e;puts e.message;end
              end
              s=raw.b.force_encoding(tag);begin;s[s]=s;puts s.inspect;rescue IndexError=>e;puts e.message;end
             end
            end
            """;
        AssertOracle(source,"56f990b291a94b0338607165d0ebc171bd9df649ddf4e95a3f013a63170e245c",json,optimize,2);
    }

    [Theory]
    [InlineData(false,false)] [InlineData(false,true)] [InlineData(true,false)] [InlineData(true,true)]
    public void CapturesSinglebyteModeRangeSizeAndLiveCallbackBytes(bool json,bool optimize)
    {
        const string source = """
            class WriteIndex
             def initialize(n,after,tag,name);@n=n;@after=after;@tag=tag;@name=name;end
             def to_int;puts @name;$s.replace(@after).force_encoding(@tag);@n;end
             private :to_int
             def <=>(other);0;end
             def inspect;'endpoint';end
            end
            class WriteValue
             def initialize(after,tag,value);@after=after;@tag=tag;@value=value;end
             def to_str;puts 'rhs';$s.replace(@after).force_encoding(@tag);@value;end
             private :to_str
            end
            def report_write(args,v)
             begin;r=$s.[]=(*args,v);puts r==v;rescue IndexError,RangeError,Encoding::CompatibilityError=>e;puts e.class,e.message;end
             puts $s.inspect,$s.encoding.name,$s.valid_encoding?,$s.ascii_only?,$s.length
            end
            ['abc','éab',''].each do |initial|
             ['aé😀z','x','',"\xFFa"].each do |after|
              ['UTF-8','US-ASCII','BINARY'].each do |tag|
               [-5,-3,-2,-1,0,1,2,3,4,6].each do |pos|
                $s=initial.b.force_encoding('UTF-8');report_write([pos],WriteValue.new(after,tag,'Q'))
                $s=initial.b.force_encoding('UTF-8');report_write([WriteIndex.new(pos,after,tag,'index')],WriteValue.new('éXYZ',tag,'Q'))
                $s=initial.b.force_encoding('UTF-8');report_write([WriteIndex.new(pos,after,tag,'index'),WriteIndex.new(2,'XYZ','UTF-8','length')],WriteValue.new('aé😀z',tag,'Q'))
                $s=initial.b.force_encoding('UTF-8');report_write([(WriteIndex.new(pos,after,tag,'begin')..WriteIndex.new(-1,'XYZ','UTF-8','end'))],WriteValue.new('aé😀z',tag,'Q'))
                $s=initial.b.force_encoding('UTF-8');report_write([(WriteIndex.new(pos,after,tag,'begin')...)],WriteValue.new('aé😀z',tag,'Q'))
                $s=initial.b.force_encoding('UTF-8');report_write([(..WriteIndex.new(pos,after,tag,'end'))],WriteValue.new('aé😀z',tag,'Q'))
               end
              end
             end
            end
            $s='abc';$v='Q';class MutateRhsIndex;def to_int;$v.replace('é');1;end;end
            report_write([MutateRhsIndex.new],$v)
            $s='abc';report_write(['b'],WriteValue.new('éab','UTF-8','Q'))
            """;
        AssertOracle(source,"fb98cf6733252b2eebbb4d7036d69eb96069609281bd28fe8a19a9efe9371a48",json,optimize,2);
    }

    [Theory]
    [InlineData(false,false)] [InlineData(false,true)] [InlineData(true,false)] [InlineData(true,true)]
    public void OrdersConversionBoundsFrozenAndErrors(bool json,bool optimize)
    {
        const string source = """
            class WriteGood
             def to_int;puts 'int';1;end
             private :to_int
            end
            class WriteBad
             def to_int;puts 'bad int';false;end
             def to_str;puts 'bad str';false;end
            end
            class WriteOnlyString
             def to_str;puts 'str';'Q';end
             private :to_str
            end
            class WriteOnlyDisplay
             def to_s;raise 'to_s';end
             def to_i;raise 'to_i';end
            end
            class WriteRaises
             def to_str;$s.replace('effect');raise 'value raised';end
            end
            class WriteFreeze
             def initialize(n);@n=n;end
             def to_int;puts 'freeze int';$s.freeze;@n;end
             def to_str;puts 'freeze str';$s.freeze;'Q';end
            end
            [nil,true,false,'a',:a,[],{},Object.new,WriteBad.new,WriteOnlyString.new,WriteOnlyDisplay.new,9223372036854775808,-9223372036854775809,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |arg|
             [false,true].each do |frozen|
              $s='abc';$s.freeze if frozen
              begin;$s.[]=(arg,WriteOnlyString.new);rescue TypeError,RangeError,IndexError,FrozenError=>e;puts e.class,e.message;end
              $s='abc';$s.freeze if frozen
              begin;$s.[]=(WriteGood.new,arg,WriteOnlyString.new);rescue TypeError,RangeError,IndexError,FrozenError=>e;puts e.class,e.message;end
              $s='abc';$s.freeze if frozen
              begin;$s.[]=(arg,WriteGood.new,WriteOnlyString.new);rescue TypeError,RangeError,IndexError,FrozenError=>e;puts e.class,e.message;end
             end
            end
            [-9,-1,0,3,9,'absent','',(0..1),(9..10)].each do |selector|
             [nil,true,false,65,1.5,:a,[],{},Object.new,WriteBad.new,WriteOnlyDisplay.new,WriteOnlyString.new].each do |value|
              $s='abc';begin;r=$s.[]=(selector,value);puts r==value,$s.inspect;rescue TypeError,IndexError,RangeError=>e;puts e.class,e.message;end
              $s='abc';$s.freeze;begin;r=$s.[]=(selector,value);puts r==value;rescue TypeError,IndexError,RangeError,FrozenError=>e;puts e.class,e.message;end
             end
            end
            [-9,-1,0,1,3,9].each do |pos|
             $s='abc';begin;$s.[]=(WriteFreeze.new(pos),'Q');rescue FrozenError,IndexError=>e;puts e.class,e.message;end
             $s='abc';begin;$s.[]=(pos,WriteFreeze.new(0));rescue FrozenError,IndexError=>e;puts e.class,e.message;end
             [-1,0,1].each do |len|
              $s='abc';begin;$s.[]=(WriteFreeze.new(pos),WriteFreeze.new(len),WriteOnlyString.new);rescue FrozenError,IndexError=>e;puts e.class,e.message;end
             end
            end
            $s='abc';begin;$s.[]=(0,WriteRaises.new);rescue RuntimeError=>e;puts e.message,$s;end
            $s='abc';$s.freeze
            begin;$s.[]=;rescue ArgumentError=>e;puts e.message;end
            begin;$s.[]=(WriteBad.new);rescue ArgumentError=>e;puts e.message;end
            begin;$s.[]=(WriteBad.new,WriteBad.new,WriteBad.new,0);rescue ArgumentError=>e;puts e.message;end
            """;
        AssertOracle(source,"7ac157e5913a79c32e2fe549a635ffac17a06bafa870547f66e234586361c30e",json,optimize,1);
    }

    [Theory]
    [InlineData(false,false)] [InlineData(false,true)] [InlineData(true,false)] [InlineData(true,true)]
    public void PreservesOriginalRhsAndIndependentNativeDispatch(bool json,bool optimize)
    {
        const string source = """
            class WriteRhs
             def to_str;puts 'convert';'Q';end
             private :to_str
            end
            v=WriteRhs.new;s='abc';puts s.[]=(1,v)==v,s.inspect
            s='abc';puts (s[1]=v)==v,s.inspect
            s='abc';puts (s[1,1]=v)==v,s.inspect
            s='abc';puts (s[1..1]=v)==v,s.inspect
            s='abc';puts (s['b']=v)==v,s.inspect
            s='abc';n='b';v='X'
            class << n;def to_str;raise 'needle to_str';end;end
            class << v;def to_str;raise 'rhs to_str';end;end
            class << s
             def [](a);raise 'getter';end
             def slice(*a);raise 'slice';end
             def slice!(*a);raise 'slice bang';end
             def index(*a);raise 'index';end
             def length;raise 'length';end
             def bytes;raise 'bytes';end
             def bytesize;raise 'bytesize';end
             def replace(a);raise 'replace';end
             def insert(*a);raise 'insert';end
            end
            puts s.[]=(n,v)==v,s.inspect
            class << s;def []=(*args);'override';end;end
            puts s.[]=(1,v),(s[1]=v)==v,(s[1,2]=v)==v,(s[n]=v)==v
            class String;def []=(*args);'class override';end;end
            puts 'abc'.[]=(1,v),('abc'[1]=v)==v,'abc'[1],'abc'.slice(1)
            class String;private :[]=;end
            begin;'abc'.[]=(1,v);rescue NoMethodError;puts 'private setter';end
            begin;'abc'[1]=v;rescue NoMethodError;puts 'private syntax';end
            """;
        AssertOracle(source,"a7e2ea58d25956e589ed99d7e68a65a059b91cccd508cbe98d508afa0b0918b6",json,optimize,1);
    }

    [Theory]
    [InlineData(false,false)] [InlineData(false,true)] [InlineData(true,false)] [InlineData(true,true)]
    public void UpdatesFourStateCoderangesIncludingStaleSources(bool json,bool optimize)
    {
        const string source = """
            def state(s);puts s.inspect,s.encoding.name,s.valid_encoding?,s.ascii_only?,s.length;end
            def stale(raw,tag);s=raw.b.force_encoding(tag);s.length;s.slice!(1);s;end
            ['UTF-8','US-ASCII','BINARY'].each do |tag|
             ['abc','aéb',"a\xFFb"].each do |raw|
              ['', 'X','é',"\xFF"].each do |vraw|
               [false,true].each do |prime|
                [0,1,3].each do |pos|
                 [-1,0,1,9].each do |len|
                  s=raw.b.force_encoding(tag);v=vraw.b.force_encoding(tag);s.valid_encoding? if prime;v.valid_encoding? if prime
                  begin;s.[]=(pos,len,v);rescue IndexError=>e;puts e.message;end;state(s);state(v)
                  s=stale(raw,tag);v=stale('aéb',tag);begin;s.[]=(pos,len,v);rescue IndexError=>e;puts e.message;end;state(s);state(v)
                 end
                end
               end
              end
             end
            end
            s=stale('aéb','UTF-8');s[0,0]='';state(s)
            s=stale("a\xFFb",'UTF-8');s[1,0]='';state(s)
            """;
        AssertOracle(source,"a7f279936f15449a3abe755fc02af5b204b8e70b976b10bcc0d243967863780a",json,optimize,2);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesIdentityMetadataBorrowedBuffersSnapshotsAndLogicalCapacity(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class WriteSubclass < String;end;$subclass=WriteSubclass;$seed='é';$base=String");
        var type = Reference(globals["$seed"]!).GetType();
        var tag = type.GetProperty("Encoding")!.GetValue(Reference(globals["$seed"]!))!;
        var constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic, null,
            [typeof(RubyClass), tag.GetType(), typeof(byte[])], null)!;
        var borrowed = new byte[] { 0xc3, 0xa9, 97 };
        var text = constructor.Invoke([Reference(globals["$subclass"]!), tag, borrowed]);
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        globals["$s"] = wrap.Invoke(null, [text]);
        Run("class << $s;def marker;7;end;end;$cache=[$s.length,$s.inspect];$snapshot=$s.b;$hash={$s.to_s=>9};$result=$s.[]=(1,0,$s)");
        Assert.Same(text, Reference(globals["$result"]!));
        Assert.Same(Reference(globals["$subclass"]!), type.GetProperty("Class")!.GetValue(text));
        Assert.Equal(new byte[] { 0xc3, 0xa9, 97 }, borrowed);
        Run("raise 'bytes/cache/meta' if $s.bytes!=[195,169,195,169,97,97] || $s.length!=4 || $s.marker!=7;raise 'snapshot/hash' if $snapshot.bytes!=[195,169,97] || $hash['éa']!=9;$s << '!'");
        var backing = type.GetField("backing", BindingFlags.Instance | BindingFlags.NonPublic)!;
        Run("$s='';$s << 'abc';$value='';$value << 'X';$cache=[$s.length,$s.inspect,$value.length,$value.inspect]");
        byte[] Buffer(string name)
        {
            var b = backing.GetValue(Reference(globals[name]!))!;
            return (byte[])b.GetType().GetProperty("Bytes")!.GetValue(b)!;
        }
        var original = Buffer("$s");var value = Buffer("$value");
        Assert.True(original.Length>3);Assert.True(value.Length>1);
        original.AsSpan(3).Fill(255);value.AsSpan(1).Fill(254);
        Run("$snapshot=$s.b;$hash={$s=>9};$v_snapshot=$value.b;$result=$s.[]=(1,0,$value);raise 'logical bytes' if $s!='aXbc' || $s.length!=4 || $value!='X';raise 'snapshots' if $snapshot!='abc' || $v_snapshot!='X' || $hash['abc']!=9;$value << '?';$s << '!'");
        Assert.Equal(new byte[] { 97,98,99 }, original[..3]);
        Assert.All(original[3..], b=>Assert.Equal((byte)255,b));
        Assert.Equal((byte)88,value[0]);Assert.All(value[1..],b=>Assert.Equal((byte)254,b));
    }

    [Theory]
    [InlineData(false)] [InlineData(true)]
    public void FrozenRejectionPreservesPrimedReceiverFields(bool json)
    {
        using var output=new StringWriter {NewLine="\n"};
        var runtime=new RubyInterpreter(output);
        void Run(string code) {using var script=runtime.PrepareBytecode(code,useJson:json);script.Execute();}
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("$s='éab';$s.length;$s.valid_encoding?;$s.ascii_only?;$snapshot=$s.b;$hash={$s=>7}");
        var text=Reference(globals["$s"]!);var type=text.GetType();
        type.GetProperty("Value")!.GetValue(text);
        type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(text,true);
        var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var before=fields.Select(f=>f.GetValue(text)).ToArray();
        Run("[0,1,3,'é','',(0..1)].each do |selector|;begin;$s.[]=(selector,'');rescue FrozenError;puts 'frozen';end;end;begin;$s.[]=(0,0,'');rescue FrozenError;puts 'frozen';end;raise 'snapshots' if $snapshot.bytes!=[195,169,97,98] || $hash['éab']!=7");
        Assert.Equal(string.Concat(Enumerable.Repeat("frozen\n",7)),output.ToString());
        Assert.Equal(before,fields.Select(f=>f.GetValue(text)).ToArray());
    }

    [Theory]
    [InlineData(false,false)] [InlineData(false,true)] [InlineData(true,false)] [InlineData(true,true)]
    public void AcceptsPrivateNumericStringValueAndObservesLiveSelfRhs(bool json,bool optimize)
    {
        const string source = """
            class WriteInspectEndpoint
             def <=>(other);0;end
             def to_int;99;end
             def inspect;puts 'endpoint inspect';7;end
            end
            range=(WriteInspectEndpoint.new..WriteInspectEndpoint.new)
            begin;'abc'.[]=(range,'Z');rescue RangeError=>e;puts e.class,e.message;end
            class Range;def inspect;puts 'range inspect';8;end;end
            begin;'abc'.[]=(range,'Z');rescue RangeError=>e;puts e.class,e.message;end
            class Integer
             def to_str;puts 'integer to_str';'Z';end
             private :to_str
            end
            s='abc';r=s.[]=(1,65);puts r==65,s.inspect
            s='abc';r=(s[1,1]=65);puts r==65,s.inspect
            class WriteReturnSelf
             def to_str;puts 'self rhs';$s.replace('éXYZ');$s;end
             private :to_str
            end
            [0,1,2,3].each do |pos|
             $s='abc';r=$s.[]=(pos,WriteReturnSelf.new);puts r.class,$s.inspect,$s.valid_encoding?,$s.ascii_only?
             $s='abc'.b.force_encoding('UTF-8');r=$s.[]=(pos,WriteReturnSelf.new);puts r.class,$s.inspect,$s.valid_encoding?,$s.ascii_only?
            end
            """;
        AssertOracle(source,"64e3e94afa285f85400d437a1398d8c0a58cb5dd9ef6deeba7f18b304f2668b4",json,optimize,1);
    }

    private static void AssertOracle(string source,string hash,bool json,bool optimize,int repeats)
    {
        using var output = new FreezeWriter { NewLine="\n" };
        var runtime = new RubyInterpreter(output,optimize ? new IdentityOptimizer() : null);
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        output.Freeze=()=> { var text=Reference(globals["$s"]!);text.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(text,true); };
        using var script=runtime.PrepareBytecode(source.Replace("$s.freeze","puts '__freeze__'"),useJson:json);
        for(var i=0;i<repeats;i++)
        {
            output.GetStringBuilder().Clear();script.Execute();
            Assert.Equal(hash,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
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
