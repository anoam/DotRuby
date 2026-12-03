using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayElementWriteTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Dispatch(bool json, bool optimize)
    {
        const string source = """
            def receiver;puts 'receiver';$a;end
            def start;puts 'start';0;end
            def length;puts 'length';1;end
            def rhs;puts 'rhs';[7];end
            $a=[1,2];r=(receiver[start,length]=rhs);puts r==[7],$a==[7,2]
            $a=[1];r=$a.[]=(0,1,[8]) {raise 'block'};puts r==[8],$a==[8]
            class Array
             def to_ary;raise 'actual to_ary';end
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def slice(*a);raise 'slice';end
             def push(*a);raise 'push';end
             def concat(*a);raise 'concat';end
            end
            a=[1,2];a[0,1]=[7,8];puts a==[7,8,2];a[0]=9;puts a==[9,8,2]
            class Array
             def []=(*arguments);puts 'override';99;end
            end
            a=[];puts (a[0]=[8])==[8],a.[]=(0,[8]);puts (a[0,1]=[7])==[7],a.[]=(0,1,[7])
            """;
        Check(source,"af7ef3cb853b3539ca1269214139fd4f760cfac9f68fadb170f9b5afd4013925",json,optimize,1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Ranges(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.length;a.each {|v|puts v};end
            class Endpoint
             def initialize(n,action);@n=n;@action=action;end
             def to_int;puts 'endpoint';if @action==1;$a.push(8,9);elsif @action==2;$a.pop(99);end;@n;end
             private :to_int
             def <=>(other);0;end
             def inspect;'EP';end
            end
            class Duck
             def initialize(start,finish,excluded,action);@start=start;@finish=finish;@excluded=excluded;@action=action;end
             def begin;puts 'begin';$a.push(4) if @action==1;@start;end
             def end;puts 'end';$a.pop(99) if @action==2;@finish;end
             def exclude_end?;puts 'exclude';@excluded;end
             private :begin
             private :end
             private :exclude_end?
             def inspect;'DUCK';end
            end
            [0,1,2].each do |action|
             $a=[1,2,3];$a[Duck.new(Endpoint.new(-1,1),Endpoint.new(-1,2),false,action)]=[7];report($a)
             $a=[1,2,3];$a[Duck.new(5,9223372036854775807,false,action)]=[];report($a)
             $a=[1,2,3];begin;$a[Duck.new(-9,Endpoint.new(1,1),false,action)]=[7];rescue RangeError=>e;puts e.message;end;report($a)
            end
            class Partial
             def begin;puts 'partial begin';0;end
             def to_int;puts 'fallback';1;end
            end
            $a=[1,2];$a[Partial.new]=7;report($a)
            class Range
             def begin;raise 'range begin';end
             def end;raise 'range end';end
             def exclude_end?;raise 'range exclude';end
            end
            $a=[1,2,3];$a[1..2]=[8];report($a)
            class DefaultEndpoint
             def <=>(other);0;end
             def to_int;-9;end
             def to_s;raise 'unexpected endpoint to_s';end
            end
            $a=[];begin;$a[DefaultEndpoint.new..0]=[];rescue RangeError;puts 'default endpoint RangeError';end
            class Range
             def inspect;puts 'range inspect';'CUSTOM';end
             private :inspect
            end
            $a=[];begin;$a[-1..0]=[];rescue RangeError=>e;puts e.message;end
            class RaisingDuck
             def begin;-9;end
             def end;0;end
             def exclude_end?;false;end
             def inspect;$a << 8;raise 'inspect exploded';end
             private :inspect
            end
            $a=[];begin;$a[RaisingDuck.new]=[];rescue RuntimeError=>e;puts e.message;end;puts $a==[8]
            """;
        Check(source,"d708bd530e0b28d4c727af8133b0b39378a620b64b7522e85547a05cafec0e33",json,optimize,1);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.length;a.each {|v|puts v.class;puts v unless v.class==Array || v.class==Replacement};end
            class Number
             def initialize(value,label,action);@value=value;@label=label;@action=action;end
             def to_int;puts @label;if @action==1;$a.push(8,9);elsif @action==2;$a.pop(99);elsif @action==3;raise 'number exploded';end;@value;end
             private :to_int
            end
            class Replacement
             def initialize(value,action);@value=value;@action=action;end
             def to_ary;puts 'rhs';if @action==1;$a.push(8,9);elsif @action==2;$a.pop(99);elsif @action==3;raise 'rhs exploded';elsif @action==4;$source.push(7);end;@value;end
             private :to_ary
             def to_a;raise 'to_a called';end
            end
            [0,1,2,3,4].each do |action|
             $a=[1,2,3];$source=[5,6];begin;$a[Number.new(-1,'start',0),Number.new(1,'length',0)]=Replacement.new($source,action);rescue RuntimeError,IndexError=>e;puts e.class,e.message;end;report($a)
             $a=[1,2,3];begin;$a[Number.new(-1,'start',action)]=Replacement.new([5],3);rescue RuntimeError,IndexError=>e;puts e.class,e.message;end;report($a)
            end
            [nil,false,1,'x',[],[5,6]].each do |result|
             $a=[1,2];begin;r=$a.[]=(0,1,Replacement.new(result,1));puts r.class;rescue TypeError=>e;puts e.class,e.message;end;report($a)
            end
            $a=[1,2];$source=$a;$a[0,0]=Replacement.new($a,1);report($a)
            $a=[1,2];$source=[4];$a[Number.new(-1,'start',1),Number.new(1,'length',2)]=Replacement.new($source,1);report($a)
            """;
        Check(source,"b0996f9b0afd15958d304a55f766bafce677cb1b6f1ca8c50296b6bdca480514",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Errors(bool json, bool optimize)
    {
        const string source = """
            class Bad
             def initialize(v);@v=v;end
             def to_int;puts 'to_int';@v;end
             private :to_int
            end
            class Rhs
             def to_ary;puts 'rhs';[8];end
             private :to_ary
            end
            [nil,true,false,'x',:x,{},Object.new,1.9,1e30,9223372036854775808,-9223372036854775809,Bad.new(nil),Bad.new('x'),Bad.new(0)].each do |v|
             a=[1,2];begin;a[v]=9;rescue TypeError,RangeError,IndexError=>e;puts e.class,e.message;end
             a=[1,2];begin;a[0,v]=Rhs.new;rescue TypeError,RangeError,IndexError=>e;puts e.class,e.message;end
            end
            [9223372036854775807,1152921504606846976,-9223372036854775808].each do |n|
             a=[1];begin;a[n]=9;rescue IndexError=>e;puts e.class,e.message;end
             a=[1];begin;a[n,0]=[];rescue IndexError=>e;puts e.class,e.message;end
            end
            [[],[1,2]].each do |seed|
             $a=seed;host_freeze_for_array_write
             begin;$a.[]=;rescue ArgumentError=>e;puts e.message;end
             begin;$a.[]=(1);rescue ArgumentError=>e;puts e.message;end
             begin;$a.[]=(1,2,3,4);rescue ArgumentError=>e;puts e.message;end
             begin;$a[Bad.new('x')]=9;rescue FrozenError=>e;puts e.class,e.message;end
             begin;$a[0,-1]=Rhs.new;rescue FrozenError=>e;puts e.class,e.message;end
            end
            """;
        Check(source,"4a9a8012e1580c4225ce4158198503fe06b78ece249351d13ec20f3d8142de70",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenCallbacks(bool json, bool optimize)
    {
        const string source = """
            class Freezer
             def initialize(value);@value=value;end
             def to_int;puts 'index';host_freeze_for_array_write;@value;end
             def to_ary;puts 'rhs';host_freeze_for_array_write;@value;end
             private :to_int
             private :to_ary
            end
            [-9,-1,0,9223372036854775807].each do |index|
             $a=[1,2];begin;$a[Freezer.new(index)]=8;rescue IndexError,FrozenError=>e;puts e.class,e.message;end
             [-1,0,1].each do |length|
              [[],[7],nil,false].each do |rhs|
               $a=[1,2];begin;$a[index,length]=Freezer.new(rhs);rescue IndexError,FrozenError,TypeError=>e;puts e.class,e.message;end
              end
             end
            end
            $a=[];begin;$a[Freezer.new(0),0]=[];rescue FrozenError=>e;puts e.class,e.message;end
            $a=[1];begin;$a[Freezer.new(-1),-1]=Freezer.new(false);rescue TypeError=>e;puts e.class,e.message;end
            """;
        Check(source,"57ffe3e012f6991cd9afa450efcf02e176517f8c33cca5203baba456e45e87f9",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.length;a.each {|v|puts v.class;puts v unless v.class==Array};end
            [[],[1],[1,2,3]].each do |seed|
             [-5,-3,-1,0,1,3,5].each do |start|
              [nil,false,9,[7,8],[]].each do |rhs|
               a=[];seed.each {|v|a << v};begin;r=a.[]=(start,rhs);puts r==rhs;rescue IndexError=>e;puts e.class,e.message;end;report(a)
               [-2,0,1,4,9223372036854775807].each do |length|
                a=[];seed.each {|v|a << v};begin;r=a.[]=(start,length,rhs);puts r==rhs;rescue IndexError=>e;puts e.class,e.message;end;report(a)
               end
              end
             end
             [-5..1,-3..1,-1..1,0..1,1...1,3..5,5..9,1..9223372036854775807,1...9223372036854775807,(..1),(1..)].each do |range|
              a=[];seed.each {|v|a << v};begin;r=a.[]=(range,[7,8]);puts r==[7,8];rescue RangeError=>e;puts e.class,e.message;end;report(a)
             end
            end
            [0,1,2,3].each do |start|
             [0,1,2,5].each do |length|
              a=[1,2,3];a[start,length]=a;report(a)
             end
            end
            s='x';a=[s,s];a[1,0]=a;s << '!';puts a==['x!','x!','x!','x!'];a=[1];a[0]=a;puts a[0].length;a[2,0]=a;puts a.length,a[0].length
            """;
        Check(source,"a182932f9e194474372430bed855c43b7f51ec5e7181ffbe3937fb2f5d3cc53a",json,optimize,2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedDispatchPreservesAssignmentRhs(bool json, bool optimize)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("$a=[1];$b=[2]");
        using var query=runtime.PrepareBytecode("puts ($a[0]=7),$a.[]=(0,8),($b[0]=9),$b.[]=(0,10)",useJson:json);
        query.Execute();Assert.Equal("7\n8\n9\n10\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class Array;def []=(*a);11;end;end");query.Execute();
        Assert.Equal("7\n11\n9\n11\n",output.ToString());output.GetStringBuilder().Clear();
        Run("class << $a;def []=(*a);21;end;end;class Array;private :[]=;end");
        Run("puts ($a[0]=7),$a.[]=(0,8);begin;$b[0]=9;rescue NoMethodError;puts 'private';end;begin;$b.[]=(0,10);rescue NoMethodError;puts 'private';end");
        Assert.Equal("7\n21\nprivate\nprivate\n",output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BorrowedSubclassOverlapAndLogicalSpareStorage(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);var globals=Globals(runtime);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("class WriteSub < Array;end;$sub=WriteSub;$element='x';$seed=[$element,nil,false]");
        var type=Reference(globals["$seed"]!).GetType();var field=type.GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var borrowed=(Array)field.GetValue(Reference(globals["$seed"]!))!;var original=borrowed.Cast<object>().ToArray();
        foreach(var call in new[]{"$a[0]=9","$a[5]=9","$a[1,0]=[7,8]","$a[0,3]=[]","$a[1,1]=$a","$a[5,0]=[]","$a[0,0]=[]"})
        {
            var array=(RubyObject)type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),borrowed]);
            globals["$a"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[array]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;def to_ary;raise 'actual Array converted';end;end;$a.seed");
            var fields=typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);var metadata=fields.Select(f=>f.GetValue(array)).ToArray();
            Run(call+";raise 'metadata' if $a.class!=WriteSub || $a.marker!=7");
            Assert.Equal(original,borrowed.Cast<object>().ToArray());Assert.NotSame(borrowed,field.GetValue(array));Assert.Equal(metadata,fields.Select(f=>f.GetValue(array)).ToArray());
            AssertClearedSpare(array,type,field);
        }
        Run("$a=[];$a.push(1,2,3,4,5);$a.pop(3);$a[5,0]=[];raise 'padding' if $a!=[1,2,nil,nil,nil];$a[1,3]=[8];raise 'shrink' if $a!=[1,8,nil];$a[1,0]=$a;raise 'overlap' if $a!=[1,1,8,nil,8,nil];$a[0,99]=[];raise 'clear' if $a.length!=0");
        AssertClearedSpare(Reference(globals["$a"]!),type,field);
        Run("$a=[$element];$a[2]=nil;$a[1,0]=[$element];$a[0] << '!';raise 'shallow' if $a[1]!=$element || $seed[0]!=$element");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExistingMixedFloatRangeBypassesRangeMethods(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);var globals=Globals(runtime);
        void Run(string source){using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute();}
        Run("$seed=(0..2);$begin=1.9;$end=2.9;$a=[1,2,3];class Range;def begin;raise 'begin';end;def end;raise 'end';end;def exclude_end?;raise 'exclude';end;end");
        var type=Reference(globals["$seed"]!).GetType();var range=type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([type.GetProperty("Class")!.GetValue(Reference(globals["$seed"]!)),globals["$begin"],globals["$end"],false]);
        globals["$range"]=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[range]);
        Run("$a[$range]=[7];raise 'float range' if $a!=[1,7]");
    }

    private static void AssertClearedSpare(object array,Type type,FieldInfo field)
    {
        var count=(int)type.GetProperty("Count")!.GetValue(array)!;var buffer=(Array)field.GetValue(array)!;
        for(var i=count;i<buffer.Length;i++)Assert.True((bool)buffer.GetValue(i)!.GetType().GetProperty("IsUnset")!.GetValue(buffer.GetValue(i))!);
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
        var callback=Delegate.CreateDelegate(nativeType,typeof(ArrayElementWriteTests).GetMethod(nameof(FreezeCallback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(valueType));
        define.Invoke(objectClass,["host_freeze_for_array_write",Activator.CreateInstance(methodType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
    }
    private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static string Hash(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
    private static void Check(string source,string expected,bool json,bool optimize,int repeat)
    {
        using var output=new StringWriter {NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);InstallFreeze(runtime);using var code=runtime.PrepareBytecode(source,useJson:json);
        for(var i=0;i<repeat;i++){output.GetStringBuilder().Clear();code.Execute();Assert.Equal(expected,Hash(output.ToString()));}
    }
    private sealed class IdentityOptimizer:IPlanOptimizer {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
