using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayFirstLastTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(r)
             if r==nil;puts 'nil';elsif r.class==Array;puts 'array',r.length;r.each {|v|puts v.class,v};else;puts r.class,r;end
            end
            [[],[nil],[false],[nil,false,'x',7],[1,2,3]].each do |a|
             report(a.first);report(a.last)
             [-9223372036854775808,-9,-1,0,1,2,3,4,9,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |n|
              begin;report(a.first(n));rescue ArgumentError=>e;puts e.class,e.message;end
              begin;report(a.last(n));rescue ArgumentError=>e;puts e.class,e.message;end
             end
            end
        """;
        Check(source, "92abcffd7bf2f2dc71ed4360c02bb6230c283b805c180ba17eb26179cacf262c", json, optimize, 2);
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
             if r.class==Array;puts 'array',r.length;r.each {|v|puts v};else;puts r;end
            end
            class ArrayCount
             def initialize(n,action);@n=n;@action=action;end
             def to_int
              puts 'to_int'
              if @action==1;$a << 4;$a << 5;elsif @action==2;$a.delete(1);$a.delete(2);$a.delete(3);end
              @n
             end
             private :to_int
             def to_i;raise 'to_i called';end
            end
            [[],[1,2,3]].each do |initial|
             [0,1,2].each do |action|
              [-1,0,1,2,4,9223372036854775807].each do |n|
               $a=[];initial.each {|v|$a << v};begin;report($a.first(ArrayCount.new(n,action)));rescue ArgumentError=>e;puts e.message;end;report($a)
               $a=[];initial.each {|v|$a << v};begin;report($a.last(ArrayCount.new(n,action)));rescue ArgumentError=>e;puts e.message;end;report($a)
              end
             end
            end
            class CountRaises
             def to_int;$a << 9;raise 'conversion exploded';end
            end
            $a=[];begin;$a.first(CountRaises.new);rescue RuntimeError=>e;puts e.message;end;report($a)
            $a=[];begin;$a.last(CountRaises.new);rescue RuntimeError=>e;puts e.message;end;report($a)
        """;
        Check(source, "8b193bcb8a2975465895bead15085e7530ac26369c602dbfbdbc09bab6b855e4", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsDispatch(bool json, bool optimize)
    {
        const string source = """
            class BadArrayCount
             def to_int;puts 'bad conversion';1.0;end
             def to_str;raise 'to_str called';end
            end
            class GoodArrayCount
             def to_int;puts 'good conversion';1;end
             private :to_int
            end
            class HugeArrayCount
             def to_int;9223372036854775808;end
            end
            [nil,true,false,'a',:a,[],{},Object.new,BadArrayCount.new,HugeArrayCount.new,9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |arg|
             begin;[].first(arg);rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;[].last(arg);rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            begin;[].first(BadArrayCount.new,GoodArrayCount.new);rescue ArgumentError=>e;puts e.message;end
            begin;[].last(BadArrayCount.new,GoodArrayCount.new);rescue ArgumentError=>e;puts e.message;end
            puts [8].first {raise 'block called'},[9].last {raise 'block called'}
            puts [8].first(GoodArrayCount.new)==[8],[9].last(GoodArrayCount.new)==[9]
            a=[1,2,3]
            class << a
             def length;raise 'length called';end
             def size;raise 'size called';end
             def each;raise 'each called';end
             def [];raise 'bracket called';end
             def slice;raise 'slice called';end
             def to_ary;raise 'to_ary called';end
            end
            puts a.first,a.last,a.first(2)==[1,2],a.last(2)==[2,3]
            class << a;def first(*args);71;end;end
            puts a.first,a.last
            class Array;def first(*args);72;end;end
            puts [9].first,[9].last
            class Array;private :first;end
            begin;[9].first;rescue NoMethodError;puts 'private first';end
            puts [9].last
            class Array;def last(*args);73;end;end
            puts [9].last
            class Array;private :last;end
            begin;[9].last;rescue NoMethodError;puts 'private last';end
        """;
        Check(source, "c4af47b95349cd78f4af693c6f8570efbd5aa3c3275e689c37cfb843423f7c5b", json, optimize, 1);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveIndependentLateLookupAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source,useJson:json);code.Execute(); }
        Run("$a=[8,9];$b=[6,7]");
        using var query=runtime.PrepareBytecode("puts $a.first,$a.last,$b.first(1)==[6],$b.last(1)==[7]",useJson:json);
        using var privateQuery=runtime.PrepareBytecode("begin;$b.first;rescue NoMethodError;puts 'private first';end;begin;$b.last;rescue NoMethodError;puts 'private last';end",useJson:json);
        query.Execute();Assert.Equal("8\n9\ntrue\ntrue\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def first(*args);11;end;def last(*args);12;end;end");
        query.Execute();Assert.Equal("11\n12\nfalse\nfalse\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class << $a;def first(*args);21;end;def last(*args);22;end;end;class Array;private :first;private :last;end");
        privateQuery.Execute();Run("puts $a.first,$a.last");Assert.Equal("private first\nprivate last\n21\n22\n",output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesBorrowedSubclassMetadataAndSpareStorageWithShallowFreshBaseResults(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute(); }
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class EndArray < Array;end;$subclass=EndArray;$base=Array;$element='x';$seed=[$element,nil,false]");
        var type=Reference(globals["$seed"]!).GetType();
        var bufferField=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var borrowed=(Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var array=(RubyObject)type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$subclass"]!),borrowed]);
        globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[array]);
        Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
        var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
        var before=fields.Select(f=>f.GetValue(array)).ToArray();var slots=borrowed.Cast<object>().ToArray();
        Run("$single=$a.first;$first=$a.first(99);$last=$a.last(99);$empty=$a.first(0);$empty2=$a.last(0);raise 'scalar' if $a.last!=false;raise 'base' if $first.class!=Array || $last.class!=Array;begin;$first.marker;raise 'metadata';rescue NoMethodError;end");
        Assert.Same(Reference(globals["$element"]!),Reference(globals["$single"]!));
        foreach(var name in new[]{"$first","$last","$empty","$empty2"})
        {
            var result=Reference(globals[name]!);Assert.NotSame(array,result);
            Assert.Same(Reference(globals["$base"]!),type.GetProperty("Class")!.GetValue(result));Assert.NotSame(borrowed,bufferField.GetValue(result));
        }
        Assert.NotSame(Reference(globals["$first"]!),Reference(globals["$last"]!));
        Assert.NotSame(Reference(globals["$empty"]!),Reference(globals["$empty2"]!));
        Run("$first[0] << '!';raise 'shallow' if $a.first!='x!' || $last.first!='x!';$first << 8;$last.delete(nil);$empty << 9;raise 'containers' if $a.length!=3 || $first.length!=4 || $last.length!=2 || $empty.length!=1");
        Assert.Same(borrowed,bufferField.GetValue(array));Assert.Equal(slots,borrowed.Cast<object>().ToArray());Assert.Equal(before,fields.Select(f=>f.GetValue(array)).ToArray());
        Run("$a=[];$a << $a;$a << $element;$a << nil;$a.delete(nil)");
        var spare=(Array)bufferField.GetValue(Reference(globals["$a"]!))!;var spareSlots=spare.Cast<object>().ToArray();Assert.True(spare.Length>2);
        Run("$single=$a.first;$tail=$a.last;$first=$a.first(9223372036854775807);$last=$a.last(9223372036854775807);raise 'capacity' if $first.length!=2 || $last.length!=2;$empty=$a.first(0);$empty2=$a.last(0)");
        Assert.Same(Reference(globals["$a"]!),Reference(globals["$single"]!));Assert.Same(Reference(globals["$element"]!),Reference(globals["$tail"]!));
        foreach(var name in new[]{"$first","$last"})
        {
            var resultBuffer=(Array)bufferField.GetValue(Reference(globals[name]!))!;
            Assert.Same(Reference(globals["$a"]!),Reference(resultBuffer.GetValue(0)!));Assert.Same(Reference(globals["$element"]!),Reference(resultBuffer.GetValue(1)!));
        }
        Assert.Same(spare,bufferField.GetValue(Reference(globals["$a"]!)));Assert.Equal(spareSlots,spare.Cast<object>().ToArray());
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
