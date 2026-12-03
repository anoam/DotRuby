using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArraySliceTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveLateLookupAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[8];$b=[9]");
        using var query = runtime.PrepareBytecode("puts $a[0],$a.slice(0),$b[0],$b.slice(0)", useJson: json);
        using var privateQuery = runtime.PrepareBytecode("begin;$b[0];rescue NoMethodError;puts 'private bracket';end;begin;$b.slice(0);rescue NoMethodError;puts 'private slice';end", useJson: json);
        query.Execute();Assert.Equal("8\n8\n9\n9\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def [](n);11;end;def slice(n);12;end;end");
        query.Execute();Assert.Equal("11\n12\n11\n12\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class << $a;def [](n);21;end;def slice(n);22;end;end;class Array;private :[];private :slice;end");
        privateQuery.Execute();Run("puts $a[0],$a.slice(0)");
        Assert.Equal("private bracket\nprivate slice\n21\n22\n",output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesStorageAndIdentityAndReturnsMutableBaseArrays(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class SliceArray < Array;end;$subclass=SliceArray;$base=Array;$element='x';$seed=[$element,nil,false]");
        var arrayType = Reference(globals["$seed"]!).GetType();
        var bufferField = arrayType.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var array = (RubyObject)arrayType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single().Invoke([Reference(globals["$subclass"]!),borrowed]);
        var wrap = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        globals["$a"] = wrap.Invoke(null,[array]);
        Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
        var fields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var before = fields.Select(f=>f.GetValue(array)).ToArray();
        var original = borrowed.Cast<object>().ToArray();
        Run("$single=$a[0];$slice=$a[0,99];$range=$a[0..99];$empty=$a[3,0];$empty2=$a[3..9];raise 'bounds' if $a[3]!=nil || $a[4,0]!=nil;raise 'class' if $slice.class!=Array || $range.class!=Array;begin;$slice.marker;raise 'copied metadata';rescue NoMethodError;end");
        Assert.Same(Reference(globals["$element"]!),Reference(globals["$single"]!));
        foreach (var name in new[]{"$slice","$range","$empty","$empty2"})
        {
            var result = Reference(globals[name]!);
            Assert.NotSame(array,result);
            Assert.Same(Reference(globals["$base"]!),arrayType.GetProperty("Class")!.GetValue(result));
            Assert.NotSame(borrowed,bufferField.GetValue(result));
        }
        Assert.NotSame(Reference(globals["$empty"]!),Reference(globals["$empty2"]!));
        Run("$slice[0] << '!';raise 'shallow' if $a[0]!='x!' || $range[0]!='x!';$slice << 8;$range.delete(nil);$empty << 9;raise 'independent' if $a.length!=3 || $slice.length!=4 || $range.length!=2 || $empty.length!=1");
        Assert.Same(borrowed,bufferField.GetValue(array));Assert.Equal(original,borrowed.Cast<object>().ToArray());
        Assert.Equal(before,fields.Select(f=>f.GetValue(array)).ToArray());
        Run("$a=[];$a << $a;$a << $element;$a << nil;$a.delete(nil)");
        var spare = (Array)bufferField.GetValue(Reference(globals["$a"]!))!;
        var occupiedAndSpare = spare.Cast<object>().ToArray();
        Assert.True(spare.Length>2);
        Run("$single=$a[0];$slice=$a[0,99];$range=$a[0..99];raise 'logical capacity' if $slice.length!=2 || $range.length!=2 || $a[2]!=nil || $a[3,0]!=nil;$empty=$a[2..9];raise 'empty' if $empty.length!=0");
        Assert.Same(Reference(globals["$a"]!),Reference(globals["$single"]!));
        var resultBuffer = (Array)bufferField.GetValue(Reference(globals["$slice"]!))!;
        Assert.Same(Reference(globals["$a"]!),Reference(resultBuffer.GetValue(0)!));
        Assert.Same(Reference(globals["$element"]!),Reference(resultBuffer.GetValue(1)!));
        Assert.Equal(occupiedAndSpare,spare.Cast<object>().ToArray());
        Assert.Same(spare,bufferField.GetValue(Reference(globals["$a"]!)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExistingMixedFloatRangeUsesNum2LongWithoutRubyRangeHelpers(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source,useJson:json);code.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("$seed=(0..2);$begin=1.9;$end=2;$a=[1,2,3];class Range;def begin;raise 'begin called';end;def end;raise 'end called';end;def exclude_end?;raise 'exclude called';end;end");
        var rangeType=Reference(globals["$seed"]!).GetType();
        var range=rangeType.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([
            rangeType.GetProperty("Class")!.GetValue(Reference(globals["$seed"]!)),globals["$begin"],globals["$end"],false]);
        globals["$range"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[range]);
        Run("raise 'mixed range' if $a[$range]!=[2,3] || $a.slice($range)!=[2,3]");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(r)
             if r==nil;puts 'nil';elsif r.class==Array;puts 'array',r.length;r.each {|v| puts v.class,v};else;puts r.class,r;end
            end
            [[],[nil,false,'x',7],[1,2,3]].each do |a|
             [-9223372036854775808,-8,-4,-3,-2,-1,0,1,2,3,4,8,9223372036854775807,1.9,-1.9].each do |pos|
              report(a[pos]);report(a.slice(pos))
              [-1,0,1,3,9,9223372036854775807].each {|len|report(a[pos,len]);report(a.slice(pos,len))}
             end
             [(0..1),(0...1),(-2..-1),(-8..-1),(3..3),(4..8),(3..1),(..1),(...1),(1..),(1...),(nil..nil),(nil...nil),(..-10),(..-9223372036854775808),(0..9223372036854775807),(..9223372036854775807),(0...9223372036854775807),(9223372036854775807..),(-9223372036854775808..),(..1.9),(1.9..)].each {|r|report(a[r]);report(a.slice(r))}
            end
            """;
        Check(source, "991c3d8a5fc4fef2f9ef27beb7af0c5e1eec43c33b479f62b65b5dcf134ef6b0", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            def report(r)
             if r==nil;puts 'nil';elsif r.class==Array;puts 'array',r.length;r.each {|v|puts v};else;puts r;end
            end
            class ArrayIndex
             def initialize(n,action,tag);@n=n;@action=action;@tag=tag;end
             def to_int
              puts @tag
              if @action==1;$a << 4;$a << 5;elsif @action==2;$a.delete(1);$a.delete(2);$a.delete(3);end
              @n
             end
             private :to_int
             def <=>(other);0;end
            end
            [[],[1,2,3]].each do |initial|
             [0,1,2].each do |action|
              [-5,-3,-1,0,1,3,4].each do |pos|
               $a=[];initial.each {|v|$a << v};report($a[ArrayIndex.new(pos,action,'single')]);report($a)
               $a=[];initial.each {|v|$a << v};report($a[ArrayIndex.new(pos,action,'start'),ArrayIndex.new(4,1,'length')]);report($a)
               $a=[];initial.each {|v|$a << v};report($a[(ArrayIndex.new(pos,action,'begin')..ArrayIndex.new(-1,1,'end'))]);report($a)
               $a=[];initial.each {|v|$a << v};report($a[(ArrayIndex.new(pos,action,'endless')...)]);report($a)
               $a=[];initial.each {|v|$a << v};report($a[(..ArrayIndex.new(pos,action,'beginless'))]);report($a)
              end
             end
            end
            """;
        Check(source, "afd4876e0c8362bac35b5ce903b566bc39d355daaec40e8bda4ff37e1bea5136", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsDispatch(bool json, bool optimize)
    {
        const string source = """
            class ArrayBad
             def to_int;puts 'bad conversion';1.0;end
             def to_str;raise 'to_str called';end
            end
            class ArrayGood
             def to_int;puts 'good conversion';0;end
             private :to_int
            end
            class ArrayHuge
             def to_int;9223372036854775808;end
            end
            [nil,true,false,'a',:a,[],{},Object.new,ArrayBad.new,ArrayHuge.new,9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |arg|
             begin;[1].slice(arg);rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;[1].slice(arg,ArrayGood.new);rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;[1].slice(ArrayGood.new,arg);rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [(..'z'),('a'..'z'),(..9223372036854775808),(9223372036854775808..)].each do |r|
             begin;[1][r];rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            begin;[].slice;rescue ArgumentError=>e;puts e.message;end
            begin;[][ArrayBad.new,ArrayGood.new,3];rescue ArgumentError=>e;puts e.message;end
            puts [8][ArrayGood.new] {raise 'block called'}
            a=[9]
            class << a
             def length;raise 'length called';end
             def size;raise 'size called';end
             def each;raise 'each called';end
             def to_ary;raise 'to_ary called';end
             def last;raise 'last called';end
            end
            puts a[0],a.slice(0,1)==[9],a[0..2]==[9]
            class << a;def slice(*args);71;end;end
            puts a.slice(0),a[0]
            class Array;def slice(*args);72;end;end
            puts [9].slice(0),[9][0]
            class Array;private :slice;end
            begin;[9].slice(0);rescue NoMethodError;puts 'private slice';end
            puts [9][0]
            class Array;def [](*args);73;end;end
            puts [9][0]
            class Array;private :[];end
            begin;[9][0];rescue NoMethodError;puts 'private bracket';end
            """;
        Check(source, "15079103cee9557b8d6fc327643aea2e2955a23b7f85286ce0b4c2e9748fe299", json, optimize, 1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DuckRangeUsesSequentialPrivateMethodsBeforeEndpointConversion(bool json, bool optimize)
    {
        const string source = """
            class DuckIndex
             def initialize(n,tag);@n=n;@tag=tag;end
             def to_int;puts @tag;@n;end
             private :to_int
            end
            class DuckRange
             def begin;puts 'begin';$a << 4;DuckIndex.new(-1,'begin int');end
             def end;puts 'end';$a.delete(1);DuckIndex.new(-1,'end int');end
             def exclude_end?;puts 'exclude';$a << 5;false;end
             private :begin;private :end;private :exclude_end?
             def to_int;raise 'numeric fallback';end
            end
            class DuckPartial
             def begin;puts 'partial begin';$a << 4;nil;end
             def to_int;puts 'partial int';-1;end
             private :begin;private :to_int
            end
            class DuckPartialEnd < DuckPartial
             def end;puts 'partial end';$a << 5;nil;end
             private :end
            end
            class DuckAll < DuckRange
             def begin;puts 'all begin';nil;end
             def end;puts 'all end';nil;end
             def exclude_end?;puts 'all exclude';0;end
            end
            class DuckFalse < DuckRange
             def begin;puts 'false begin';0;end
             def end;puts 'false end';1;end
             def exclude_end?;puts 'false exclude';false;end
            end
            class DuckTrue < DuckFalse
             def exclude_end?;puts 'true exclude';0;end
            end
            [DuckRange.new,DuckPartial.new,DuckPartialEnd.new,DuckAll.new,DuckFalse.new,DuckTrue.new].each do |selector|
             $a=[1,2,3];r=$a[selector];if r.class==Array;puts 'array',r.length;r.each {|v|puts v};else;puts r;end
             puts 'live',$a.length;$a.each {|v|puts v}
            end
            class Integer
             def begin;puts 'integer begin';nil;end
             def end;puts 'integer end';nil;end
             def exclude_end?;puts 'integer exclude';false;end
            end
            puts [7][0]
            r=[7][9223372036854775807];puts r.class,r.length,r[0]
            r=[7][9223372036854775808];puts r.class,r.length,r[0]
            """;
        Check(source,"418bf686cf2bacb3ee2c5ecca9c48a8b34497474eed9d7121fc19af339b8bc5a",json,optimize,1);
    }

    private static void Check(string source, string expectedHash, bool json, bool optimize, int repeat)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null).PrepareBytecode(source, useJson: json);
        for (var i = 0; i < repeat; i++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expectedHash, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
        }
    }
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
