using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayTakeDropTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(r);puts 'array',r.length;r.each {|v|puts v.class,v};end
            [[],[nil],[false],[nil,false,'x',7],[1,2,3],[1,2,3,4,5,6,7,8]].each do |a|
             [-9223372036854775808,-9,-1,0,1,2,3,4,9,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |n|
              begin;report(a.take(n));rescue ArgumentError=>e;puts e.class,e.message;end
              begin;report(a.drop(n));rescue ArgumentError=>e;puts e.class,e.message;end
             end
            end
            s='x';a=[s];b=a.take(1);c=a.drop(0);s << '!';puts b[0],c[0];b << 9;c.clear;puts a.length,b.length,c.length
        """;
        Check(source, "65860c36d6e89903370938a3b009a0de1177c4311c769027662dcf07feff0639", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            def report(r);puts 'array',r.length;r.each {|v|puts v};end
            class TakeCount
             def initialize(n,action);@n=n;@action=action;end
             def to_int
              puts @action
              if @action=='grow';$a.push(4,5)
              elsif @action=='clear';$a.clear
              elsif @action=='replace';$a.replace([8,9,10,11])
              elsif @action=='shift';$a.shift
              elsif @action=='nested';puts $a.take(1).length,$a.drop(1).length
              elsif @action=='error';$a.clear;raise 'conversion exploded'
              end
              @n
             end
             private :to_int
             def to_i;raise 'to_i';end
            end
            [[],[1,2,3]].each do |initial|
             ['plain','grow','clear','replace','shift','nested','error'].each do |action|
              [-1,0,1,2,4,9223372036854775807].each do |n|
               $a=[];initial.each {|v|$a << v};begin;report($a.take(TakeCount.new(n,action)));rescue ArgumentError,RuntimeError=>e;puts e.message;end;report($a)
               $a=[];initial.each {|v|$a << v};begin;report($a.drop(TakeCount.new(n,action)));rescue ArgumentError,RuntimeError=>e;puts e.message;end;report($a)
              end
             end
            end
        """;
        Check(source, "9856e704eba5f1b0b3b83f8053831dbd2f7f51edf53fa664ac9e557eb9313738", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsDispatch(bool json, bool optimize)
    {
        const string source = """
            class BadTakeCount
             def to_int;puts 'bad conversion';1.0;end
             def to_str;raise 'to_str';end
            end
            class GoodTakeCount
             def to_int;puts 'good conversion';1;end
             private :to_int
            end
            class HugeTakeCount;def to_int;9223372036854775808;end;end
            [nil,true,false,'a',:a,[],{},Object.new,BadTakeCount.new,HugeTakeCount.new,9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |arg|
             begin;[].take(arg);rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;[].drop(arg);rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            begin;[].take;rescue ArgumentError=>e;puts e.message;end
            begin;[].drop;rescue ArgumentError=>e;puts e.message;end
            begin;[].take(BadTakeCount.new,GoodTakeCount.new);rescue ArgumentError=>e;puts e.message;end
            begin;[].drop(BadTakeCount.new,GoodTakeCount.new);rescue ArgumentError=>e;puts e.message;end
            puts [8].take(GoodTakeCount.new)==[8],[9].drop(GoodTakeCount.new)==[]
            class Range;def to_int;puts 'range int';1;end;end
            puts [8,9].take(0..1)==[8],[8,9].drop(0..1)==[9]
            class Integer;def to_int;raise 'integer to_int';end;end
            class Float;def to_int;raise 'float to_int';end;end
            puts [8,9].take(1)==[8],[8,9].drop(1.9)==[9]
        """;
        Check(source, "43aaf1d438279167278972d31bd75998d93fc0467f0305041fa423a4759fcd50", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            a=[1,2,3]
            class << a
             def length;raise 'length';end
             def size;raise 'size';end
             def each;raise 'each';end
             def [];raise 'reader';end
             def slice(*args);raise 'slice';end
             def first(*args);raise 'first';end
             def last(*args);raise 'last';end
             def to_ary;raise 'to_ary';end
             def to_a;raise 'to_a';end
             def inspect;raise 'inspect';end
             def take_while;raise 'take_while';end
             def drop_while;raise 'drop_while';end
            end
            puts a.take(2)==[1,2],a.drop(2)==[3]
            puts a.take(0) {raise 'block'}==[],a.drop(0) {raise 'block'}==[1,2,3]
        """;
        Check(source, "a8c8704687490f20e1992b9d6a9578237617ebd0894ee14f5682acea27e3845a", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FrozenTakeCount
             def initialize(n);@n=n;end
             def to_int;puts 'convert';host_freeze_for_take_drop;@n;end
             private :to_int
            end
            [[],[1,2,3]].each do |seed|
             [-1,0,1,3,9,9223372036854775807,nil,'x',9223372036854775808].each do |n|
              $a=[];seed.each {|v|$a << v};begin;r=$a.take(FrozenTakeCount.new(n));puts r.length;r << 9;puts r.length;rescue ArgumentError,TypeError,RangeError=>e;puts e.class,e.message;end;puts $a.length
              $a=[];seed.each {|v|$a << v};begin;r=$a.drop(FrozenTakeCount.new(n));puts r.length;r << 9;puts r.length;rescue ArgumentError,TypeError,RangeError=>e;puts e.class,e.message;end;puts $a.length
             end
             $a=[];seed.each {|v|$a << v};host_freeze_for_take_drop
             puts $a.take(1).length,$a.drop(1).length
             begin;$a.take;rescue ArgumentError=>e;puts e.message;end
             begin;$a.drop(nil);rescue TypeError=>e;puts e.message;end
            end
        """;
        Check(source, "e947490a3ed60b58b516d6d0d93c06911e9436d814eb4f055fee51191bc45ffc", json, optimize, true);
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
        using var query = runtime.PrepareBytecode("puts $a.take(1)==[1],$a.drop(1)==[2]", useJson: json);
        query.Execute(); Assert.Equal("true\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def take(n);[11];end;end"); query.Execute();
        Assert.Equal("false\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def drop(n);[12];end;end"); query.Execute();
        Assert.Equal("false\nfalse\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def take(n);[1];end;def drop(n);[2];end;end;class Array;private :take;private :drop;end"); query.Execute();
        Run("begin;$b.take(0);rescue NoMethodError;puts 'private take';end;begin;$b.drop(0);rescue NoMethodError;puts 'private drop';end");
        Assert.Equal("true\ntrue\nprivate take\nprivate drop\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadonlyBorrowedOwnedFrozenMetadataAndReferences(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string source) { using var c = runtime.PrepareBytecode(source, useJson: json); c.Execute(); }
        Run("class TakeSub < Array;end;$sub=TakeSub;$base=Array;$seed=['x',nil,false];$element=$seed[0]");
        var type = Reference(globals["$seed"]!).GetType();
        var bufferField = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var own in new[] { false, true })
        foreach (var freeze in new[] { false, true })
        {
            object array;
            if (own)
            {
                Run("$a=[];$a.push($element,nil,false,4,5,6,7,8);$a.pop(5)");
                array = Reference(globals["$a"]!);
            }
            else
            {
                array = constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
                globals["$a"] = implicitValue.Invoke(null, [array]);
            }
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
            frozen.SetValue(array, freeze);
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic)
                .Concat(typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic)).ToArray();
            var before = fields.Select(f => f.GetValue(array)).ToArray();
            var buffer = (Array)bufferField.GetValue(array)!;
            var slots = buffer.Cast<object>().ToArray();
            if (own) Assert.True(buffer.Length > 3);
            Run("$t=$a.take(9223372036854775807);$d=$a.drop(0);$e=$a.take(0);$f=$a.drop(9223372036854775807);$g=$a.drop(3);raise 'counts' if $t.length!=3 || $d.length!=3 || $e.length!=0 || $f.length!=0 || $g.length!=0;begin;$t.marker;raise 'metadata';rescue NoMethodError;end");
            var results = new[] { "$t", "$d", "$e", "$f", "$g" }.Select(n => Reference(globals[n]!)).ToArray();
            Assert.Equal(results.Length, results.Distinct(ReferenceEqualityComparer.Instance).Count());
            foreach (var result in results)
            {
                Assert.NotSame(array, result);
                Assert.Same(Reference(globals["$base"]!), type.GetProperty("Class")!.GetValue(result));
                Assert.False((bool)frozen.GetValue(result)!);
                Assert.NotSame(buffer, bufferField.GetValue(result));
            }
            foreach (var name in new[] { "$t", "$d" })
            {
                var resultBuffer = (Array)bufferField.GetValue(Reference(globals[name]!))!;
                for (var i = 0; i < 3; i++) Assert.Equal(buffer.GetValue(i), resultBuffer.GetValue(i));
                Assert.Same(Reference(globals["$element"]!), Reference(resultBuffer.GetValue(0)!));
            }
            Run("$t[0] << '!';$t << 9;$d.clear;$e << 1;$f << 2;$g << 3;raise 'source' if $a.length!=3 || $a.marker!=7");
            Assert.Equal(before, fields.Select(f => f.GetValue(array)).ToArray());
            Assert.Equal(slots, buffer.Cast<object>().ToArray());
            Assert.Same(buffer, bufferField.GetValue(array));
        }
        Run("$a=[];$a << $a;$r=$a.take(1);$s=$a.drop(0)");
        var cycle = Reference(globals["$a"]!);
        foreach (var name in new[] { "$r", "$s" })
            Assert.Same(cycle, Reference(((Array)bufferField.GetValue(Reference(globals[name]!))!).GetValue(0)!));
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayTakeDropTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_take_drop", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
