using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayReverseTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.length;a.each {|v|puts v.class,v};end
            [[],[nil],[false],[1],[1,2],[1,'x',nil,false],[1,2,3,4,5]].each do |seed|
             a=[];seed.each {|v|a << v};r=a.reverse {raise 'block'};report(r);report(a);r << 9;puts a.length,r.length
             a=[];seed.each {|v|a << v};r=a.reverse! {raise 'block'};report(r);r << 9;report(a);a.reverse!;report(a)
            end
            s='x';a=[s,7,s];b=a.reverse;b[0] << '!';puts a[0],a[2],b[2];b[1]=8;puts a[1],b[1]
            a=[1];a << a;b=a.reverse;puts b[0].length,b[1];b << 8;puts a.length,b.length;a.reverse!;puts a[0].length,a[1]
            a=[];a.push(1,2,3,4,5,6,7);a.pop(4);report(a.reverse);report(a.reverse!);report(a)
            """;
        Check(source,"06a2644c08e848479ca3fbb45c3b25683628d7795a0e2a7e091e9e776a58e824",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsAndHelpers(bool json,bool optimize)
    {
        const string source = """
            def argument;puts 'argument';Object.new;end
            [[],[1],[1,2]].each do |a|
             begin;a.reverse(argument);rescue ArgumentError=>e;puts e.class,e.message;end
             begin;a.reverse!(argument,argument);rescue ArgumentError=>e;puts e.class,e.message;end
             puts a.length
            end
            a=[1,2,3]
            class << a
             def length;raise 'length';end
             def size;raise 'size';end
             def each;raise 'each';end
             def [];raise 'reader';end
             def []=(*args);raise 'writer';end
             def to_ary;raise 'to_ary';end
             def dup;raise 'dup';end
             def replace(*args);raise 'replace';end
            end
            puts a.reverse==[3,2,1],a.reverse! ==[3,2,1]
            class ReverseElement
             def ==(other);raise 'element equality';end
             def to_ary;raise 'element to_ary';end
            end
            a=[ReverseElement.new,ReverseElement.new];a.reverse;a.reverse!;puts 'elements untouched'
            class Array;def reverse!;raise 'opposite bang';end;end
            puts [1,2].reverse==[2,1]
            """;
        Check(source,"96219014bb1e30ebe3355b7c24c2e82e96ede29667be3cc518fb017083d80009",json,optimize,1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsUseCurrentIndependentLookup(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("$a=[1,2];$b=[8,9]");
        using var query=runtime.PrepareBytecode("puts $a.reverse==[2,1],$a.reverse! ==[2,1]",useJson:json);
        query.Execute();Assert.Equal("true\ntrue\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def reverse;11;end;end");
        query.Execute();Assert.Equal("false\nfalse\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def reverse!;12;end;end");
        query.Execute();Assert.Equal("false\nfalse\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class << $a;def reverse;21;end;def reverse!;22;end;end;class Array;private :reverse;private :reverse!;end");
        Run("puts $a.reverse,$a.reverse!;begin;$b.reverse;rescue NoMethodError;puts 'private reverse';end;begin;$b.reverse!;rescue NoMethodError;puts 'private bang';end");
        Assert.Equal("21\n22\nprivate reverse\nprivate bang\n",output.ToString());
        output.GetStringBuilder().Clear();
        Run("class ReverseCaller < Array;def call_private;puts reverse,reverse!;end;end");
        // Nominal Array subclass allocation is covered through the host below.
        using var privateQuery=runtime.PrepareBytecode("begin;$b.reverse;rescue NoMethodError;puts 'private reverse';end;begin;$b.reverse!;rescue NoMethodError;puts 'private bang';end",useJson:json);
        privateQuery.Execute();Assert.Equal("private reverse\nprivate bang\n",output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedSubclassMetadataFrozenAndCycles(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("class ReverseSub < Array;end;$sub=ReverseSub;$base=Array;$element='x';$seed=[$element,nil,false]");
        var valueType=globals["$seed"]!.GetType();var type=Reference(globals["$seed"]!).GetType();
        var field=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var frozen=type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var borrowed=(Array)field.GetValue(Reference(globals["$seed"]!))!;var slots=borrowed.Cast<object>().ToArray();
        var constructor=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single();
        var implicitValue=valueType.GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
        foreach(var isFrozen in new[]{false,true})
        {
            var array=(RubyObject)constructor.Invoke([Reference(globals["$sub"]!),borrowed]);globals["$a"]=implicitValue.Invoke(null,[array]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
            var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(array)).ToArray();
            frozen.SetValue(array,isFrozen);
            Run("$r=$a.reverse;$r[2] << '!';raise 'shallow' if $a[0]!=$element;$r << 8;raise 'subclass' if $a.class!=ReverseSub || $a.marker!=7;begin;$r.marker;raise 'metadata copied';rescue NoMethodError;end");
            var result=Reference(globals["$r"]!);Assert.NotSame(array,result);Assert.Same(Reference(globals["$base"]!),type.GetProperty("Class")!.GetValue(result));Assert.False((bool)frozen.GetValue(result)!);
            Assert.Same(borrowed,field.GetValue(array));Assert.Equal(slots,borrowed.Cast<object>().ToArray());Assert.Equal(metadata,fields.Select(f=>f.GetValue(array)).ToArray());
            if(isFrozen)Run("begin;$a.reverse!;rescue FrozenError;puts 'frozen';end");
            else
            {
                Run("$r=$a.reverse!;raise 'subclass' if $a.class!=ReverseSub || $a.marker!=7");Assert.Same(array,Reference(globals["$r"]!));Assert.NotSame(borrowed,field.GetValue(array));
            }
            Assert.Equal(slots,borrowed.Cast<object>().ToArray());Assert.Equal(metadata,fields.Select(f=>f.GetValue(array)).ToArray());
        }
        Run("$a=[1];$a << $a;$r=$a.reverse");
        var cycle=Reference(globals["$a"]!);var reversed=Reference(globals["$r"]!);var reverseBuffer=(Array)field.GetValue(reversed)!;
        Assert.Same(cycle,Reference(reverseBuffer.GetValue(0)!));
        Run("$r=$a.reverse!");Assert.Same(cycle,Reference(globals["$r"]!));Assert.Same(cycle,Reference(((Array)field.GetValue(cycle)!).GetValue(0)!));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void NoOpSpareBoundsAndFrozenOrdering(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        foreach(var seed in new[]{"[]","[1]","[1,2]"})
        {
            Run($"$a={seed}");var array=Reference(globals["$a"]!);var type=array.GetType();var field=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var buffer=(Array)field.GetValue(array)!;
            Run("$r=$a.reverse!");Assert.Same(array,Reference(globals["$r"]!));if(seed!="[1,2]")Assert.Same(buffer,field.GetValue(array));
            type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(array,true);
            var frozenBuffer=(Array)field.GetValue(array)!;var slots=frozenBuffer.Cast<object>().ToArray();
            output.GetStringBuilder().Clear();
            Run("begin;$a.reverse!(9);rescue ArgumentError=>e;puts e.message;end;begin;$a.reverse!;rescue FrozenError=>e;puts e.class,e.message;end;begin;$a.reverse(9);rescue ArgumentError=>e;puts e.message;end;$r=$a.reverse;$r << 7");
            var description=seed=="[1,2]"?"[2, 1]":seed;
            Assert.Equal($"wrong number of arguments (given 1, expected 0)\nFrozenError\ncan't modify frozen Array: {description}\nwrong number of arguments (given 1, expected 0)\n",output.ToString());
            Assert.Same(frozenBuffer,field.GetValue(array));Assert.Equal(slots,frozenBuffer.Cast<object>().ToArray());
        }
        Run("$a=[];$a.push(1,2,3,4,5,6,7);$a.pop(4)");
        var owned=Reference(globals["$a"]!);var ownedField=owned.GetType().GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var ownedBuffer=(Array)ownedField.GetValue(owned)!;
        var spare=ownedBuffer.Cast<object>().Skip(3).ToArray();Run("$r=$a.reverse;raise 'spare read' if $r!=[3,2,1];$a.reverse!;raise 'spare bang' if $a!=[3,2,1]");
        Assert.Same(ownedBuffer,ownedField.GetValue(owned));Assert.Equal(spare,ownedBuffer.Cast<object>().Skip(3).ToArray());
        foreach(var seed in new[]{"[]","[1]"})
        {
            Run($"$a={seed};$r=$a.reverse;$r << 7");Assert.NotSame(Reference(globals["$a"]!),Reference(globals["$r"]!));
        }
    }

    private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static void Check(string source,string expected,bool json,bool optimize,int repeat)
    {
        using var output=new StringWriter {NewLine="\n"};using var code=new RubyInterpreter(output,optimize?new IdentityOptimizer():null).PrepareBytecode(source,useJson:json);
        for(var i=0;i<repeat;i++){output.GetStringBuilder().Clear();code.Execute();Assert.Equal(expected,Hash(output.ToString()));}
    }
    private sealed class IdentityOptimizer:IPlanOptimizer {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
