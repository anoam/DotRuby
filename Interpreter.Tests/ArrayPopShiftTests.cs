using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayPopShiftTests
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
            [[],[nil],[false],[nil,false,'x',7],[1,2,3]].each do |seed|
             a=[];seed.each {|v|a << v};report(a.pop);report(a)
             a=[];seed.each {|v|a << v};report(a.shift);report(a)
             [-9223372036854775808,-9,-1,0,1,2,3,4,9,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |n|
              a=[];seed.each {|v|a << v};begin;report(a.pop(n));rescue ArgumentError=>e;puts e.class,e.message;end;report(a)
              a=[];seed.each {|v|a << v};begin;report(a.shift(n));rescue ArgumentError=>e;puts e.class,e.message;end;report(a)
             end
            end
            puts [8].pop {raise 'block called'},[9].shift {raise 'block called'}
            s='x';a=[s,s,s];b=a.pop(2);b[0] << '!';puts a[0],b[1];b << 8;puts a.length,b.length
            a=[];a << a;puts a.pop.length;a=[];a << a;puts a.shift(1)[0].length
            """;
        Check(source, "f121dbf39666839605006a526c3ec63d651e6781a21d7d393ca0d0d268a28d48", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.length;a.each {|v|puts v};end
            class RemovalCount
             def initialize(n,action);@n=n;@action=action;end
             def to_int
              puts 'to_int'
              if @action==1;$a.push(4,5);elsif @action==2;$a.delete(1);$a.delete(2);$a.delete(3);elsif @action==3;$a.push(9);raise 'conversion exploded';end
              @n
             end
             private :to_int
             def to_i;raise 'to_i called';end
            end
            [[],[1,2,3]].each do |initial|
             [0,1,2,3].each do |action|
              [-1,0,1,2,4,9223372036854775807].each do |n|
               $a=[];initial.each {|v|$a << v};begin;report($a.pop(RemovalCount.new(n,action)));rescue ArgumentError,RuntimeError=>e;puts e.message;end;report($a)
               $a=[];initial.each {|v|$a << v};begin;report($a.shift(RemovalCount.new(n,action)));rescue ArgumentError,RuntimeError=>e;puts e.message;end;report($a)
              end
             end
            end
            """;
        Check(source, "0539236cc2e1d8b00efeebbcabd2a4b62daa16687ce1d6b7f87ed563c37acffb", json, optimize, 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsAndHelperBypass(bool json, bool optimize)
    {
        const string source = """
            class BadRemovalCount;def to_int;puts 'bad conversion';1.0;end;end
            class HugeRemovalCount;def to_int;9223372036854775808;end;end
            [nil,true,false,'a',:a,[],{},Object.new,BadRemovalCount.new,HugeRemovalCount.new,9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |arg|
             begin;[].pop(arg);rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;[].shift(arg);rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            def arg(n);puts n;n;end
            begin;[].pop(arg(1),arg(2));rescue ArgumentError=>e;puts e.message;end
            begin;[].shift(arg(3),arg(4));rescue ArgumentError=>e;puts e.message;end
            a=[1,2,3,4]
            class << a
             def length;raise 'length called';end
             def size;raise 'size called';end
             def each;raise 'each called';end
             def [];raise 'bracket called';end
             def slice;raise 'slice called';end
             def first;raise 'first called';end
             def last;raise 'last called';end
             def delete(x);raise 'delete called';end
             def to_ary;raise 'to_ary called';end
            end
            puts a.pop,a.shift,a.pop(1)==[3],a.shift(1)==[2]
            """;
        Check(source, "f0f9aa42bbdcde2d84d2aee38b38701c432c20f7b0980a5ae6c1927b462280bc", json, optimize, 2);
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
        void Run(string source) { using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute(); }
        Run("$a=[8,9];$b=[6,7]");
        using var query=runtime.PrepareBytecode("puts $a.pop,$a.shift,$b.pop(0)==[],$b.shift(0)==[]",useJson:json);
        query.Execute();Assert.Equal("9\n8\ntrue\ntrue\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def pop(*args);11;end;def shift(*args);12;end;end");
        query.Execute();Assert.Equal("11\n12\nfalse\nfalse\n",output.ToString());output.GetStringBuilder().Clear();
        using var privateQuery=runtime.PrepareBytecode("begin;$b.pop;rescue NoMethodError;puts 'private pop';end;begin;$b.shift;rescue NoMethodError;puts 'private shift';end",useJson:json);
        Run("class << $a;def pop(*args);21;end;def shift(*args);22;end;end;class Array;private :pop;private :shift;end");
        privateQuery.Execute();Run("puts $a.pop,$a.shift");Assert.Equal("private pop\nprivate shift\n21\n22\n",output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BorrowedSubclassAndOwnedStoragePreserveIdentityAndClearRemovedSlots(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute(); }
        var globals=Globals(runtime);
        Run("class RemovalSub < Array;end;$sub=RemovalSub;$base=Array;$element='x';$seed=[$element,nil,false]");
        var type=Reference(globals["$seed"]!).GetType();var field=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var borrowed=(Array)field.GetValue(Reference(globals["$seed"]!))!;var slots=borrowed.Cast<object>().ToArray();
        foreach(var method in new[]{"pop","shift"})
        foreach(var count in new[]{"","(0)","(1)","(99)"})
        {
            var array=(RubyObject)type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),borrowed]);
            globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[array]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
            var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(array)).ToArray();
            Run($"$r=$a.{method}{count};raise 'metadata' if $a.class!=RemovalSub || $a.marker!=7");
            Assert.Equal(slots,borrowed.Cast<object>().ToArray());Assert.Equal(metadata,fields.Select(f=>f.GetValue(array)).ToArray());
            if(count=="(0)") Assert.Same(borrowed,field.GetValue(array));else Assert.NotSame(borrowed,field.GetValue(array));
            if(count.Length==0 && method=="shift") Assert.Same(Reference(globals["$element"]!),Reference(globals["$r"]!));
            if(count.Length!=0)
            {
                var result=Reference(globals["$r"]!);Assert.NotSame(array,result);Assert.Same(Reference(globals["$base"]!),type.GetProperty("Class")!.GetValue(result));
                Assert.False((bool)type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(result)!);
                Run("begin;$r.marker;raise 'metadata copied';rescue NoMethodError;end;$r << 8");
            }
            AssertClear(array,field);
        }
        Run("$a=[];$a.push($a,$element,nil,false,9);$r=$a.pop(2);raise 'logical' if $r!=[false,9] || $a.length!=3;$r=$a.shift(2);$r[1] << '!';raise 'refs' if $r[0].length!=1 || $element!='x!';$r.push(8);$a.pop;$empty=$a.shift(0);$empty2=$a.pop(0)");
        var owned=Reference(globals["$a"]!);AssertClear(owned,field);Assert.NotSame(Reference(globals["$empty"]!),Reference(globals["$empty2"]!));
        var before=field.GetValue(owned);Run("raise 'empty' if $a.pop!=nil || $a.shift!=nil");Assert.Same(before,field.GetValue(owned));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenOrderingAndCallbackEffects(bool json, bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
        void Run(string source) {using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("$a=[];class FreezeRemovalCount;def to_int;puts 'convert';$callback;end;private :to_int;end");
        var arrayType=Reference(globals["$a"]!).GetType();var frozen=arrayType.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!;
        foreach(var method in new[]{"pop","shift"})
        foreach(var seed in new[]{"[]","[1,2]"})
        {
            Run($"$a={seed}");var array=Reference(globals["$a"]!);frozen.SetValue(array,true);var field=arrayType.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var buffer=(Array)field.GetValue(array)!;var slots=buffer.Cast<object>().ToArray();
            foreach(var args in new[]{"","(0)","(-1)","(FreezeRemovalCount.new)","(1,2)"})
            {
                Run($"begin;$a.{method}{args};rescue FrozenError;puts 'frozen';end");Assert.Equal("frozen\n",output.ToString());output.GetStringBuilder().Clear();Assert.Same(buffer,field.GetValue(array));Assert.Equal(slots,buffer.Cast<object>().ToArray());
            }
        }
        // A host method freezes during the private to_int callback.
        var objectClass=typeof(RubyInterpreter).GetField("objectClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        var define=objectClass.GetType().GetMethod("DefineMethod",BindingFlags.Instance|BindingFlags.NonPublic)!;
        // Use the existing Ruby each block to reach an injected enumerable callback.
        // Reflection avoids exposing freeze as a public runtime capability.
        var methodType=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyMethod")!;
        var nativeType=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!;
        var callback=Delegate.CreateDelegate(nativeType,typeof(ArrayPopShiftTests).GetMethod(nameof(FreezeCallback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(globals["$a"]!.GetType()));
        freezeTarget=null;define.Invoke(objectClass,["host_freeze_for_pop_shift",Activator.CreateInstance(methodType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
        Run("class FreezeRemovalCount;def to_int;puts 'convert';$a.push(9) if $grow;host_freeze_for_pop_shift;$callback;end;end");
        foreach(var method in new[]{"pop","shift"})
        foreach(var seed in new[]{"[]","[1,2]"})
        foreach(var count in new[]{"-1","0","1","1.0","nil"})
        {
            Run($"$a={seed};$grow=false;$callback={count}");freezeTarget=Reference(globals["$a"]!);
            Run($"begin;$r=$a.{method}(FreezeRemovalCount.new);puts 'ok',$r.length;rescue FrozenError,ArgumentError,TypeError=>e;puts e.class;end;puts $a.length");
            var len=seed=="[]"?0:2;var kind=count=="-1"?"ArgumentError":count is "1.0" or "nil"?"TypeError":method=="shift"&&(count=="0"||len==0)?$"ok\n0":"FrozenError";
            Assert.Equal($"convert\n{kind}\n{len}\n",output.ToString());output.GetStringBuilder().Clear();
        }
        freezeTarget=null;
    }

    [ThreadStatic] private static object? freezeTarget;
    private static T FreezeCallback<T>(T receiver, ReadOnlySpan<T> arguments)
    {
        freezeTarget!.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(freezeTarget,true);
        return receiver;
    }
    private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static void AssertClear(object array,FieldInfo field)
    {
        var count=(int)array.GetType().GetProperty("Count")!.GetValue(array)!;var buffer=(Array)field.GetValue(array)!;
        for(var i=count;i<buffer.Length;i++)Assert.True((bool)buffer.GetValue(i)!.GetType().GetProperty("IsUnset")!.GetValue(buffer.GetValue(i))!);
    }
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Check(string source,string expected,bool json,bool optimize,int repeat)
    {
        using var output=new StringWriter {NewLine="\n"};using var code=new RubyInterpreter(output,optimize?new IdentityOptimizer():null).PrepareBytecode(source,useJson:json);
        for(var i=0;i<repeat;i++){output.GetStringBuilder().Clear();code.Execute();Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());}
    }
    private sealed class IdentityOptimizer:IPlanOptimizer {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
