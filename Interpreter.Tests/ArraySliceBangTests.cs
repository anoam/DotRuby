using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArraySliceBangTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(a,r)
             puts 'result',r.class
             if r.class==Array;r.each {|v|puts v.class,v};else;puts r;end
             puts 'remaining',a.length;a.each {|v|puts v.class,v}
            end
            [[],[nil,false,'x'],[1,2,3,4,5,6,7,8]].each do |seed|
             [-9223372036854775808,-9,-3,-1,0,1,2,3,8,9,9223372036854775807,1.9,-1.9].each do |i|
              a=[];seed.each {|v|a << v};report(a,a.slice!(i) {raise 'block'})
              [-1,0,1,3,9,9223372036854775807].each do |len|
               a=[];seed.each {|v|a << v};begin;report(a,a.slice!(i,len));rescue ArgumentError=>e;puts e.class,e.message;end
              end
             end
             [(..-1),(...-1),(..0),(nil..nil),(0..),(1...),(-3..-1),(-9..0),(3..3),(9..10),(2...1),(0..9223372036854775807)].each do |range|
              a=[];seed.each {|v|a << v};report(a,a.slice!(range))
             end
            end
            s='x';a=[s,s];r=a.slice!(0);r << '!';puts a[0],a.length
            x=[];x << x;r=x.slice!(0,1);r[0] << 7;puts x.length,x[0]
            a=[nil,false];puts a.slice!(0)==nil,a.length,a.slice!(0)==false,a.length
            """;
        Check(source, "64aa74284c51453e132d5b6be06afc3f08b7414fa81fc9aec1bb3dc9ca1fa55e", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class SliceBangNumber
             def initialize(n,action);@n=n;@action=action;end
             def to_int
              puts @action
              if @action=='clear';$a.clear
              elsif @action=='grow';$a.push(7,8)
              elsif @action=='replace';$a.replace([9])
              elsif @action=='shift';$a.shift
              elsif @action=='error';$a.clear;raise 'conversion error'
              end
              @n
             end
             private :to_int
             def <=>(other);0;end
             def to_i;raise 'to_i';end
            end
            class SliceBangDuck
             def initialize(n,action);@n=n;@action=action;end
             def begin;puts 'begin';$a.push(3,4);SliceBangNumber.new(@n,@action);end
             def end;puts 'end';SliceBangNumber.new(-1,'end int');end
             def exclude_end?;puts 'exclude';false;end
             private :begin
             private :end
             private :exclude_end?
             def to_int;raise 'fallback';end
            end
            ['plain','clear','grow','replace','shift','error'].each do |action|
             [-4,-1,0,2,3,4].each do |n|
              [0,1,2,3].each do |mode|
               $a=[1,2];selector=SliceBangNumber.new(n,action)
               begin
                if mode==0;r=$a.slice!(selector)
                elsif mode==1;r=$a.slice!(selector,SliceBangNumber.new(3,'length'))
                elsif mode==2;r=$a.slice!((selector..SliceBangNumber.new(-1,'end int')))
                else;r=$a.slice!(SliceBangDuck.new(n,action))
                end
                puts r==nil ? 'nil' : r.class
                if r.class==Array;r.each {|v|puts v};else;puts r;end
               rescue RuntimeError=>e;puts e.class,e.message;end
               puts 'live',$a.length;$a.each {|v|puts v}
              end
             end
            end
            class PartialSliceBang
             def begin;puts 'partial begin';$a.clear;0;end
             private :begin
             def to_int;puts 'fallback int';0;end
             private :to_int
            end
            $a=[1,2];puts $a.slice!(PartialSliceBang.new),$a.length
            [nil,true,false,'x',[],Object.new,9223372036854775808,-9223372036854775809,1.0/0.0,-1.0/0.0,0.0/0.0].each do |v|
             [0,1,2].each do |mode|
              $a=[1,2];begin
               if mode==0;$a.slice!(v);elsif mode==1;$a.slice!(v,1);else;$a.slice!(0,v);end
              rescue TypeError,RangeError=>e;puts e.class,e.message;end
             end
            end
            [nil,false,'x',1.5,[],9223372036854775808].each do |v|
             $a=[1,2];begin;$a.slice!(SliceBangNumber.new(v,'bad return'));rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            """;
        Check(source, "6a57dda2a4b4a13e3236e74c4450d770c2d9add224fd35fd7cc0971d9128e4c5", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FreezeSliceBang
             def initialize(n);@n=n;end
             def to_int;puts 'convert';host_freeze_for_slice_bang;@n;end
             private :to_int
             def <=>(other);0;end
            end
            [[],[1,2]].each do |seed|
             [-4,-1,0,1,2,9,nil,'x',9223372036854775808].each do |n|
              [-1,0,1,9223372036854775807].each do |len|
               [0,1,2].each do |mode|
                $a=[];seed.each {|v|$a << v}
                begin
                 if mode==0;r=$a.slice!(FreezeSliceBang.new(n))
                 elsif mode==1;r=$a.slice!(FreezeSliceBang.new(n),len)
                 else;r=$a.slice!((FreezeSliceBang.new(n)..FreezeSliceBang.new(len)))
                 end
                 puts r==nil ? 'nil' : r.class
                 if r.class==Array;r.each {|v|puts v};else;puts r;end
                rescue FrozenError,TypeError,RangeError,ArgumentError=>e;puts e.class,e.message;end
                puts $a.length
               end
              end
             end
             [0,1,2,3].each do |argc|
              $a=[];seed.each {|v|$a << v};host_freeze_for_slice_bang
              begin
               if argc==0;$a.slice!;elsif argc==1;$a.slice!(FreezeSliceBang.new(0));elsif argc==2;$a.slice!(99,-1);else;$a.slice!(0,1,2);end
              rescue FrozenError,ArgumentError=>e;puts e.class,e.message;end
             end
            end
            """;
        Check(source, "627930c14e627f3d7c3654cfdd2ab7176d1d1538c59133a959224ad2302d6b2d", json, optimize, true);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ArityAndHelpers(bool json, bool optimize)
    {
        const string source = """
            a=[1,2];begin;a.slice!;rescue ArgumentError=>e;puts e.message;end
            begin;a.slice!(0,1,2);rescue ArgumentError=>e;puts e.message;end
            class << a
             def each;raise 'each';end
             def length;raise 'length';end
             def [];raise 'reader';end
             def []=(*args);raise 'writer';end
             def slice(*args);raise 'slice';end
             def delete_at(*args);raise 'delete_at';end
             def replace(*args);raise 'replace';end
             def inspect;raise 'inspect';end
            end
            r=a.slice!(0,1) {raise 'block'};puts r[0],a.slice!(0),a.slice!(0)
            class Range
             def begin;raise 'range begin';end
             def end;raise 'range end';end
             def exclude_end?;raise 'range excl';end
            end
            r=[7,8].slice!(0..0);puts r[0]
            class Array;def slice!(*args);puts 'override';11;end;end
            puts [1].slice!(0)
            """;
        Check(source, "5b0c60e93979153e93ffc676597c2d7a846ea6d5db4d94707d3d538eb848902a", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedOrdinaryDispatch(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var c = runtime.PrepareBytecode(source, useJson: json); c.Execute(); }
        Run("$a=[1,2];$b=[3,4]");
        using var query = runtime.PrepareBytecode("puts $a.slice!(0)", useJson: json);
        query.Execute(); Assert.Equal("1\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def slice!(i);11;end;end"); query.Execute();
        Assert.Equal("11\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def slice!(i);21;end;end;class Array;private :slice!;end"); query.Execute();
        Run("begin;$b.slice!(0);rescue NoMethodError;puts 'private';end");
        Assert.Equal("21\nprivate\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void StorageAndResultIdentity(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string source) { using var c = runtime.PrepareBytecode(source, useJson: json); c.Execute(); }
        Run("class SliceBangSub < Array;end;$sub=SliceBangSub;$seed=['x',nil,false];$element=$seed[0]");
        var arrayType = Reference(globals["$seed"]!).GetType();
        var bufferField = arrayType.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = arrayType.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var before = borrowed.Cast<object>().ToArray();
        var constructor = arrayType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var selector in new[] { "0", "0,2", "1..2", "0,0", "3,0", "4,0", "0,-1" })
        {
            var array = (RubyObject)constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
            var fields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var metadata = fields.Select(f => f.GetValue(array)).ToArray();
            Run($"$r=$a.slice!({selector});raise 'metadata' if $a.class!=SliceBangSub || $a.marker!=7");
            Assert.Equal(metadata, fields.Select(f => f.GetValue(array)).ToArray());
            Assert.Equal(before, borrowed.Cast<object>().ToArray());
            if (selector is "0" or "0,2" or "1..2") { Assert.NotSame(borrowed, bufferField.GetValue(array)); AssertClearedTail(array); }
            else Assert.Same(borrowed, bufferField.GetValue(array));
            if (selector == "0") Assert.Same(Reference(globals["$element"]!), Reference(globals["$r"]!));
            else if (selector is "0,2" or "1..2" or "0,0" or "3,0")
            {
                Run("raise 'base result' if $r.class!=Array;begin;$r.marker;raise 'metadata copied';rescue NoMethodError;end;$r << 99");
                Assert.NotSame(array, Reference(globals["$r"]!));
                Assert.False((bool)frozen.GetValue(Reference(globals["$r"]!))!);
                if (selector == "0,2") { Run("$rr=$r[0]"); Assert.Same(Reference(globals["$element"]!), Reference(globals["$rr"]!)); }
            }
        }
        foreach (var selector in new[] { "0", "0,2", "1..2", "0,0", "3,0", "4,0", "0,-1" })
        {
            Run("$a=[];$a.push('a','b','c','d','e','f','g','h');$a.pop(5)");
            var array = Reference(globals["$a"]!); var buffer = (Array)bufferField.GetValue(array)!;
            Assert.True(buffer.Length > 3);
            Run($"$r=$a.slice!({selector})");
            Assert.Same(buffer, bufferField.GetValue(array)); AssertClearedTail(array);
        }
        Run("$a=[];$a << $a;$r=$a.slice!(0,1);$rr=$r[0]");
        Assert.Same(Reference(globals["$a"]!), Reference(globals["$rr"]!)); AssertClearedTail(Reference(globals["$a"]!));
        Run("$a=[1,2]");
        var locked = Reference(globals["$a"]!); frozen.SetValue(locked, true);
        var lockedBuffer = (Array)bufferField.GetValue(locked)!; var lockedSlots = lockedBuffer.Cast<object>().ToArray();
        Run("[0,2,9].each {|n|begin;$a.slice!(n);raise 'frozen';rescue FrozenError;end};begin;$a.slice!(0,0);raise 'frozen';rescue FrozenError;end");
        Assert.Same(lockedBuffer, bufferField.GetValue(locked)); Assert.Equal(lockedSlots, lockedBuffer.Cast<object>().ToArray());
        void AssertClearedTail(object array)
        {
            var count = (int)arrayType.GetProperty("Count")!.GetValue(array)!;
            var buffer = (Array)bufferField.GetValue(array)!;
            for (var i = count; i < buffer.Length; i++)
            {
                var value = buffer.GetValue(i)!;
                Assert.True((bool)value.GetType().GetProperty("IsUnset")!.GetValue(value)!);
            }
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArraySliceBangTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_slice_bang", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
