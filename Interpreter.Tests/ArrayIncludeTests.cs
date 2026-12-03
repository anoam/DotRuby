using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayIncludeTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            [[],[nil],[false],[true],[1,'x',nil,false],[1,[2,3],4]].each do |a|
             [nil,false,true,1,2,'x',[2,3],Object.new].each {|n|puts a.include?(n) {raise 'block'}}
            end
            s='x';a=[s,s];puts a.include?(s),a.include?('x'),a.include?('y');puts a.length,s
            x=[];x << x;y=[];y << y;puts x.include?(x),x.include?(y),x.include?([])
            class IncludeTruth
             def initialize(result);@result=result;end
             def ==(other);puts 'left';@result;end
             private :==
            end
            class IncludeNeedle
             def ==(other);raise 'needle equality';end
             def to_ary;raise 'needle conversion';end
            end
            [false,nil,true,0,'',[],Object.new].each {|r|puts [IncludeTruth.new(r)].include?(IncludeNeedle.new)}
            class IncludeIdentity
             def ==(other);raise 'identity equality';end
            end
            n=IncludeIdentity.new;puts [n].include?(n)
            """;
        Check(source,"d015ac3c169c5388b03aa884c9a87d14cdc438b6c4aace451e5d9093de254303",json,optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            class IncludeMutation
             def initialize(action,result);@action=action;@result=result;end
             def ==(other)
              puts @action
              if @action=='grow';$a << other
              elsif @action=='shrink';$a.pop(9)
              elsif @action=='shift';$a.shift
              elsif @action=='replace';$a[1]=other
              elsif @action=='error';$a << other;raise 'callback error'
              elsif @action=='true';$a.pop(9)
              end
              @result
             end
             private :==
            end
            ['grow','shrink','shift','replace','error','true'].each do |action|
             n=Object.new;$a=[IncludeMutation.new(action,action=='true'),7]
             begin;puts $a.include?(n);rescue RuntimeError=>e;puts e.message;end
             puts $a.length
            end
            class IncludeRedefine
             def ==(other);puts 'first';class << $later;def ==(other);puts 'late';0;end;end;false;end
            end
            class IncludeLater;def ==(other);raise 'old';end;end
            $later=IncludeLater.new;puts [IncludeRedefine.new,$later].include?(Object.new)
            class IncludeReenter
             def initialize;@entered=false;end
             def ==(other)
              if @entered;puts 'inner';false
              else;@entered=true;puts 'outer';$a.include?(other)
              end
             end
            end
            n=Object.new;$a=[IncludeReenter.new,n];puts $a.include?(n),$a.length
            """;
        Check(source,"92b305e7c4fd519e9339f96bf58316a7726431d01bd5edc690ec539c22c6cf96",json,optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsAndHelpers(bool json, bool optimize)
    {
        const string source = """
            def argument;puts 'argument';Object.new;end
            a=[1,2,3]
            begin;a.include?;rescue ArgumentError=>e;puts e.class,e.message;end
            begin;a.include?(argument,argument);rescue ArgumentError=>e;puts e.class,e.message;end
            class << a
             def length;raise 'length';end
             def size;raise 'size';end
             def each;raise 'each';end
             def [];raise 'reader';end
             def first;raise 'first';end
             def last;raise 'last';end
             def to_ary;raise 'to_ary';end
             def ==(other);raise 'array equality';end
             def eql?(other);raise 'eql';end
             def hash;raise 'hash';end
            end
            puts a.include?(2) {raise 'block'},a.include?(9)
            class IncludeElement
             def ==(other);puts 'element';false;end
             def eql?(other);raise 'element eql';end
             def hash;raise 'element hash';end
             def to_ary;raise 'element conversion';end
            end
            puts [IncludeElement.new].include?(Object.new)
            """;
        Check(source,"852c9c12e0623927f92cc77aef3294e1f589d9e76fc2097dc95964153ba5c037",json,optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ImmediateIdentity(bool json, bool optimize)
    {
        const string source = """
            class Integer;def ==(other);puts 'integer callback';false;end;end
            puts [1].include?(1),[1].include?(2)
            a=4611686018427387904;b=4611686018427387904;puts [a].include?(a),[a].include?(b)
            class Float;def ==(other);puts 'float callback';false;end;end
            [0.0,-0.0,1.0,1.25,2.0,1.0e300,1.0e-300,1.727233711018889e-77,1.0/0,0.0/0].each do |n|
             puts n,[n].include?(n),[n].include?(n/1)
            end
            [1.7272337110188887e-77,1.727233711018889e-77,1.7272337110188893e-77,2.3158417847463237e+77,2.315841784746324e+77,-1.7272337110188887e-77,-1.727233711018889e-77,-2.3158417847463237e+77,-2.315841784746324e+77].each {|n|puts [n].include?(n/1)}
            """;
        Check(source,"e585637a1202d7c97bf6f9a335761d21e3325abf1b3efb136bac87f6f82b9b3d",json,optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedDispatch(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("$a=[1];$b=[2]");
        using var query=runtime.PrepareBytecode("puts $a.include?(1),$b.include?(1)",useJson:json);
        query.Execute();Assert.Equal("true\nfalse\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def include?(other);11;end;end");
        query.Execute();Assert.Equal("11\n11\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class << $a;def include?(other);21;end;end");
        query.Execute();Assert.Equal("21\n11\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;private :include?;end");
        Run("puts $a.include?(1);begin;$b.include?(1);rescue NoMethodError;puts 'private';end");
        Assert.Equal("21\nprivate\n",output.ToString());output.GetStringBuilder().Clear();
        using var privateQuery=runtime.PrepareBytecode("begin;$b.include?(1);rescue NoMethodError;puts 'private';end",useJson:json);
        privateQuery.Execute();Assert.Equal("private\n",output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadOnlyBorrowedSpareFrozenSubclassAndCycles(bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("class IncludeSub < Array;end;$sub=IncludeSub;$element='x';$seed=[$element,nil,false]");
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
            frozen.SetValue(array,isFrozen);
            var fields=type.GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Concat(typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic)).ToArray();
            var before=fields.Select(f=>f.GetValue(array)).ToArray();
            Run("raise 'read' if !$a.include?($element) || !$a.include?(nil) || !$a.include?(false) || $a.include?('missing');raise 'metadata' if $a.class!=IncludeSub || $a.marker!=7");
            Assert.Same(borrowed,field.GetValue(array));Assert.Equal(slots,borrowed.Cast<object>().ToArray());Assert.Equal(before,fields.Select(f=>f.GetValue(array)).ToArray());
        }
        Run("$a=[];$a.push(1,2,3,4,5,6,7);$a.pop(4)");
        var owned=Reference(globals["$a"]!);var buffer=(Array)field.GetValue(owned)!;
        // Poison an unused physical slot: it must not become a logical element.
        buffer.SetValue(globals["$element"],buffer.Length-1);var spareSlots=buffer.Cast<object>().ToArray();
        Run("raise 'logical bounds' if !$a.include?(3) || $a.include?(4) || $a.include?($element)");
        Assert.Same(buffer,field.GetValue(owned));Assert.Equal(spareSlots,buffer.Cast<object>().ToArray());
        Run("$a=[];$a << $a;raise 'cycle' if !$a.include?($a);$a=[];raise 'empty' if $a.include?(nil)");
        var empty=Reference(globals["$a"]!);frozen.SetValue(empty,true);
        Run("raise 'frozen empty' if $a.include?(nil)");
    }

    private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Check(string source,string expected,bool json,bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};using var code=new RubyInterpreter(output,optimize?new IdentityOptimizer():null).PrepareBytecode(source,useJson:json);
        code.Execute();Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer:IPlanOptimizer {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
