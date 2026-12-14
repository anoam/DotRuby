using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayJoinTests
{
    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Bytes(bool json,bool optimize)
    {
        const string source = """
            def make(i)
             if i==0;return '';end
             if i==1;return 'a';end
             if i==2;return 'é';end
             if i==3;return "\xFF";end
             if i==4;return "\xC3";end
             if i==5;return "\xA9";end
             if i==6;return 'a'.tr('^x','é');end
             if i==7;return "bb".tr("a-e","\u{D7FF}-\u{E002}");end
             if i==8;s='é';s[0]='a';return s;end
            end
            [0,1,2,3,4,5,6,7,8].each do |x|
             [0,1,2,3,4,5,6,7,8].each do |y|
              ['UTF-8','US-ASCII','ASCII-8BIT'].each do |xt|
               ['UTF-8','US-ASCII','ASCII-8BIT'].each do |yt|
                [nil,'','|','é'.b].each do |sep|
                 left=make(x);right=make(y);left.force_encoding(xt);right.force_encoding(yt)
                 begin
                  r=[left,right].join(sep);puts r.encoding.name,r.valid_encoding?,r.ascii_only?,r.bytesize,r.length,r.dump
                 rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
                end
               end
              end
             end
            end
            """;
        Check(source,"7fb731050d1736cb2465f05e8ae8ce094174abd30d1975a729025ceaa5742c09",json,optimize);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Cycles(bool json,bool optimize)
    {
        const string source = """
            a=[];a << a
            b=[];c=[b];b << c
            [a,b,[a],[[],a]].each do |v|
             begin;puts v.join('|');rescue ArgumentError=>e;puts e.class,e.message;end
            end
            class RecursiveJoinConversion
             def to_ary;[self];end
             private :to_ary
            end
            begin;puts [RecursiveJoinConversion.new].join;rescue ArgumentError=>e;puts e.message;end
            class FreshRecursiveJoinConversion
             def to_ary;[self,'x'];end
             private :to_ary
            end
            begin;puts [FreshRecursiveJoinConversion.new].join;rescue ArgumentError=>e;puts e.message;end
            class BackJoinConversion
             def to_ary;$a;end
            end
            $a=[BackJoinConversion.new];begin;puts $a.join;rescue ArgumentError=>e;puts e.message;end
            puts ['ok',[1,2],[],[3]].join('|')
            class Float
             def to_ary;[2.5];end
            end
            begin;puts [2.5].join;rescue ArgumentError=>e;puts e.message;end
            """;
        Check(source,"c6cda9caac191336a57e2e7ccb203c4d9a8f7282ffc6c46e79f86d062a295bcc",json,optimize);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Helpers(bool json,bool optimize)
    {
        const string source = """
            a=['a','b'];s='|';t='a'
            class << a
             def each;raise 'each';end
             def length;raise 'length';end
             def [];raise 'reader';end
             def to_ary;raise 'array conversion';end
             def to_s;raise 'array to_s';end
            end
            class << s
             def to_str;raise 'sep conversion';end
             def to_s;raise 'sep to_s';end
            end
            class << t
             def to_str;raise 'text conversion';end
             def to_s;raise 'text to_s';end
            end
            puts a.join(s),[t,t].join(s),[a].join(s)
            b=['nested'];class << b
             def to_str;puts 'array to_str';'discarded';end
             def join(*args);raise 'nested join';end
            end
            puts [b].join(s);puts [nil,b].join(s)
            class Array;def join(*args);'override';end;end
            puts a.join(s)
            """;
        Check(source,"f0433a2c28ec8e4b463331804995818bc4bf04e55bedfabee8022692ed181703",json,optimize);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Matrix(bool json,bool optimize)
    {
        const string source = """
            def report(s)
             puts s.class,s.encoding.name,s.valid_encoding?,s.ascii_only?,s.bytesize,s.length,s.dump
            end
            [[],[''],['a'],['a','b'],[nil,true,false,1,2.5,:x],[[],[]],[['a'],[],['b',['c']]],['a',[],[]]].each do |a|
             [nil,'','|','é','\xFF'.b].each do |sep|
              begin;r=a.join(sep) {raise 'block'};report(r);r << '!';report(r);rescue Encoding::CompatibilityError=>e;puts e.class,e.message;end
             end
            end
            $,=':';puts ['a','b'].join,['a','b'].join(nil),['a','b'].join('-');$,=nil
            class Separator
             def to_str;puts 'sep';$a << 'tail';'|';end
             private :to_str
            end
            [[],['a'],['a','b']].each do |seed|
             $a=seed;puts $a.join(Separator.new);puts $a.length
            end
            class NoSeparator
             def to_str;raise 'separator';end
            end
            puts [].join(NoSeparator.new)
            begin;['a'].join(NoSeparator.new);rescue RuntimeError=>e;puts e.message;end
            [nil,true,1,Object.new].each do |s|
             begin;puts [].join(s);puts ['a'].join(s);rescue TypeError=>e;puts e.message;end
            end
            begin;[].join(1,2);rescue ArgumentError=>e;puts e.message;end
            class GlobalConverter
             def to_str;raise 'global conversion';end
            end
            $,='old'
            [1,false,GlobalConverter.new].each do |value|
             begin;puts 'rhs';$,=value;rescue TypeError=>e;puts e.message;end
             puts ['a','b'].join
            end
            $,=nil
            """;
        Check(source,"e27698f6032a11e7466595202dba2f85a788135690a482355a9af9128b286636",json,optimize);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Mutation(bool json,bool optimize)
    {
        const string source = """
            class JoinMutation
             def initialize(mode);@mode=mode;@calls=0;end
             def to_str
              @calls+=1;puts @mode,@calls
              if @calls==1
               if @mode==0;$a << 'tail';end
               if @mode==1;$a.clear;end
               if @mode==2;$a.replace(['new','end']);end
               if @mode==3;$a[0]='changed';end
               if @mode==4;$a[0]=nil;end
               if @mode==5;$a.shift;end
               if @mode==6;$sep.replace('!');end
               if @mode==7;$a[0]=:a;end
               if @mode==8;$a[0]=:é;end
              end
              'S'
             end
             private :to_str
            end
            [0,1,2,3,4,5,6,7,8].each do |mode|
             [0,1,2].each do |offset|
              $sep='|';o=JoinMutation.new(mode);$a=[];offset.times {$a << 'prefix'};$a << o;$a << 'end'
              begin;puts $a.join($sep);rescue EncodingError,TypeError,ArgumentError=>e;puts e.class,e.message;end
              puts $a.length
             end
            end
            class LiveJoin
             def to_str;nil;end
             def to_s;$a.replace(['new','next','last']);'S';end
            end
            $a=[LiveJoin.new,'old'];puts $a.join('|')
            class JoinReentry
             def to_str;nil;end
             def to_s;puts ['inner',1].join('/');'outer';end
            end
            puts [JoinReentry.new,2].join('|')
            
            class ClearingSeparator
             def initialize(s);@s=s;end
             def to_str;$a.clear;@s;end
             private :to_str
            end
            ['','a','ab','abc'].each do |s|
             $a=['x'];begin;r=$a.join(ClearingSeparator.new(s));puts r.encoding.name,r.bytesize;rescue ArgumentError=>e;puts e.class,e.message;end
            end
            """;
        Check(source,"df28683c5c373847870a079aa11057afb83b685e8f574382e5aa6392cf017efc",json,optimize);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Protocol(bool json,bool optimize)
    {
        const string source = """
            class JoinProtocol
             def initialize(s,a,t);@s=s;@a=a;@t=t;end
             def to_str;puts 'str';@s;end
             def to_ary;puts 'ary';@a;end
             def to_s;puts 's';@t;end
             private :to_str
             private :to_ary
             private :to_s
            end
            [nil,'S',false,1,[]].each do |s|
             [nil,['A',['B']],false,1,'bad'].each do |a|
              begin;puts [JoinProtocol.new(s,a,'T')].join('|');rescue TypeError=>e;puts e.class,e.message;end
             end
            end
            [nil,false,1,[],Object.new].each do |t|
             o=JoinProtocol.new(nil,nil,t);r=[o].join;puts r.class,r.encoding.name,r.bytesize>0,r==o.to_s if false
             puts r.class,r.encoding.name,r.bytesize>0
            end
            class JoinFailure
             def to_str;puts 'raise str';raise 'exploded';end
             private :to_str
            end
            begin;puts [JoinFailure.new].join;rescue RuntimeError=>e;puts e.message;end
            class JoinAryFailure
             def to_ary;puts 'raise ary';raise 'exploded';end
             private :to_ary
            end
            begin;puts [JoinAryFailure.new].join;rescue RuntimeError=>e;puts e.message;end
            class JoinSFailure
             def to_s;puts 'raise s';raise 'exploded';end
             private :to_s
            end
            begin;puts [JoinSFailure.new].join;rescue RuntimeError=>e;puts e.message;end
            """;
        Check(source,"a9436ac25c22360dfa0473b77df2aa19cdf800dec952ad4d7e7ed12d25982169",json,optimize);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void PreparedLookupAndPrivate(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string s){using var c=runtime.PrepareBytecode(s,useJson:json);c.Execute();}
        Run("$a=['a','b'];$b=['c']");using var query=runtime.PrepareBytecode("puts $a.join('|')",useJson:json);
        query.Execute();Assert.Equal("a|b\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def join(*args);'changed';end;end");query.Execute();Assert.Equal("changed\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class << $a;def join(*args);'singleton';end;end;class Array;private :join;end");query.Execute();
        Run("begin;$b.join;rescue NoMethodError;puts 'private';end");Assert.Equal("singleton\nprivate\n",output.ToString());
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void ReadOnlyStorageAndFreshMutableBaseString(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
        void Run(string s){using var c=runtime.PrepareBytecode(s,useJson:json);c.Execute();}
        Run("class JoinSub < Array;end;$sub=JoinSub;$seed=['x','y'];$text='x';$sep='|';$strclass=String");
        var type=Reference(globals["$seed"]!).GetType();var field=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var frozen=type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!;var borrowed=(Array)field.GetValue(Reference(globals["$seed"]!))!;var slots=borrowed.Cast<object>().ToArray();
        var constructor=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single();var implicitValue=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
        var a=(RubyObject)constructor.Invoke([Reference(globals["$sub"]!),borrowed]);globals["$a"]=implicitValue.Invoke(null,[a]);
        Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");frozen.SetValue(a,true);
        var metadata=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(f=>f.GetValue(a)).ToArray();
        Run("$r=$a.join($sep);$q=$a.join($sep);raise 'base' if $r.class!=String;raise 'value' if $r!='x|y';$r << '!';raise 'independence' if $q!='x|y';raise 'metadata' if $a.marker!=7");
        Assert.Same(borrowed,field.GetValue(a));Assert.Equal(slots,borrowed.Cast<object>().ToArray());Assert.Equal(metadata,typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Select(f=>f.GetValue(a)).ToArray());
        Run("$a=[];$a.push('a','b','c','d','e','f','g','h');$a.pop(6)");a=(RubyObject)Reference(globals["$a"]!);var backing=(Array)field.GetValue(a)!;var before=backing.Cast<object>().ToArray();
        Run("raise 'capacity' if $a.join('|')!='a|b'");Assert.Same(backing,field.GetValue(a));Assert.Equal(before,backing.Cast<object>().ToArray());
        // The host allocates the String subclass. Ruby installs the conversion traps before freezing it.
        Run("class JoinStringSub < String;end;$textclass=JoinStringSub");var text=Reference(globals["$text"]!);var textType=text.GetType();var encoding=textType.GetProperty("Encoding")!.GetValue(text)!;
        var textConstructor=textType.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single(c=>c.GetParameters().Length==3 && c.GetParameters()[2].ParameterType==typeof(string));
        var subText=textConstructor.Invoke([Reference(globals["$textclass"]!),encoding,"hello"]);
        globals["$t"]=implicitValue.Invoke(null,[subText]);
        Run("""
            class << $t
              def to_s; raise 'to_s'; end
              def to_str; raise 'to_str'; end
            end
            $t.freeze
            raise 'frozen input' unless $t.frozen?
            $a = [$t]
            $r = $a.join
            raise 'class' if $r.class != String
            $r << '!'
            raise 'source' if $t != 'hello'
            """);
        Assert.NotSame(subText,Reference(globals["$r"]!));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OptimizerGlobalWriteRetainsTypeGuardAndRhsEffects(bool json)
    {
        using var output=new StringWriter();var runtime=new RubyInterpreter(output,new InvalidWriteOptimizer());
        using var code=runtime.PrepareBytecode("nil",useJson:json);
        var error=Assert.Throws<RubyRaisedException>(()=>code.Execute());Assert.Contains("value of $, must be String",error.Message);
        Assert.True(Globals(runtime).Contains("$effect"));Assert.False(Globals(runtime).Contains("$,"));
    }
    private sealed class InvalidWriteOptimizer:IPlanOptimizer
    {
        public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)=>plan with {Body=new ExecutionPlan.GlobalWrite("$,",new ExecutionPlan.GlobalWrite("$effect",new ExecutionPlan.SmallIntegerLiteral(7)))};
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void ChangedPrefixEncodingObjectUsesNativeEncodingCopy(bool json,bool optimize)
    {
        const string source = """
            class Encoding
             def to_s;puts 'encoding to_s';name;end
            end
            class PrefixEncodingConversion
             def initialize(encoding);@encoding=encoding;@calls=0;end
             def to_str;@calls+=1;puts @calls;$a[0]=@encoding;'tail';end
             private :to_str
            end
            [Encoding::UTF_8,Encoding::US_ASCII,Encoding::ASCII_8BIT].each do |encoding|
             $a=['prefix',PrefixEncodingConversion.new(encoding),'end'];r=$a.join('|');puts r,r.encoding.name
            end
            class Encoding
             def to_ary;[];end
             private :to_ary
            end
            [Encoding::UTF_8,Encoding::US_ASCII,Encoding::ASCII_8BIT].each do |encoding|
             $a=['prefix',PrefixEncodingConversion.new(encoding),'end'];r=$a.join('|');puts r,r.encoding.name
            end
            """;
        Check(source,"eae4fc2d27698e8ee2761432cb0b07d1f3ae8c2694bf0a18ae31e7f50b48b1e5",json,optimize);
    }

    private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Check(string source,string expected,bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};using var code=new RubyInterpreter(output,optimize?new IdentityOptimizer():null).PrepareBytecode(source,useJson:json);code.Execute();
        Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer:IPlanOptimizer {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
