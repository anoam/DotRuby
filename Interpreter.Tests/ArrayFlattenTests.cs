using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayFlattenTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class MaybeArray
             def initialize(kind);@kind=kind;end
             def to_ary;puts @kind;if @kind==1;[2,[3]];elsif @kind==2;nil;else;false;end;end
             private :to_ary
            end
            [1,2,3].each do |k|
             a=[0,MaybeArray.new(k),4];begin;r=a.flatten;puts r.length,r[0],r[-1];rescue TypeError=>e;puts e.message,a.length;end
            end
            class Array
             def to_ary;raise 'actual to_ary';end
             def each;raise 'each';end
             def length;raise 'length';end
             def [];raise 'reader';end
             def flatten!;raise 'counterpart';end
            end
            puts [1,[2,[3]]].flatten==[1,2,3]
            """;
        Check(source, "70254ffbd83a57a61435fe4ceb5a085772292754cbce7766265232c4b13ffe33", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FreezingDepth
             def initialize(n);@n=n;end
             def to_int;host_freeze_for_flatten;@n;end
             private :to_int
            end
            class FreezingArray
             def initialize(n);@n=n;end
             def to_ary;host_freeze_for_flatten;if @n==1;[3];else;nil;end;end
             private :to_ary
            end
            [[],[1],[nil,[2]]].each do |seed|
             $a=seed;host_freeze_for_flatten
             puts $a.flatten.length
             begin;$a.flatten!(0);rescue FrozenError=>e;puts e.class,e.message;end
             begin;$a.flatten!(1,2);rescue ArgumentError=>e;puts e.message;end
            end
            [0,1].each do |n|
             $a=[1,[2]];begin;r=$a.flatten!(FreezingDepth.new(n));puts r==nil;rescue FrozenError=>e;puts e.class,e.message;end
             $a=[1];begin;r=$a.flatten!(FreezingDepth.new(n));puts r==nil;rescue FrozenError=>e;puts e.class,e.message;end
             $a=[FreezingArray.new(n)];begin;r=$a.flatten!;puts r==nil;rescue FrozenError=>e;puts e.class;end
            end
            """;
        Check(source, "eac11e169107b8f45d706e8430b96cd7a82698071bd98dc8fa5dbeefb94d7963", json, optimize, true);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            class Probe
             def initialize(mode);@mode=mode;end
             def to_ary
              puts @mode
              if @mode==1;$a[0]=9;[2]
              elsif @mode==2;$a << [8];nil
              elsif @mode==3;$a.replace([9,10]);[2]
              elsif @mode==4;$a << 8;raise 'callback'
              elsif @mode==5;$a.flatten(0);[2]
              elsif @mode==6;$a.pop;nil
              else;nil;end
             end
            end
            [1,2,3,4,5,6].each do |mode|
             $a=[1,Probe.new(mode),[3],4]
             begin;r=$a.flatten!;puts r==nil,$a.length,$a[0],$a[-1];rescue RuntimeError=>e;puts e.message,$a.length,$a[0],$a[-1];end
            end
            class Counter
             def to_ary;$calls=$calls+1;puts $calls;nil;end
            end
            $calls=0;c=Counter.new;puts [c,c].flatten.length
            """;
        Check(source, "f2fe9ae658b0726f3c95eaa1da6076f9abf292ba0f30723cddedd849b9af23b1", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Cycles(bool json, bool optimize)
    {
        const string source = """
            a=[];a << a
            [0,1,2,3].each do |depth|;r=a.flatten(depth);puts r.length,r[0].length;end
            begin;a.flatten;rescue ArgumentError=>e;puts e.message,a.length;end
            begin;a.flatten!;rescue ArgumentError=>e;puts e.message,a.length;end
            b=[1,[2]];puts [b,b].flatten==[1,2,1,2]
            a=[];b=[a];a << b
            begin;a.flatten;rescue ArgumentError=>e;puts e.message;end
            """;
        Check(source, "b720cc042f5760fa2452e8d8db0d7bd33211d5533433fc867ae6d76e9116336f", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.length;a.each {|v|puts v.class;if v.class==Array;report(v);else;puts v;end};end
            [[],[1,2],[nil,false,[1,[2,[],3]],4],[[[]]],[[1],[1]]].each do |seed|
             [nil,-2,-1,0,1,2,3,2147483647,1.9].each do |level|
              a=[];seed.each {|v|a << v};r=a.flatten(level) {raise 'block'};report(r);report(a)
              b=a.flatten!(level) {raise 'block'};puts b==nil;report(a)
             end
            end
            [true,'x',2147483648,-2147483649,9223372036854775808,1e30].each do |level|
             begin;[].flatten(level);rescue Exception=>e;puts e.class,e.message;end
             begin;[].flatten!(level);rescue Exception=>e;puts e.class,e.message;end
            end
            begin;[].flatten(1,2);rescue ArgumentError=>e;puts e.message;end
            begin;[].flatten!(1,2);rescue ArgumentError=>e;puts e.message;end
            class Depth
             def to_int;puts 'depth';$a << [8];1;end
             private :to_int
            end
            $a=[1];report($a.flatten(Depth.new));report($a)
            """;
        Check(source, "883ce9b2008c19db940061fef54537ccf3891634a4f4a895fd8e9088bfef3ae4", json, optimize, false);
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
        using var query = runtime.PrepareBytecode("puts $a.flatten==[1,2],$a.flatten! == nil", useJson: json);
        query.Execute(); Assert.Equal("true\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def flatten;[11];end;end"); query.Execute();
        Assert.Equal("false\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def flatten!;[12];end;end"); query.Execute();
        Assert.Equal("false\nfalse\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def flatten;[1,2];end;def flatten!;nil;end;end;class Array;private :flatten;private :flatten!;end"); query.Execute();
        Run("begin;$b.flatten;rescue NoMethodError;puts 'private flatten';end;begin;$b.flatten!;rescue NoMethodError;puts 'private flatten!';end");
        Assert.Equal("true\ntrue\nprivate flatten\nprivate flatten!\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ManagedStorageAndSafeCallbacks(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string src) { using var c = runtime.PrepareBytecode(src, useJson: json); c.Execute(); }
        Run("class FlatSub < Array;end;$sub=FlatSub;$base=Array;$element='x';$seed=[]");
        var type = Reference(globals["$seed"]!).GetType();
        var bufferField = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var ownField = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var seed in new[] { "[]", "[$element,false,$element]", "[[$element],[],[false,$element]]" })
        foreach (var own in new[] { false, true })
        {
            Run("$seed=" + seed);
            var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
            var borrowedSlots = borrowed.Cast<object>().ToArray();
            var array = constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            if (own) Run("$a.push(1,2,3,4,5,6,7,8);$a.pop(8)");
            Run("class << $a;def marker;@tag;end;def seed;@tag=7;end;end;$a.seed");
            var buffer = (Array)bufferField.GetValue(array)!;
            var slots = buffer.Cast<object>().ToArray();
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).ToArray();
            var before = fields.Select(f => f.GetValue(array)).ToArray();
            frozen.SetValue(array, true);
            Run("$r=$a.flatten;$s=$a.flatten(0);begin;$r.marker;raise 'metadata';rescue NoMethodError;end");
            var result = Reference(globals["$r"]!);
            Assert.NotSame(array, result);
            Assert.Same(Reference(globals["$base"]!), type.GetProperty("Class")!.GetValue(result));
            Assert.False((bool)frozen.GetValue(result)!);
            Assert.Equal(slots, buffer.Cast<object>().ToArray());
            frozen.SetValue(array, false);
            Assert.Equal(before, fields.Select(f => f.GetValue(array)).ToArray());
            Run("$b=$a.flatten!;raise 'metadata' if $a.marker!=7;raise 'contents' if $a!=$r");
            var changed = seed.Contains("[[");
            if (changed)
            {
                Assert.Same(array, Reference(globals["$b"]!));
                Assert.True((bool)ownField.GetValue(array)!);
                if (own) foreach (var slot in buffer.Cast<object>()) Assert.Equal(Activator.CreateInstance(slot.GetType()), slot);
            }
            else
            {
                Assert.Equal(before, fields.Select(f => f.GetValue(array)).ToArray());
                Assert.Equal(slots, buffer.Cast<object>().ToArray());
            }
            Assert.Equal(borrowedSlots, borrowed.Cast<object>().ToArray());
            Run("raise 'noop' if $a.flatten! != nil;$element << '!'");
            if (seed != "[]")
            {
                var resultSlots = (Array)bufferField.GetValue(result)!;
                Assert.Same(Reference(globals["$element"]!), Reference(resultSlots.GetValue(0)!));
            }
        }
        Run("""
            class ClearForFlatten
             def initialize(ret);@ret=ret;end
             def to_ary;$a.clear;@ret;end
            end
            $a=[1,2,ClearForFlatten.new(nil)];raise 'safe nil' if $a.flatten! != nil;raise 'clear' if $a.length!=0
            $a=[1,2,ClearForFlatten.new([7])];$r=$a.flatten!;raise 'safe prefix' if $a!=[7]
            a=[1];10000.times {a=[a]};raise 'iterative' if a.flatten!=[1]
            """);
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayFlattenTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_flatten", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
    }
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object? NullableReference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value);
    private static object Reference(object value) => NullableReference(value)!;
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
