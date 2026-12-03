using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayCompactTests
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
            [[],[nil],[false],[nil,nil],[nil,false,0,'x',nil,7,nil],[1,2,3],[nil,1,nil,2,3,nil,4,5,nil,6]].each do |seed|
             a=[];seed.each {|v|a << v};b=a.compact {raise 'block'};report(b);report(a)
             r=a.compact! {raise 'block'};puts r==nil;report(a);puts a.compact! == nil
            end
            s='x';a=[nil,s,nil,s,false];b=a.compact;s << '!';puts b[0],b[1];b << 9;puts a.length,b.length
            begin;[].compact(1);rescue ArgumentError=>e;puts e.message;end
            begin;[].compact!(1,2);rescue ArgumentError=>e;puts e.message;end
            """;
        Check(source, "fad1680f825ca71ba97fa23280dbb3fdbf133d0e43536e28b09422c76239d4c8", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Identity(bool json, bool optimize)
    {
        const string source = """
            class NilPretender
             def ==(other);raise 'equality';end
             def nil?;raise 'nil?';end
             def to_ary;raise 'to_ary';end
            end
            class NilClass
             def ==(other);raise 'nil equality';end
             def nil?;raise 'nil nil?';end
             def to_ary;raise 'nil to_ary';end
            end
            x=NilPretender.new;a=[nil,x,nil,false,0,'',[],nil];b=a.compact;puts b.length,b[0].class,b[1],b[2],b[3].length,b[4].length
            r=a.compact!;puts r.length,r[0].class,a.length
            c=[nil];c << c;c << nil;r=c.compact;puts c.length,r.length,r[0].length
            c.compact!;puts c.length,c[0].length
            """;
        Check(source, "8196eaff8e64652e1b20b2ec65ca2fcdd3aa75676d9bf8d68e802ce26c104c31", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            a=[nil,1,false,nil,2]
            class << a
             def length;raise 'length';end
             def size;raise 'size';end
             def each;raise 'each';end
             def [];raise 'reader';end
             def []=(*args);raise 'writer';end
             def delete(*args);raise 'delete';end
             def delete_at(*args);raise 'delete_at';end
             def replace(*args);raise 'replace';end
             def clear;raise 'clear';end
             def to_ary;raise 'to_ary';end
             def to_a;raise 'to_a';end
             def inspect;raise 'inspect';end
             def dup;raise 'dup';end
             def compact!;raise 'overridden compact!';end
            end
            puts a.compact==[1,false,2]
            b=[nil,1,false,nil,2]
            class << b
             def compact;raise 'overridden compact';end
             def each;raise 'each';end
             def []=(*args);raise 'writer';end
             def delete(*args);raise 'delete';end
             def nil?;raise 'nil?';end
            end
            puts b.compact! == [1,false,2],b.compact! == nil
            """;
        Check(source, "36768a89e8faf166700f48bc8df99361609e43956dd7d2bffebde9439ea5033c", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            [[],[1,2],[nil],[false,nil,1]].each do |seed|
             $a=[];seed.each {|v|$a << v};host_freeze_for_compact
             puts $a.compact.length
             begin;$a.compact!;rescue FrozenError=>e;puts e.class,e.message;end
             begin;$a.compact!(1);rescue ArgumentError=>e;puts e.class,e.message;end
             begin;$a.compact(1,2);rescue ArgumentError=>e;puts e.class,e.message;end
            end
            """;
        Check(source, "e6ee065f5825d0b97cea730e39574dca3a49479f53af306dc7098c62ea6e1e18", json, optimize, true);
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
        using var query = runtime.PrepareBytecode("puts $a.compact==[1,2],$a.compact! == nil", useJson: json);
        query.Execute(); Assert.Equal("true\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def compact;[11];end;end"); query.Execute();
        Assert.Equal("false\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def compact!;[12];end;end"); query.Execute();
        Assert.Equal("false\nfalse\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def compact;[1,2];end;def compact!;nil;end;end;class Array;private :compact;private :compact!;end"); query.Execute();
        Run("begin;$b.compact;rescue NoMethodError;puts 'private compact';end;begin;$b.compact!;rescue NoMethodError;puts 'private compact!';end");
        Assert.Equal("true\ntrue\nprivate compact\nprivate compact!\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void StorageMetadataReferencesAndNoops(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string source) { using var c = runtime.PrepareBytecode(source, useJson: json); c.Execute(); }
        Run("class CompactSub < Array;end;$sub=CompactSub;$base=Array;$element='x';$seed=[]");
        var type = Reference(globals["$seed"]!).GetType();
        var bufferField = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var ownField = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var seed in new[] { "[]", "[false,$element,$element]", "[nil,nil,nil]", "[nil,$element,nil,false,$element,nil]" })
        foreach (var own in new[] { false, true })
        foreach (var freeze in new[] { false, true })
        {
            Run("$seed=" + seed);
            var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
            var array = constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            if (own) Run("$a.push(1,2,3,4,5,6,7,8);$a.pop(8)");
            Run("class << $a;def marker;@tag;end;def seed;@tag=7;end;end;$a.seed");
            frozen.SetValue(array, freeze);
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Concat(typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
            var before = fields.Select(f => f.GetValue(array)).ToArray();
            var buffer = (Array)bufferField.GetValue(array)!;
            var slots = buffer.Cast<object>().ToArray();
            var borrowedSlots = borrowed.Cast<object>().ToArray();
            Run("$r=$a.compact;$s=$a.compact;begin;$r.marker;raise 'metadata';rescue NoMethodError;end");
            var r = Reference(globals["$r"]!);
            var s = Reference(globals["$s"]!);
            Assert.NotSame(array, r); Assert.NotSame(r, s);
            Assert.Same(Reference(globals["$base"]!), type.GetProperty("Class")!.GetValue(r));
            Assert.False((bool)frozen.GetValue(r)!);
            Assert.Equal(before, fields.Select(f => f.GetValue(array)).ToArray());
            Assert.Equal(slots, buffer.Cast<object>().ToArray());
            var count = (int)type.GetProperty("Count")!.GetValue(array)!;
            var nilObject = typeof(RubyInterpreter).GetField("nil", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
            var survivors = slots.Take(count).Where(v => !ReferenceEquals(NullableReference(v), nilObject)).ToArray();
            var resultBuffer = (Array)bufferField.GetValue(r)!;
            Assert.Equal(survivors, resultBuffer.Cast<object>().Take(survivors.Length));
            foreach (var v in survivors.Where(v => ReferenceEquals(NullableReference(v), Reference(globals["$element"]!))))
                Assert.Same(Reference(globals["$element"]!), Reference(v));
            Run("$r << 9;$s.clear");
            Assert.Equal(before, fields.Select(f => f.GetValue(array)).ToArray());
            if (freeze)
            {
                Run("begin;$a.compact!;raise 'missing frozen';rescue FrozenError;end");
                Assert.Equal(before, fields.Select(f => f.GetValue(array)).ToArray());
                Assert.Equal(slots, buffer.Cast<object>().ToArray());
                continue;
            }
            Run("$bang=$a.compact!;raise 'metadata lost' if $a.marker!=7");
            var changed = count != survivors.Length;
            Assert.Equal(survivors.Length, type.GetProperty("Count")!.GetValue(array));
            Assert.Same(changed ? array : nilObject, Reference(globals["$bang"]!));
            var afterBuffer = (Array)bufferField.GetValue(array)!;
            Assert.Equal(survivors, afterBuffer.Cast<object>().Take(survivors.Length));
            Assert.Equal(borrowedSlots, borrowed.Cast<object>().ToArray());
            if (changed)
            {
                if (own) Assert.Same(buffer, afterBuffer); else Assert.NotSame(buffer, afterBuffer);
                Assert.True((bool)ownField.GetValue(array)!);
                Assert.Equal(buffer.Length, afterBuffer.Length);
                foreach (var slot in afterBuffer.Cast<object>().Skip(survivors.Length))
                    Assert.Equal(Activator.CreateInstance(slot.GetType()), slot);
            }
            else
            {
                // Native modifying no-ops cancel shadow sharing/capacity.
                // Physical storage and ordinary object metadata stay exact.
                for (var i = 0; i < fields.Length; i++)
                    if (fields[i].Name is not ("nativeGroup" or "nativeCapacity"))
                        Assert.Equal(before[i], fields[i].GetValue(array));
                Assert.Same(buffer, afterBuffer);
                Assert.Equal(slots, afterBuffer.Cast<object>().ToArray());
            }
            var noOpFields = fields.Select(f => f.GetValue(array)).ToArray();
            Run("raise 'noop' if $a.compact! != nil");
            Assert.Equal(noOpFields, fields.Select(f => f.GetValue(array)).ToArray());
        }
        Run("$a=[nil,$element];$a << $a;$a << nil;$r=$a.compact;$b=$a.compact!");
        var cycle = Reference(globals["$a"]!);
        Assert.Same(cycle, Reference(globals["$b"]!));
        foreach (var name in new[] { "$a", "$r" })
            Assert.Same(cycle, Reference(((Array)bufferField.GetValue(Reference(globals[name]!))!).GetValue(1)!));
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayCompactTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_compact", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
