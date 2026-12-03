using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayRotateTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.class,a.length;a.each {|v|puts v.class,v};end
            [[],[nil],[false],[1],[1,2],[1,'x',nil,false],[1,2,3,4,5,6,7]].each do |seed|
             [-9223372036854775808,-9223372036854775807,-99,-8,-7,-4,-3,-2,-1,0,1,2,3,4,7,8,99,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |n|
              a=[];seed.each {|v|a << v};r=a.rotate(n) {raise 'block'};report(r);report(a);r << 9;puts a.length,r.length
              a=[];seed.each {|v|a << v};r=a.rotate!(n) {raise 'block'};report(r);r << 9;report(a)
             end
             a=[];seed.each {|v|a << v};report(a.rotate);report(a.rotate!);report(a)
            end
            s='x';a=[s,7,s];b=a.rotate;b[1] << '!';puts a[0],a[2],b[2];b[0]=8;puts a[1],b[0]
            a=[1];a << a;b=a.rotate;puts b[0].length,b[1];b << 8;puts a.length,b.length;a.rotate!;puts a[0].length,a[1]
            a=[];a.push(1,2,3,4,5,6,7);a.pop(4);report(a.rotate(-1));report(a.rotate!(2));report(a)
            """;
        Check(source, "ac281984aa04b577f9253a61d06b061174008f1059df159583ab9ae4eec02775", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class RotateCount
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';@n;end
             private :to_int
             def to_i;raise 'to_i';end
            end
            [[],[1],[1,2,3]].each do |a|
             [nil,true,false,'x',Object.new,[],(0..1),9223372036854775808,-9223372036854775809,1.0/0.0,-1.0/0.0,0.0/0.0].each do |n|
              begin;a.rotate(n);rescue TypeError,RangeError=>e;puts e.class,e.message;end
              begin;a.rotate!(n);rescue TypeError,RangeError=>e;puts e.class,e.message;end
             end
             [-9223372036854775808,-1,0,2,9223372036854775807,nil,false,'x',1.5,[],9223372036854775808].each do |n|
              begin;puts a.rotate(RotateCount.new(n))==a;rescue TypeError,RangeError=>e;puts e.class,e.message;end
              begin;puts a.rotate!(RotateCount.new(n))==a;rescue TypeError,RangeError=>e;puts e.class,e.message;end
             end
            end
            class Range;def to_int;puts 'range int';1;end;end
            puts [7,8].rotate(0..1)==[8,7]
            """;
        Check(source, "4f9df1cf64c973bbd17e1c73a9feb57c293235f011812f0b6b0b6cdcdd13d842", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            class RotateMutation
             def initialize(action,n);@action=action;@n=n;end
             def to_int
              puts @action
              if @action=='clear';$a.clear
              elsif @action=='grow';$a.push('c','d','e')
              elsif @action=='replace';$a.replace(['new'])
              elsif @action=='shift';$a.shift
              elsif @action=='nested';$a.rotate!(-1)
              elsif @action=='error';$a.clear;raise 'count exploded'
              end
              @n
             end
             private :to_int
            end
            ['clear','grow','replace','shift','nested','error'].each do |action|
             [-9223372036854775808,-5,-1,0,1,2,4,9223372036854775807].each do |n|
              [false,true].each do |bang|
               $a=['a','b'];begin
                if bang;r=$a.rotate!(RotateMutation.new(action,n));else;r=$a.rotate(RotateMutation.new(action,n));end
                puts r.length;r.each {|v|puts v}
               rescue RuntimeError=>e;puts e.class,e.message;end
               puts 'remaining',$a.length;$a.each {|v|puts v}
              end
             end
            end
            """;
        Check(source, "78c04e99debb258e54f612ab7ecd96287d1b41410d1802516547cfbacc9f1b2d", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            def rotate_argument;puts 'argument';Object.new;end
            a=[1,2,3]
            begin;a.rotate(rotate_argument,rotate_argument);rescue ArgumentError=>e;puts e.message;end
            begin;a.rotate!(rotate_argument,rotate_argument);rescue ArgumentError=>e;puts e.message;end
            class << a
             def length;raise 'length';end
             def size;raise 'size';end
             def each;raise 'each';end
             def [];raise 'reader';end
             def []=(*args);raise 'writer';end
             def to_ary;raise 'to_ary';end
             def dup;raise 'dup';end
             def replace(*args);raise 'replace';end
             def reverse;raise 'reverse';end
             def reverse!;raise 'reverse bang';end
             def push(*args);raise 'push';end
             def shift(*args);raise 'shift';end
            end
            puts a.rotate==[2,3,1],a.rotate! ==[2,3,1]
            class RotateElement
             def ==(other);raise 'element equality';end
             def to_ary;raise 'element to_ary';end
             def to_int;raise 'element to_int';end
            end
            a=[RotateElement.new,RotateElement.new];a.rotate;a.rotate!;puts 'elements untouched'
            class Array;def rotate!(*args);raise 'opposite bang';end;end
            puts [1,2].rotate==[2,1]
            """;
        Check(source, "301dfd0b5ba8df95a6c441bdba251d3b66f89a9f68384dd19bf691600c25b2a1", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void HelpersReverse(bool json, bool optimize)
    {
        const string source = """
            class Array;def rotate(*args);raise 'opposite plain';end;end
            puts [1,2].rotate! ==[2,1]
            """;
        Check(source, "a17fcf0a2f50e2d495e4f90ce263410edc183add6c62699a2facbccf60410f74", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FrozenRotateCount
             def initialize(n,action);@n=n;@action=action;end
             def to_int
              puts 'convert'
              if @action=='clear';$a.clear
              elsif @action=='grow';$a.push(7,8)
              end
              host_freeze_for_rotate
              raise 'conversion failed' if @action=='error'
              @n
             end
             private :to_int
            end
            [[],[1],[1,2]].each do |seed|
             [-9223372036854775808,-1,0,1,2,9,9223372036854775807,nil,'x',9223372036854775808].each do |n|
              ['plain','clear','grow','error'].each do |action|
               [false,true].each do |bang|
                $a=[];seed.each {|v|$a << v};begin
                 if bang;r=$a.rotate!(FrozenRotateCount.new(n,action));else;r=$a.rotate(FrozenRotateCount.new(n,action));end
                 puts r.length;r.each {|v|puts v}
                rescue FrozenError,TypeError,RangeError,RuntimeError=>e;puts e.class,e.message;end
                puts 'remaining',$a.length;$a.each {|v|puts v}
               end
              end
              $a=[];seed.each {|v|$a << v};host_freeze_for_rotate
              begin;$a.rotate!(FrozenRotateCount.new(n,'plain'));rescue FrozenError,TypeError,RangeError=>e;puts e.class,e.message;end
             end
             $a=[];seed.each {|v|$a << v};host_freeze_for_rotate
             begin;$a.rotate!(1,2);rescue ArgumentError=>e;puts e.message;end
             begin;$a.rotate!;rescue FrozenError=>e;puts e.class,e.message;end
             $r=$a.rotate;$r << 7;puts $a.length,$r.length
            end
            """;
        Check(source, "dc21710efcb2524859b490847b12f62f087f1bd5604cde1e25879ff923c9f796", json, optimize, true);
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
        void Run(string src) { using var c = runtime.PrepareBytecode(src, useJson: json); c.Execute(); }
        Run("$a=[1,2,3];$b=[1,2,3]");
        using var query = runtime.PrepareBytecode("puts $a.rotate==[2,3,1],$b.rotate! ==[2,3,1]", useJson: json);
        query.Execute(); Assert.Equal("true\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def rotate(*args);[11];end;end;$b=[1,2,3]"); query.Execute();
        Assert.Equal("false\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def rotate!(*args);[12];end;end"); query.Execute();
        Assert.Equal("false\nfalse\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def rotate(*args);[2,3,1];end;end;class << $b;def rotate!(*args);[2,3,1];end;end;class Array;private :rotate;private :rotate!;end"); query.Execute();
        Run("begin;[1].rotate;rescue NoMethodError;puts 'private rotate';end;begin;[1].rotate!;rescue NoMethodError;puts 'private bang';end");
        Assert.Equal("true\ntrue\nprivate rotate\nprivate bang\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedOwnedSpareMetadataIdentityAndCache(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string src) { using var c = runtime.PrepareBytecode(src, useJson: json); c.Execute(); }
        Run("class RotateSub < Array;end;$sub=RotateSub;$base=Array;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
        var type = Reference(globals["$seed"]!).GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var owns = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var key = Reference(globals["$key"]!);
        var keyFields = key.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var keyBefore = keyFields.Select(f => f.GetValue(key)).ToArray();
        foreach (var owned in new[] { false, true })
        foreach (var shift in new long[] { long.MinValue, -4, -1, 0, 1, 2, 3, long.MaxValue })
        {
            var borrowed = (Array)buffer.GetValue(Reference(globals["$seed"]!))!;
            var borrowedBefore = borrowed.Cast<object>().ToArray();
            var array = constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            if (owned) Run("$a.push(7,8,9,10,11,12,13,14);$a.pop(8)");
            Run("class << $a;def marker;@tag;end;def seed;@tag=7;end;end;$a.seed");
            var metadataFields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var metadata = metadataFields.Select(f => f.GetValue(array)).ToArray();
            var sourceBuffer = (Array)buffer.GetValue(array)!;
            var sourceBefore = sourceBuffer.Cast<object>().ToArray();
            frozen.SetValue(array, true);
            Run($"$r=$a.rotate({shift});raise 'readonly' if $a!=[$key,nil,false];raise 'class' if $r.class!=Array;begin;$r.marker;raise 'metadata copied';rescue NoMethodError;end");
            var result = Reference(globals["$r"]!);
            Assert.NotSame(array, result); Assert.False((bool)frozen.GetValue(result)!);
            var offset = (int)(shift % 3); if (offset < 0) offset += 3;
            var resultBuffer = (Array)buffer.GetValue(result)!;
            Assert.Equal(3, resultBuffer.Length);
            for (var i = 0; i < 3; i++) Assert.Equal(sourceBefore[(offset + i) % 3], resultBuffer.GetValue(i));
            Assert.Same(key, Reference(resultBuffer.GetValue((3 - offset) % 3)!));
            Assert.Same(sourceBuffer, buffer.GetValue(array)); Assert.Equal(sourceBefore, sourceBuffer.Cast<object>().ToArray());
            Run("$r << 99;raise 'freshness' if $a.length!=3");
            frozen.SetValue(array, false);
            Run($"$r=$a.rotate!({shift});raise 'meta' if $a.class!=RotateSub || $a.marker!=7");
            Assert.Same(array, Reference(globals["$r"]!));
            if (owned || offset == 0) Assert.Same(sourceBuffer, buffer.GetValue(array));
            else Assert.NotSame(sourceBuffer, buffer.GetValue(array));
            if (!owned && offset == 0) Assert.False((bool)owns.GetValue(array)!);
            var after = (Array)buffer.GetValue(array)!;
            for (var i = 0; i < 3; i++) Assert.Equal(sourceBefore[(offset + i) % 3], after.GetValue(i));
            for (var i = 3; i < after.Length; i++) Assert.True((bool)after.GetValue(i)!.GetType().GetProperty("IsUnset")!.GetValue(after.GetValue(i))!);
            Assert.Equal(borrowedBefore, borrowed.Cast<object>().ToArray());
            Assert.Equal(metadata, metadataFields.Select(f => f.GetValue(array)).ToArray());
        }
        foreach (var seed in new[] { "[]", "[1]" })
        {
            Run($"$a={seed}"); var array = Reference(globals["$a"]!); var before = buffer.GetValue(array);
            Run("$r=$a.rotate!(-9223372036854775808)"); Assert.Same(array, Reference(globals["$r"]!)); Assert.Same(before, buffer.GetValue(array));
            Run("$r=$a.rotate(0)"); Assert.NotSame(array, Reference(globals["$r"]!));
        }
        Run("$a=[$key];$a << $a;$r=$a.rotate;$x=$r[0];$y=$r[1]");
        Assert.Same(Reference(globals["$a"]!), Reference(globals["$x"]!)); Assert.Same(key, Reference(globals["$y"]!));
        Run("$r=$a.rotate!;$x=$a[0]"); Assert.Same(Reference(globals["$a"]!), Reference(globals["$r"]!)); Assert.Same(Reference(globals["$a"]!), Reference(globals["$x"]!));
        Assert.Equal(keyBefore, keyFields.Select(f => f.GetValue(key)).ToArray());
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayRotateTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_rotate", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
