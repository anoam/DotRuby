using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayMultiplyTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.class,a.length;a.each {|v|puts v};end
            [[],[nil],[false],[1,'x',nil,false]].each do |a|
             [0,1,2,3,9,0.9,1.9,2.9,-0.9].each do |n|
              r=a*n;report(r);r << 'new';puts a.length,r.length
             end
            end
            s='x';a=[s];b=a*3;b[0] << '!';puts a[0],b[1],b[2];b << 9;puts a.length,b.length
            inner=['x'];a=[inner];b=a*2;b[0] << 'tail';puts a[0].length,b[1].length
            cyc=[];cyc << cyc;r=cyc*2;r << 1;puts r[0].length,r[1].length,cyc.length,r.length
            [[],['a','b'],[['a'],[],['b',['c']]]].each do |a|
             ['',':','é'.b].each do |sep|r=a*sep;puts r.class,r.encoding.name,r.bytesize,r.dump;end
            end
            ['a'.tr('^x','é'),"bb".tr("a-e","\u{D7FF}-\u{E002}"),"\xFF"].each do |s|
             r=[s,s]*'|';puts r.encoding.name,r.valid_encoding?,r.ascii_only?,r.length,r.dump
            end
            $,='GLOBAL';puts ['a','b']*'', ['a','b']*':';$,=nil
            """;
        Check(source, "aa0a5747905dfa063467523ccaaf94803df2d8240927cfff4dd767b70e59f0be", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Protocol(bool json, bool optimize)
    {
        const string source = """
            class MultiplyConversion
             def initialize(s,n);@s=s;@n=n;end
             def to_str;puts 'str';@s;end
             def to_int;puts 'int';@n;end
             def to_s;raise 'to_s';end
             def to_ary;raise 'to_ary';end
             private :to_str
             private :to_int
            end
            [nil,'|','',false,1,[]].each do |s|
             [nil,0,2,-1,'bad',9223372036854775808].each do |n|
              [[],['a','b']].each do |a|
               begin;r=a*MultiplyConversion.new(s,n);puts r.class;puts r if r.class==String;puts r.length;rescue TypeError,RangeError,ArgumentError=>e;puts e.class,e.message;end
              end
             end
            end
            class MultiplyFailure
             def to_str;puts 'str raise';raise 'str exploded';end
             def to_int;raise 'int unexpected';end
             private :to_str
            end
            class MultiplyIntegerFailure
             def to_str;puts 'str nil';nil;end
             def to_int;puts 'int raise';raise 'int exploded';end
             private :to_str
             private :to_int
            end
            [MultiplyFailure.new,MultiplyIntegerFailure.new].each do |o|
             begin;[]*o;rescue RuntimeError=>e;puts e.message;end
            end
            class Integer
             def to_str;puts 'integer str';'|';end
             private :to_str
            end
            puts ['a','b']*2
            class Integer;def to_str;puts 'integer nil';nil;end;end
            puts (['a']*2)==['a','a']
            class Float
             def to_str;puts 'float str';'|';end
             private :to_str
             def to_int;raise 'float to_int';end
            end
            puts ['a','b']*2.5
            class Float;def to_str;nil;end;end
            puts (['a']*2.5)==['a','a']
            """;
        Check(source, "0cb6533492cc95393c1ee3b3e8d8396651dd811b45cdd98eb31054cd4c6bae12", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Mutation(bool json, bool optimize)
    {
        const string source = """
            class MultiplyMutation
             def initialize(mode,kind,result);@mode=mode;@kind=kind;@result=result;end
             def effect
              if @mode==0;$a << 'tail';end
              if @mode==1;$a.clear;end
              if @mode==2;$a.replace(['new','end']);end
              if @mode==3;$a.shift;end
              if @mode==4;$a[0]='changed' unless $a.empty?;end
             end
             def to_str
              puts 'str';effect
              return @result if @kind==0
              nil
             end
             def to_int
              puts 'int';effect
              raise 'mutation exploded' if @kind==2
              @result
             end
             private :to_str
             private :to_int
            end
            [0,1,2,3,4].each do |mode|
             [[],['a','b']].each do |seed|
              [0,1,2].each do |kind|
               $a=[];seed.each {|v|$a << v};result=2;result='|' if kind==0
               begin
                r=$a*MultiplyMutation.new(mode,kind,result);puts r.class,r.length
                if r.class==String;puts r;else;r.each {|v|puts v};end
               rescue RuntimeError=>e;puts e.message;end
               puts 'after',$a.length;$a.each {|v|puts v}
              end
             end
            end
            class MultiplyClearHuge
             def to_str;$a.clear;nil;end
             def to_int;9223372036854775807;end
             private :to_str
             private :to_int
            end
            $a=['x'];puts ($a*MultiplyClearHuge.new).length
            class MultiplyGrowHuge
             def to_str;$a << 'x';nil;end
             def to_int;9223372036854775807;end
             private :to_str
             private :to_int
            end
            $a=[];begin;$a*MultiplyGrowHuge.new;rescue ArgumentError=>e;puts e.message;end;puts $a.length
            """;
        Check(source, "c0fff22ee369b62c32c3309f073c0b9eee9e734303386a9d6bae5abeebb29fc0", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Errors(bool json, bool optimize)
    {
        const string source = """
            [nil,true,false,:x,{},Object.new,9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |n|
             [[],['x']].each do |a|
              begin;a*n;rescue TypeError,RangeError=>e;puts e.class,e.message;end
             end
            end
            [-1,-1.5,-9223372036854775808,9223372036854775807,1152921504606846976].each do |n|
             [[],['x'],['x','y']].each do |a|
              begin;puts (a*n).length;rescue ArgumentError=>e;puts e.class,e.message;end
             end
            end
            def arg;puts 'arg';2;end
            begin;[].*;rescue ArgumentError=>e;puts e.message;end
            begin;[].*(arg,arg);rescue ArgumentError=>e;puts e.message;end
            begin;[].*(value: 1);rescue TypeError=>e;puts e.message;end
            puts ([1].*(2) {raise 'block'})==[1,1]
            """;
        Check(source, "f2594b4a6f0cf164649c1005c8afd254117e046b14e87c1ea38097f75d0be048", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            a=['a','b'];sep='|'
            class << a
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def [];raise 'index';end
             def push(*v);raise 'push';end
             def <<(v);raise 'append';end
             def +(v);raise 'plus';end
             def dup;raise 'dup';end
             def to_ary;raise 'receiver ary';end
             def join(*v);raise 'receiver join';end
            end
            class << sep
             def to_str;raise 'actual string to_str';end
             def to_int;raise 'actual string to_int';end
            end
            puts (a*2)==['a','b','a','b'],a*sep
            class Array
             def join(*v);raise 'class join';end
            end
            puts a*sep,['a','b']*sep
            nested=['x'];class << nested
             def join(*v);raise 'nested join';end
            end
            puts [nested,nested]*sep
            cyc=[];cyc << cyc
            begin;cyc*sep;rescue ArgumentError=>e;puts e.message;end
            puts (cyc*2).length
            """;
        Check(source, "8d713abe22b5f645b377113fd6402da39fe28869674a7842052e8e8449fea93e", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveOrdinaryLookupAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[1];$b=[2]");
        using var query = runtime.PrepareBytecode("puts ($a*2)==[1,1],($b*2)==[2,2]", useJson: json);
        query.Execute(); Assert.Equal("true\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def *(n);11;end;end");
        query.Execute(); Assert.Equal("false\nfalse\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def *(n);21;end;end;class Array;private :*;end");
        Run("puts $a*2;begin;$b*2;rescue NoMethodError;puts 'private';end");
        Assert.Equal("21\nprivate\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenBorrowedSubclassSpareAndFreshBaseResults(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class MultiplySub < Array;end;$sub=MultiplySub;$base=Array;$element='x';$seed=[$element,nil,false]");
        var type = Reference(globals["$seed"]!).GetType();
        var bufferField = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var slots = borrowed.Cast<object>().ToArray();
        var array = (RubyObject)type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!), borrowed]);
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [array]);
        Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
        frozen.SetValue(array, true);
        var fields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var metadata = fields.Select(f => f.GetValue(array)).ToArray();
        Run("$zero=$a*0;$one=$a*1;$many=$a*3;$other=$a*3;$text=$a*'|';raise 'base' if $text.class!=String || $text!='x||false';raise 'metadata' if $a.marker!=7");
        foreach (var name in new[] { "$zero", "$one", "$many", "$other" })
        {
            var result = Reference(globals[name]!);
            Assert.NotSame(array, result);
            Assert.Same(Reference(globals["$base"]!), type.GetProperty("Class")!.GetValue(result));
            Assert.False((bool)frozen.GetValue(result)!);
            Assert.NotSame(borrowed, bufferField.GetValue(result));
        }
        var repeated = (Array)bufferField.GetValue(Reference(globals["$many"]!))!;
        foreach (var offset in new[] { 0, 3, 6 })
            for (var i = 0; i < 3; i++)
                Assert.Equal(borrowed.GetValue(i), repeated.GetValue(offset + i));
        Run("begin;$one.marker;raise 'copied metadata';rescue NoMethodError;end;$many[0] << '!';raise 'shallow' if $a[0]!='x!' || $many[3]!='x!' || $other[6]!='x!';$zero << 9;$one << 8;$many.clear;$text << '!';raise 'containers' if $a.length!=3 || $other.length!=9");
        Assert.Same(borrowed, bufferField.GetValue(array)); Assert.Equal(slots, borrowed.Cast<object>().ToArray());
        Assert.Equal(metadata, fields.Select(f => f.GetValue(array)).ToArray());
        Assert.True((bool)frozen.GetValue(array)!);
        Run("$a=[];$a.push('a','b','c','d','e','f','g','h');$a.pop(6)");
        var spareArray = Reference(globals["$a"]!);
        var spare = (Array)bufferField.GetValue(spareArray)!;
        var spareSlots = spare.Cast<object>().ToArray(); Assert.True(spare.Length > 2);
        Run("$r=$a*3;raise 'count' if $r!=['a','b','a','b','a','b'];raise 'join count' if $a*'|'!='a|b'");
        Assert.Same(spare, bufferField.GetValue(spareArray)); Assert.Equal(spareSlots, spare.Cast<object>().ToArray());
        Run("$a=[];$a << $a;$r=$a*3;$r << 1;raise 'cycle' if $a.length!=1 || $r[0].length!=1");
        var cycle = Reference(globals["$a"]!); var resultBuffer = (Array)bufferField.GetValue(Reference(globals["$r"]!))!;
        for (var i = 0; i < 3; i++) Assert.Same(cycle, Reference(resultBuffer.GetValue(i)!));
        // Managed bounds reject before allocation; an empty source still accepts LONG_MAX.
        Run($"begin;['x']*{(long)Array.MaxLength + 1};raise 'managed bounds';rescue ArgumentError=>e;raise 'message' if e.message!='argument too big';end;raise 'empty huge' if ([]*9223372036854775807).length!=0");
    }

    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Check(string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var code = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null).PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
