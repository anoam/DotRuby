using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayNativeEqualityTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DeleteCallbacks(bool json, bool optimize)
    {
        const string source = """
            class DeleteProbe
             def initialize(action,result);@action=action;@result=result;@done=false;end
             def to_s;'probe';end
             def ==(needle)
              puts @action,'callback count',$a.length
              if !@done
               @done=true
               if @action=='clear';$a.clear
               elsif @action=='pop';$a.pop(9)
               elsif @action=='shift';$a.shift
               elsif @action=='replace';$a.replace(['new'])
               elsif @action=='grow';$a.push(needle,'added')
               elsif @action=='error';raise 'callback error'
               elsif @action=='reenter';puts 'inner',$a.delete('absent') { 'inner missing' }
               end
              end
              @result
             end
             private :==
            end
            ['none','clear','pop','shift','replace','grow','error','reenter'].each do |action|
             [false,true].each do |prefix|
              [false,true].each do |result|
               puts action,prefix,result
               p=DeleteProbe.new(action,result);$a=[];if prefix;$a << 'needle';end;$a.push(p,'tail','needle','end')
               begin;r=$a.delete('needle') {|n|puts 'missing',n;'fallback'};puts 'returned',r.to_s;rescue RuntimeError=>e;puts e.message;end
               puts 'remaining',$a.length;$a.each {|v|puts v.to_s}
              end
             end
            end
            class DeleteLate
             def ==(other);puts 'first';class << $later;def ==(other);puts 'late';true;end;end;false;end
             def to_s;'first';end
            end
            class DeleteLater;def ==(other);raise 'old';end;end
            $later=DeleteLater.new;$a=[DeleteLate.new,$later];$a.delete(0);puts $a.length
            s='x';t='x';a=[s,t];r=a.delete('x');r << '!';puts s,t,a.length
            [nil,false].each {|n|a=[n,n];puts a.delete(n).class,a.length}
            """;
        Check(source, "ab749822dbb594db15d1b596072989dc9dccb54a536eff95a2e81ab54a4658db", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void EqualityCallbacks(bool json, bool optimize)
    {
        const string source = """
            class EqualityMutation
             def initialize(action);@action=action;end
             def ==(other)
              puts @action
              if @action=='grow';$l.push(3);$r.push(3)
              elsif @action=='shrink';$l.pop(9);$r.pop(9)
              elsif @action=='left';$l.clear
              elsif @action=='mismatch';$l.push(3)
              elsif @action=='replace';$l.replace([1]);$r.replace([2])
              elsif @action=='error';$l.clear;raise 'equality error'
              elsif @action=='reenter';puts 'inner',$l==$r
              end
              0
             end
             private :==
            end
            ['grow','shrink','left','mismatch','replace','error','reenter'].each do |action|
             $l=[EqualityMutation.new(action),2];$r=[Object.new,2]
             begin;puts $l==$r;rescue RuntimeError=>e;puts e.message;end;puts $l.length,$r.length
            end
            class FixMismatch
             def ==(other);puts 'must not restore';$l.pop;true;end
            end
            $l=[EqualityMutation.new('mismatch'),FixMismatch.new];$r=[Object.new,Object.new];puts $l==$r
            class EqualityLater
             def ==(other);raise 'old';end
            end
            class EqualityFirst
             def ==(other);class << $later;def ==(other);puts 'late';true;end;end;true;end
            end
            $later=EqualityLater.new;puts [EqualityFirst.new,$later]==[0,0]
            x=[];x<<x;y=[];y<<y;puts x==y;begin;puts [EqualityMutation.new('error')]==[0];rescue RuntimeError;end;puts x==y
            """;
        Check(source, "613aabbb9b5fdaca21e83fbcd71376eff065eebce3479dc0209e3f084c1f015c", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FrozenEquality
             def initialize(result,freeze);@result=result;@freeze=freeze;end
             def ==(other);puts 'equality';if @freeze;host_freeze_for_native_equality;end;@result;end
            end
            [false,true].each do |initial|
             [false,true].each do |freeze|
              [false,true].each do |result|
               [false,true].each do |prefix|
                puts initial,freeze,result,prefix
                $a=[];if prefix;$a<<7;end;$a.push(FrozenEquality.new(result,freeze),8)
                if initial;host_freeze_for_native_equality;end
                begin;puts $a.delete(7) {'missing'}.class;rescue FrozenError;puts 'frozen';end
                puts $a.length
               end
              end
             end
            end
            $a=[1,2,3];host_freeze_for_native_equality;puts $a.delete(9) {|n|puts n;'fallback'}
            begin;$a.delete(1);rescue FrozenError;puts 'frozen';end
            $a=[1];host_freeze_for_native_equality;begin;$a.delete;rescue ArgumentError=>e;puts e.message;end
            """;
        Check(source, "fd5c1b1140a4368b0b2ceed7018519453bd49b605f519eed09d8f5994f2a7a04", json, optimize, true);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            def equality_argument;puts 'argument';1;end
            a=[1,2]
            begin;a.==;rescue ArgumentError=>e;puts e.message;end
            begin;a.==(equality_argument,equality_argument);rescue ArgumentError=>e;puts e.message;end
            begin;a.delete;rescue ArgumentError=>e;puts e.message;end
            begin;a.delete(equality_argument,equality_argument);rescue ArgumentError=>e;puts e.message;end
            class << a
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def [](x);raise 'reader';end
             def []=(*args);raise 'writer';end
             def pop(*args);raise 'pop';end
             def shift(*args);raise 'shift';end
             def delete_at(*args);raise 'delete_at';end
             def replace(*args);raise 'replace';end
             def inspect;raise 'inspect';end
            end
            puts a.==([1,2]) {raise 'block'};puts a.delete(1) {raise 'block'};puts a==[2]
            puts a.delete(9) {|n|puts n;a << 7;false};puts a==[2,7]
            a=[1];puts a.delete(9) {|n|break 'broken'}
            """;
        Check(source, "b97674f84b82623ad890f9f8de5984dbb18e86a28d84738122aed4ceeaeaedb4", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Identity(bool json, bool optimize)
    {
        const string source = """
            class IdentityObject
             def ==(other);raise 'identity callback';end
            end
            x=IdentityObject.new
            puts [x]==[x];puts [x].delete(x).class
            class Integer;def ==(other);puts 'integer callback';false;end;end
            class Float;def ==(other);puts 'float callback';false;end;end
            class Symbol;def ==(other);raise 'symbol callback';end;end
            class NilClass;def ==(other);raise 'nil callback';end;end
            class TrueClass;def ==(other);raise 'true callback';end;end
            class FalseClass;def ==(other);raise 'false callback';end;end
            [nil,false,true,:x,1,-4611686018427387904,4611686018427387903,4611686018427387904,-4611686018427387905].each do |n|
             puts [n]==[n];a=[n];a.delete(n);puts a.length
            end
            [0.0,-0.0,1.0,1.25,2.0,1.0e300,1.0e-300,1.7272337110188887e-77,1.727233711018889e-77,1.7272337110188893e-77,2.3158417847463237e+77,2.315841784746324e+77,-1.7272337110188887e-77,-1.727233711018889e-77,-2.3158417847463237e+77,-2.315841784746324e+77,1.0/0,0.0/0].each do |n|
             puts [n]==[n],[n]==[n/1];a=[n];a.delete(n/1);puts a.length
            end
            a=4611686018427387904;b=4611686018427387904;puts [a]==[b];x=[a];x.delete(b);puts x.length
            """;
        Check(source, "3fcb6450f045d997b7d4f1f4bd01657de1e32c5d28a7aa03706b60594184e785", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TruthAndDelegation(bool json, bool optimize)
    {
        const string source = """
            class EqualityResult
             def initialize(result);@result=result;end
             def ==(other);puts 'left';@result;end
             private :==
             def eql?(other);raise 'eql';end
             def hash;raise 'hash';end
             def to_ary;raise 'convert';end
            end
            class EqualityNeedle
             def ==(other);raise 'needle';end
             def to_ary;raise 'needle conversion';end
            end
            [false,nil,true,0,'',[],Object.new].each do |r|
             e=EqualityResult.new(r);n=EqualityNeedle.new;puts [e]==[n];a=[e,e];removed=a.delete(n);puts a.length,removed.class
            end
            class EqualityDuck
             def to_ary;raise 'to_ary called';end
             def ==(other);puts 'reverse';0;end
             private :==
            end
            puts []==EqualityDuck.new
            class EqualityDuck;private :to_ary;end
            puts []==EqualityDuck.new
            puts []==Object.new,[]==nil,[]==1
            x=[];x<<x;y=[];y<<y;puts x==y;x<<1;y<<2;puts x==y
            """;
        Check(source, "ba6c71d0d395f82c9ddd444ce816fd80240d2e7c61878840fcaa64c637e2fabf", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedStorageSpareReferencesMetadataAndPreparedLookup(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string source) { using var script = runtime.PrepareBytecode(source, useJson: json); script.Execute(); }
        Run("class NativeEqualitySub < Array;end;$sub=NativeEqualitySub;$s='x';$seed=[$s,7,$s,nil,false]");
        var valueType = globals["$seed"]!.GetType();
        var type = Reference(globals["$seed"]!).GetType();
        var bufferField = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = valueType.GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var original = borrowed.Cast<object>().ToArray();
        var a = (RubyObject)constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
        globals["$a"] = implicitValue.Invoke(null, [a]);
        Run("class << $a;def seed;@marker=7;end;def marker;@marker;end;end;$a.seed");
        var metadata = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => f.GetValue(a)).ToArray();
        Run("raise 'read' if !($a==[$s,7,$s,nil,false]);raise 'missing' if $a.delete(99)!=nil");
        Assert.Same(borrowed, bufferField.GetValue(a)); Assert.Equal(original, borrowed.Cast<object>().ToArray());
        Run("$r=$a.delete('x');$r << '!';raise 'survivors' if !($a==[7,nil,false]);raise 'identity' if $s!='x!';raise 'metadata' if $a.class!=NativeEqualitySub || $a.marker!=7");
        Assert.Same(Reference(globals["$s"]!), Reference(globals["$r"]!));
        Assert.NotSame(borrowed, bufferField.GetValue(a)); Assert.Equal(original, borrowed.Cast<object>().ToArray());
        Assert.Equal(metadata, typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => f.GetValue(a)).ToArray());
        AssertCleared(a);
        Run("$a=[];$a.push(1,2,3,4,5,6,7,8);$a.pop(4)");
        var owned = Reference(globals["$a"]!); var buffer = bufferField.GetValue(owned);
        Run("raise 'delete' if $a.delete(2)!=2;raise 'result' if !($a==[1,3,4])");
        Assert.Same(buffer, bufferField.GetValue(owned)); AssertCleared(owned);
        Run("$a=[];$a << $a;$r=$a.delete($a)");
        Assert.Same(Reference(globals["$a"]!), Reference(globals["$r"]!)); AssertCleared(Reference(globals["$a"]!));
        Run("$a=[1];$b=[1]");
        using var query = runtime.PrepareBytecode("puts $a==$b;puts $a.delete(9)", useJson: json);
        query.Execute();
        Run("class Array;def ==(other);'override';end;def delete(x);'deleted';end;end");
        query.Execute();
        Run("class Array;private :==;private :delete;end");
        using var privateQuery = runtime.PrepareBytecode("begin;$a==$b;rescue NoMethodError;puts 'private equality';end;begin;$a.delete(9);rescue NoMethodError;puts 'private delete';end", useJson: json);
        privateQuery.Execute();
        Assert.Equal("true\n\noverride\ndeleted\nprivate equality\nprivate delete\n", output.ToString());
        void AssertCleared(object array)
        {
            var count = (int)type.GetProperty("Count")!.GetValue(array)!;
            var slots = (Array)bufferField.GetValue(array)!;
            for (var i = count; i < slots.Length; i++)
                Assert.True((bool)valueType.GetProperty("IsUnset")!.GetValue(slots.GetValue(i)!)!);
        }
    }

    [ThreadStatic] private static RubyInterpreter? freezeRuntime;
    private static T FreezeCallback<T>(T receiver, ReadOnlySpan<T> arguments)
    {
        var target = Reference(Globals(freezeRuntime!)["$a"]!);
        target.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, true);
        return receiver;
    }
    private static void InstallFreeze(RubyInterpreter runtime)
    {
        freezeRuntime = runtime;
        var objectClass = typeof(RubyInterpreter).GetField("objectClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var define = objectClass.GetType().GetMethod("DefineMethod", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var assembly = typeof(RubyInterpreter).Assembly;
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayNativeEqualityTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_native_equality", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
    }
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Check(string source, string expected, bool json, bool optimize, bool freeze)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        if (freeze) InstallFreeze(runtime);
        using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
