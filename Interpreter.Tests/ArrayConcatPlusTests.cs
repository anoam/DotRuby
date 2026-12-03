using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayConcatPlusTests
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
            [[],[nil],[false],[1,'x',nil,false]].each do |seed|
             a=[];seed.each {|v|a << v};r=a.concat {raise 'block'};report(a);r << 9;report(a)
             a=[];seed.each {|v|a << v};report(a.concat([],[2,3],[],[4]));report(a)
             a=[];seed.each {|v|a << v};report(a+[]);report(a+[2,3]);report(a)
            end
            a=[1,2];a.concat(a);report(a)
            a=[1,2];a.concat(a,a);report(a)
            a=[1,2];a.concat([9],a,a);report(a)
            a=[1,2];report(a+a);report(a)
            s='x';a=[s];b=a+[s];b[0] << '!';puts a[0],b[1];b << 8;puts a.length,b.length
            s='x';a=[];a.concat([s],[s]);a[0] << '!';puts a[1]
            a=[];a << a;b=a+a;puts b[0].length,b[1].length;b << 8;puts a.length,b.length
            """;
        Check(source,"28e4caf0431e79be7f359481efee5e9c2015737e7e8f7cea6f74207fcf005171",json,optimize,2);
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
            class ArrayConversion
             def initialize(result,action);@result=result;@action=action;end
             def to_ary
              puts 'to_ary'
              if @action==1;$a.push(8,9);elsif @action==2;$a.pop(99);elsif @action==3;$source.push(7);elsif @action==4;$a << 6;raise 'conversion exploded';end
              @result
             end
             private :to_ary
             def to_a;raise 'to_a called';end
            end
            [0,1,2,3,4].each do |action|
             $a=[1,2];$source=[3,4];begin;report($a.concat(ArrayConversion.new($source,action)));rescue RuntimeError=>e;puts e.message;end;report($a)
             $a=[1,2];$source=[3,4];begin;report($a+ArrayConversion.new($source,action));rescue RuntimeError=>e;puts e.message;end;report($a)
             $a=[1,2];$source=[3,4];begin;report($a.concat($source,ArrayConversion.new($source,action),$a));rescue RuntimeError=>e;puts e.message;end;report($a)
            end
            $a=[1];$source=$a;$a.concat($a,ArrayConversion.new($a,1),$a);report($a)
            $a=[1];$source=$a;$a.concat(ArrayConversion.new($a,1));report($a)
            $a=[1];$source=[3];begin;$a.concat([9],ArrayConversion.new(nil,1));rescue TypeError=>e;puts e.message;end;report($a)
            """;
        Check(source,"ecdee049482874a597f187b4187d7be67d817e3c3766d0fcd71caeb4ca37412a",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsAndHelpers(bool json, bool optimize)
    {
        const string source = """
            class BadArrayConversion
             def initialize(result);@result=result;end
             def to_ary;puts 'convert';@result;end
             private :to_ary
            end
            [nil,true,false,7,1.5,'x',:x,{},Object.new,BadArrayConversion.new(nil),BadArrayConversion.new(1),BadArrayConversion.new(false),BadArrayConversion.new('x')].each do |v|
             a=[1];begin;a.concat(v);rescue TypeError=>e;puts e.class,e.message;end;puts a.length
             a=[1];begin;a+v;rescue TypeError=>e;puts e.class,e.message;end;puts a.length
            end
            def arg;puts 'arg';[];end
            begin;[].+(arg,arg);rescue ArgumentError=>e;puts e.message;end
            begin;[].+;rescue ArgumentError=>e;puts e.message;end
            begin;[].concat(value: 1);rescue TypeError=>e;puts e.message;end
            a=[1];b=[2];class << a
             def length;raise 'length';end
             def each;raise 'each';end
             def push(*v);raise 'push';end
             def <<(v);raise 'append';end
             def to_ary;raise 'self to_ary';end
            end
            class << b
             def to_ary;raise 'other to_ary';end
             def each;raise 'other each';end
            end
            puts (a+b)==[1,2],a.concat(b)==[1,2]
            puts [].+([]) {raise 'block'} == []
            """;
        Check(source,"aac91f4a0bd518d20cdd358e574d53ea09235a8f49ffc723f6c4e2f75a5e39d5",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenNative(bool json, bool optimize)
    {
        const string source = """
            class FreezeArrayConversion
             def initialize(result,fail);@result=result;@fail=fail;end
             def to_ary;puts 'convert';host_freeze_for_concat_plus;raise 'exploded' if @fail;@result;end
             private :to_ary
            end
            [[],[1,2]].each do |seed|
             [[],[3],nil].each do |result|
              [false,true].each do |fail|
               $a=[];seed.each {|v|$a << v};begin;r=$a.concat(FreezeArrayConversion.new(result,fail));puts 'ok',r.length;rescue FrozenError,TypeError,RuntimeError=>e;puts e.class;end;puts $a.length
               $a=[];seed.each {|v|$a << v};begin;r=$a.concat([],FreezeArrayConversion.new(result,fail));puts 'ok',r.length;rescue FrozenError,TypeError,RuntimeError=>e;puts e.class;end;puts $a.length
               $a=[];seed.each {|v|$a << v};begin;r=$a+FreezeArrayConversion.new(result,fail);puts 'ok',r.length;rescue FrozenError,TypeError,RuntimeError=>e;puts e.class;end;puts $a.length
              end
             end
            end
            """;
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        InstallFreeze(runtime);
        using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();
        Assert.Equal("281609ab56473e9cbdc43c68cca5a56b828e3a914a9c0ce456507902fe0e35d3",Hash(output.ToString()));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveIndependentLookup(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("$a=[1];$b=[2]");
        using var query=runtime.PrepareBytecode("puts ($a+$b)==[1,2],$a.concat($b)==[1,2]",useJson:json);
        query.Execute();Assert.Equal("true\ntrue\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def +(other);11;end;def concat(*other);12;end;end");
        query.Execute();Assert.Equal("false\nfalse\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class << $a;def +(other);21;end;def concat(*other);22;end;end;class Array;private :+;private :concat;end");
        Run("puts $a+$b,$a.concat;begin;$b+$a;rescue NoMethodError;puts 'private plus';end;begin;$b.concat;rescue NoMethodError;puts 'private concat';end");
        Assert.Equal("21\n22\nprivate plus\nprivate concat\n",output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BorrowedSubclassSpareStorageAndFreshBaseResult(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);var globals=Globals(runtime);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("class ConcatSub < Array;end;$sub=ConcatSub;$base=Array;$element='x';$seed=[$element,nil,false]");
        var type=Reference(globals["$seed"]!).GetType();var field=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var borrowed=(Array)field.GetValue(Reference(globals["$seed"]!))!;var slots=borrowed.Cast<object>().ToArray();
        foreach(var call in new[]{"concat","concat([])","concat([9],[8])","concat($a,$a)","+([])","+($a)"})
        {
            var array=(RubyObject)type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),borrowed]);
            globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[array]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;def to_ary;raise 'actual Array converted';end;end;$a.seed");
            var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(array)).ToArray();
            Run($"$r=$a.{call};raise 'metadata' if $a.class!=ConcatSub || $a.marker!=7");
            Assert.Equal(slots,borrowed.Cast<object>().ToArray());Assert.Equal(metadata,fields.Select(f=>f.GetValue(array)).ToArray());
            var result=Reference(globals["$r"]!);
            if(call.StartsWith("+"))
            {
                Assert.Same(borrowed,field.GetValue(array));Assert.NotSame(array,result);Assert.Same(Reference(globals["$base"]!),type.GetProperty("Class")!.GetValue(result));
                Assert.False((bool)type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(result)!);
                Run("begin;$r.marker;raise 'metadata copied';rescue NoMethodError;end;$r[0] << '!';raise 'shallow' if $a[0]!=$element;$r << 8");
            }
            else
            {
                Assert.Same(array,result);
                if(call is "concat" or "concat([])")Assert.Same(borrowed,field.GetValue(array));else Assert.NotSame(borrowed,field.GetValue(array));
            }
        }
        Run("$a=[];$a.push(1,2,3,4,5);$a.pop(3);$r=$a+[8];raise 'spare plus' if $r!=[1,2,8];$a.concat($a,$a);raise 'spare concat' if $a!=[1,2,1,2,1,2]");
        var owned=Reference(globals["$a"]!);var count=(int)type.GetProperty("Count")!.GetValue(owned)!;var buffer=(Array)field.GetValue(owned)!;
        for(var i=count;i<buffer.Length;i++)Assert.True((bool)buffer.GetValue(i)!.GetType().GetProperty("IsUnset")!.GetValue(buffer.GetValue(i))!);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void InitialFrozenConcatAndReadOnlyPlus(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        foreach(var seed in new[]{"[]","[1,2]"})
        {
            Run($"$a={seed};class ForbiddenArrayConversion;def to_ary;raise 'conversion called';end;end");var array=Reference(globals["$a"]!);var type=array.GetType();type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(array,true);
            var field=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;var buffer=(Array)field.GetValue(array)!;var slots=buffer.Cast<object>().ToArray();
            foreach(var args in new[]{"","([])","(nil)","(ForbiddenArrayConversion.new)","([3],ForbiddenArrayConversion.new)"})
            {
                Run($"begin;$a.concat{args};rescue FrozenError;puts 'frozen';end");Assert.Equal("frozen\n",output.ToString());output.GetStringBuilder().Clear();
            }
            Run("$r=$a+[];$r << 9;begin;$a.+;rescue ArgumentError=>e;puts e.message;end;begin;$a.+([],[]);rescue ArgumentError=>e;puts e.message;end;begin;$a+nil;rescue TypeError=>e;puts e.message;end");
            Assert.Equal("wrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\nno implicit conversion of nil into Array\n",output.ToString());output.GetStringBuilder().Clear();
            Assert.Same(buffer,field.GetValue(array));Assert.Equal(slots,buffer.Cast<object>().ToArray());
        }
    }

    [ThreadStatic] private static RubyInterpreter? freezeRuntime;
    private static T FreezeCallback<T>(T receiver,ReadOnlySpan<T> arguments)
    {
        var target=Reference(Globals(freezeRuntime!)["$a"]!);target.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(target,true);return receiver;
    }
    private static void InstallFreeze(RubyInterpreter runtime)
    {
        freezeRuntime=runtime;
        var objectClass=typeof(RubyInterpreter).GetField("objectClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        var define=objectClass.GetType().GetMethod("DefineMethod",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var methodType=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyMethod")!;var nativeType=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!;
        var valueType=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!;
        var callback=Delegate.CreateDelegate(nativeType,typeof(ArrayConcatPlusTests).GetMethod(nameof(FreezeCallback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(valueType));
        define.Invoke(objectClass,["host_freeze_for_concat_plus",Activator.CreateInstance(methodType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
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
