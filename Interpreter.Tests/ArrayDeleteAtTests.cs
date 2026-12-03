using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayDeleteAtTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            [[],[nil],[false],[1,'x',nil,false],[1,2,3,4,5,6,7,8]].each do |seed|
             [-9223372036854775808,-9,-8,-5,-4,-3,-2,-1,0,1,2,3,4,7,8,9,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |i|
              a=[];seed.each {|v|a << v};puts 'result',a.delete_at(i) {raise 'block'};puts 'remaining',a.length;a.each {|v|puts v.class,v}
             end
            end
            s='x';a=[s,s];r=a.delete_at(0);r << '!';puts a[0],a.length
            x=[];x << x;r=x.delete_at(0);r << 7;puts x.length,x[0]
            a=[nil,false];puts a.delete_at(0)==nil,a.length,a.delete_at(0)==false,a.length
            """;
        Check(source, "7bfa03195a58783f96a08523f9e30b4ec86f2fd7643147f410307e1613462a82", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class DeleteAtIndex
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';@n;end
             private :to_int
             def to_i;raise 'to_i';end
             def begin;raise 'begin';end
             def end;raise 'end';end
             def exclude_end?;raise 'exclude';end
            end
            [-9223372036854775808,-3,-1,0,2,9223372036854775807,nil,false,'x',1.5,[],9223372036854775808].each do |n|
             a=[1,2];begin;puts a.delete_at(DeleteAtIndex.new(n));rescue TypeError,RangeError=>e;puts e.class,e.message;end;puts a.length
            end
            [nil,true,false,'x',Object.new,[],(0..1),9223372036854775808,-9223372036854775809,1.0/0.0,-1.0/0.0,0.0/0.0].each do |i|
             begin;puts [1,2].delete_at(i);rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            class DeleteAtMutation
             def initialize(action,n);@action=action;@n=n;end
             def to_int
              puts @action
              if @action=='clear';$a.clear
              elsif @action=='grow';$a.push('c','d')
              elsif @action=='replace';$a.replace(['new'])
              elsif @action=='shift';$a.shift
              elsif @action=='error';$a.clear;raise 'index exploded'
              end
              @n
             end
             private :to_int
            end
            ['clear','grow','replace','shift','error'].each do |action|
             [-4,-1,0,1,2,3].each do |n|
              $a=['a','b'];begin;puts 'result',$a.delete_at(DeleteAtMutation.new(action,n));rescue RuntimeError=>e;puts e.class,e.message;end;puts 'remaining',$a.length;$a.each {|v|puts v}
             end
            end
            """;
        Check(source, "0e43ab04c8eb897fe75cadc5851282b450ac1a19f4cbe1b55cf3c99269f24eb8", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ArityAndHelpers(bool json, bool optimize)
    {
        const string source = """
            def index_argument;puts 'argument';Object.new;end
            a=[1,2];begin;a.delete_at;rescue ArgumentError=>e;puts e.message;end
            begin;a.delete_at(index_argument,index_argument);rescue ArgumentError=>e;puts e.message;end
            class << a
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def [];raise 'reader';end
             def []=(*args);raise 'writer';end
             def slice(*args);raise 'slice';end
             def shift(*args);raise 'shift';end
             def pop(*args);raise 'pop';end
             def delete(*args);raise 'delete';end
             def inspect;raise 'inspect';end
            end
            puts a.delete_at(0),a.delete_at(-1),a.delete_at(0)
            class Range;def to_int;puts 'range int';1;end;end
            puts [7,8].delete_at(0..1)
            class Array;def delete_at(*args);puts 'override';11;end;end
            puts [1].delete_at(0)
            """;
        Check(source, "7d49d28b575dce46caeac4df85948cf36957181ec33198b348cfd522b7788050", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FreezeDeleteAtIndex
             def initialize(n,action);@n=n;@action=action;end
             def to_int
              puts 'convert'
              if @action=='clear';$a.clear
              elsif @action=='grow';$a.push(7,8)
              end
              host_freeze_for_delete_at
              raise 'conversion failed' if @action=='error'
              @n
             end
             private :to_int
            end
            [[],[1,2]].each do |seed|
             [-4,-1,0,1,2,9,nil,'x',9223372036854775808].each do |n|
              ['plain','clear','grow','error'].each do |action|
               $a=[];seed.each {|v|$a << v};begin;puts 'result',$a.delete_at(FreezeDeleteAtIndex.new(n,action));rescue FrozenError,TypeError,RangeError,RuntimeError=>e;puts e.class,e.message;end;puts $a.length
              end
              $a=[];seed.each {|v|$a << v};host_freeze_for_delete_at
              begin;puts 'initial',$a.delete_at(FreezeDeleteAtIndex.new(n,'plain'));rescue FrozenError,TypeError,RangeError=>e;puts e.class,e.message;end
             end
             $a=[];seed.each {|v|$a << v};host_freeze_for_delete_at
             begin;$a.delete_at;rescue ArgumentError=>e;puts e.message;end
             begin;$a.delete_at(0,0);rescue ArgumentError=>e;puts e.message;end
             begin;puts $a.delete_at(nil);rescue TypeError=>e;puts e.message;end
            end
            """;
        Check(source, "5ed9eefdbb5216e6371f5313941bbb4e51bbbfb25ab9cce2109ca5f83e4f17be", json, optimize, true);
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
        using var query = runtime.PrepareBytecode("puts $a.delete_at(0)", useJson: json);
        query.Execute(); Assert.Equal("1\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def delete_at(i);11;end;end"); query.Execute();
        Assert.Equal("11\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def delete_at(i);21;end;end;class Array;private :delete_at;end"); query.Execute();
        Run("begin;$b.delete_at(0);rescue NoMethodError;puts 'private';end");
        Assert.Equal("21\nprivate\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedOwnedMetadataAndExactReferences(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string source) { using var c = runtime.PrepareBytecode(source, useJson: json); c.Execute(); }
        Run("class DeleteAtSub < Array;end;$sub=DeleteAtSub;$seed=['x',nil,false];$element=$seed[0]");
        var arrayType = Reference(globals["$seed"]!).GetType();
        var bufferField = arrayType.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = arrayType.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var before = borrowed.Cast<object>().ToArray();
        var constructor = arrayType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var index in new[] { -4, -3, -1, 0, 1, 2, 3 })
        {
            var array = (RubyObject)constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
            var fields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var metadata = fields.Select(f => f.GetValue(array)).ToArray();
            Run($"$r=$a.delete_at({index});raise 'metadata' if $a.class!=DeleteAtSub || $a.marker!=7");
            Assert.Equal(metadata, fields.Select(f => f.GetValue(array)).ToArray());
            Assert.Equal(before, borrowed.Cast<object>().ToArray());
            if (index is -4 or 3) Assert.Same(borrowed, bufferField.GetValue(array));
            else { Assert.NotSame(borrowed, bufferField.GetValue(array)); AssertClearedTail(array); }
            if (index is -3 or 0) Assert.Same(Reference(globals["$element"]!), Reference(globals["$r"]!));
        }
        foreach (var index in new[] { -3, -1, 0, 1, 2, 3, 7 })
        {
            Run("$a=[];$a.push('a','b','c','d','e','f','g','h');$a.pop(5)");
            var array = Reference(globals["$a"]!); var buffer = (Array)bufferField.GetValue(array)!;
            Assert.True(buffer.Length > 3);
            Run($"$r=$a.delete_at({index})");
            Assert.Same(buffer, bufferField.GetValue(array)); AssertClearedTail(array);
        }
        Run("$a=[];$a << $a;$r=$a.delete_at(0)");
        Assert.Same(Reference(globals["$a"]!), Reference(globals["$r"]!)); AssertClearedTail(Reference(globals["$a"]!));
        Run("$a=[1,2]");
        var locked = Reference(globals["$a"]!); frozen.SetValue(locked, true);
        var lockedBuffer = (Array)bufferField.GetValue(locked)!; var lockedSlots = lockedBuffer.Cast<object>().ToArray();
        Run("raise 'oob' if $a.delete_at(2)!=nil;raise 'negative' if $a.delete_at(-3)!=nil;begin;$a.delete_at(0);raise 'frozen';rescue FrozenError;end");
        Assert.Same(lockedBuffer, bufferField.GetValue(locked)); Assert.Equal(lockedSlots, lockedBuffer.Cast<object>().ToArray());
        Assert.True((bool)frozen.GetValue(locked)!);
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayDeleteAtTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_delete_at", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
