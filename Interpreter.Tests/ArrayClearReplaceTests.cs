using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayClearReplaceTests
{
    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void Matrix(bool json,bool optimize)
    {
        const string source = """
            def report(a);puts a.length;a.each {|v|puts v.class,v};end
            [[],[nil],[false],[1],[1,'x',nil,false],[1,2,3,4,5,6,7,8]].each do |seed|
             a=[];seed.each {|v|a << v};r=a.clear {raise 'block'};report(a);r << 9;report(a);a.clear;report(a)
             [[],[nil],[false],[7,8,9],[1,2,3,4,5,6,7,8,9]].each do |other|
              a=[];seed.each {|v|a << v};r=a.replace(other) {raise 'block'};report(a);r << 99;report(a);report(other)
             end
             a=[];seed.each {|v|a << v};r=a.replace(a);r << 9;report(a)
            end
            s='x';a=[1];b=[s,s];a.replace(b);a[0] << '!';puts b[1];a[1]=7;puts b[1];b << 8;puts a.length,b.length
            a=[1];a << a;b=[];b.replace(a);puts b[1].length;b << 8;puts a.length,b.length;a.clear;puts b[1].length
            a=[];a.push(1,2,3,4,5,6,7,8);a.pop(5);b=[];b.replace(a);report(b);a.replace([9]);report(a);a.clear;report(a)
            """;
        Check(source,"7aa8d5d0ddd218d5b0dce0a022b8fa82ce45e14ceb13206a32ee55a8bf08854d",json,optimize,2);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void ConversionAndErrors(bool json,bool optimize)
    {
        const string source = """
            class ReplaceConversion
             def initialize(result,fail);@result=result;@fail=fail;end
             def to_ary;puts 'convert';$a.push(7);raise 'exploded' if @fail;@result;end
             private :to_ary
             def to_a;raise 'to_a';end
            end
            [[],[1,2]].each do |seed|
             [nil,false,1,'x',Object.new,[],[8,9]].each do |result|
              $a=[];seed.each {|v|$a << v};begin;r=$a.replace(ReplaceConversion.new(result,false));puts 'ok',r.length;rescue TypeError=>e;puts e.class,e.message;end;puts $a.length
             end
             $a=[];seed.each {|v|$a << v};$a.replace(ReplaceConversion.new($a,false));puts $a.length
             $a=[];seed.each {|v|$a << v};begin;$a.replace(ReplaceConversion.new([],true));rescue RuntimeError=>e;puts e.class,e.message;end;puts $a.length
            end
            [nil,true,false,1,'x',Object.new].each do |arg|
             a=[1];begin;a.replace(arg);rescue TypeError=>e;puts e.class,e.message;end;puts a.length
            end
            def argument;puts 'argument';Object.new;end
            a=[1];begin;a.clear(argument);rescue ArgumentError=>e;puts e.message;end
            begin;a.replace;rescue ArgumentError=>e;puts e.message;end
            begin;a.replace(argument,argument);rescue ArgumentError=>e;puts e.message;end;puts a.length
            """;
        Check(source,"d1e94e4693ac74886aa0541bcf0b7eb236c2c9147c45a2328a694a61661980c6",json,optimize,1);
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void HelpersAndOrdinaryDispatch(bool json,bool optimize)
    {
        const string source = """
            a=[1,2];b=[8,9]
            class << a
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def [];raise 'reader';end
             def []=(*args);raise 'writer';end
             def to_ary;raise 'to_ary';end
             def dup;raise 'dup';end
             def concat(*args);raise 'concat';end
            end
            class << b
             def to_ary;raise 'source conversion';end
             def each;raise 'source each';end
             def length;raise 'source length';end
             def [];raise 'source reader';end
            end
            puts a.replace(b)==[8,9];puts a.replace(a)==[8,9];puts a.clear==[]
            class Array;def clear;11;end;end
            c=[1];puts c.replace([2])==[2],c.clear
            class Array;def replace(*args);12;end;end
            puts c.clear,c.replace([])
            """;
        Check(source,"396a456ceeaebc22a229af1acad4d938ba0eab448a05a086075c44694e16c34c",json,optimize,1);
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string s){using var code=runtime.PrepareBytecode(s,useJson:json);code.Execute();}
        Run("$a=[1];$b=[2]");using var query=runtime.PrepareBytecode("puts $a.clear==[],$a.replace($b)==[2]",useJson:json);
        query.Execute();Assert.Equal("true\ntrue\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def clear;11;end;end");query.Execute();Assert.Equal("false\ntrue\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def replace(x);12;end;end");query.Execute();Assert.Equal("false\nfalse\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class << $a;def clear;21;end;def replace(x);22;end;end;class Array;private :clear;private :replace;end;puts $a.clear,$a.replace([]);begin;$b.clear;rescue NoMethodError;puts 'private clear';end;begin;$b.replace([]);rescue NoMethodError;puts 'private replace';end");
        Assert.Equal("21\n22\nprivate clear\nprivate replace\n",output.ToString());
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void CallbackFreezeHasNoSecondGate(bool json,bool optimize)
    {
        const string source = """
            class FreezeReplaceConversion
             def initialize(result,fail);@result=result;@fail=fail;end
             def to_ary;puts 'convert';$a.push(7);host_freeze_for_replace;raise 'exploded' if @fail;@result;end
             private :to_ary
            end
            [[],[1,2],[1,2,3,4,5,6,7,8]].each do |seed|
             [[],[9],[9,8,7,6,5,4,3,2,1],nil,false,1].each do |result|
              [false,true].each do |fail|
               $a=[];seed.each {|v|$a << v};begin;r=$a.replace(FreezeReplaceConversion.new(result,fail));puts 'ok',r.length;rescue FrozenError,TypeError,RuntimeError=>e;puts e.class;end;puts $a.length
               begin;$a.clear;rescue FrozenError;puts 'still frozen';end
              end
             end
             $a=[];seed.each {|v|$a << v};r=$a.replace(FreezeReplaceConversion.new($a,false));puts 'self',r.length
            end
            """;
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);InstallFreeze(runtime);
        using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();Assert.Equal("0e86601cb066a6059c600e750f40aea4d604264b0dea0b1fa558b7f8363f7192",Hash(output.ToString()));
    }

    [Theory]
    [InlineData(false,false)]
    [InlineData(false,true)]
    [InlineData(true,false)]
    [InlineData(true,true)]
    public void StorageMetadataFrozenAndSelf(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
        void Run(string s){using var code=runtime.PrepareBytecode(s,useJson:json);code.Execute();}
        Run("class ReplaceSub < Array;end;$sub=ReplaceSub;$seed=['x',nil,false];$other=['z',8]");
        var type=Reference(globals["$seed"]!).GetType();var field=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var frozen=type.GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!;var borrowed=(Array)field.GetValue(Reference(globals["$seed"]!))!;var slots=borrowed.Cast<object>().ToArray();
        var constructor=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single();var implicitValue=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
        foreach(var call in new[]{"clear","replace([])","replace($other)","replace($a)"})
        {
            var a=(RubyObject)constructor.Invoke([Reference(globals["$sub"]!),borrowed]);globals["$a"]=implicitValue.Invoke(null,[a]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(a)).ToArray();
            Run($"$r=$a.{call};raise 'metadata' if $a.class!=ReplaceSub || $a.marker!=7");Assert.Same(a,Reference(globals["$r"]!));Assert.Equal(metadata,fields.Select(f=>f.GetValue(a)).ToArray());Assert.Equal(slots,borrowed.Cast<object>().ToArray());
            if(call=="replace($a)")Assert.Same(borrowed,field.GetValue(a));
            Run("$a << 9");Assert.Equal(slots,borrowed.Cast<object>().ToArray());
        }
        foreach(var call in new[]{"clear","replace([])","replace([9])"})
        {
            Run("$a=[];$a.push(1,2,3,4,5,6,7,8);$a.pop(5)");var a=Reference(globals["$a"]!);var old=(Array)field.GetValue(a)!;
            Run($"$r=$a.{call}");Assert.Same(a,Reference(globals["$r"]!));var count=(int)type.GetProperty("Count")!.GetValue(a)!;var buffer=(Array)field.GetValue(a)!;
            for(var i=count;i<buffer.Length;i++)Assert.True((bool)buffer.GetValue(i)!.GetType().GetProperty("IsUnset")!.GetValue(buffer.GetValue(i))!);
            // Detached old managed storage must not retain removed references.
            if(!ReferenceEquals(old,buffer))for(var i=0;i<3;i++)Assert.True((bool)old.GetValue(i)!.GetType().GetProperty("IsUnset")!.GetValue(old.GetValue(i))!);
        }
        foreach(var seed in new[]{"[]","[1,2]"})
        {
            Run($"$a={seed};class ForbiddenReplace;def to_ary;raise 'conversion called';end;end");var a=Reference(globals["$a"]!);frozen.SetValue(a,true);var buffer=(Array)field.GetValue(a)!;var before=buffer.Cast<object>().ToArray();output.GetStringBuilder().Clear();
            Run("begin;$a.clear(9);rescue ArgumentError=>e;puts e.message;end;begin;$a.replace;rescue ArgumentError=>e;puts e.message;end;begin;$a.replace([],[]);rescue ArgumentError=>e;puts e.message;end;begin;$a.clear;rescue FrozenError;puts 'frozen';end;begin;$a.replace($a);rescue FrozenError;puts 'frozen';end;begin;$a.replace(ForbiddenReplace.new);rescue FrozenError;puts 'frozen';end;begin;$a.replace(nil);rescue FrozenError;puts 'frozen';end");
            Assert.Equal("wrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 0, expected 1)\nwrong number of arguments (given 2, expected 1)\nfrozen\nfrozen\nfrozen\nfrozen\n",output.ToString());Assert.Same(buffer,field.GetValue(a));Assert.Equal(before,buffer.Cast<object>().ToArray());
        }
    }

    [ThreadStatic] private static RubyInterpreter? freezeRuntime;
    private static T FreezeCallback<T>(T receiver,ReadOnlySpan<T> arguments)
    {
        var target=Reference(Globals(freezeRuntime!)["$a"]!);target.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(target,true);return receiver;
    }
    private static void InstallFreeze(RubyInterpreter runtime)
    {
        freezeRuntime=runtime;var objectClass=typeof(RubyInterpreter).GetField("objectClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        var define=objectClass.GetType().GetMethod("DefineMethod",BindingFlags.Instance|BindingFlags.NonPublic)!;var assembly=typeof(RubyInterpreter).Assembly;
        var callback=Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!,typeof(ArrayClearReplaceTests).GetMethod(nameof(FreezeCallback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass,["host_freeze_for_replace",Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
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
