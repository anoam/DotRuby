using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayFillTests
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
            [[],[1],[1,2,3]].each do |seed|
             a=[];seed.each {|v|a << v};report(a.fill('x'));report(a)
             a=[];seed.each {|v|a << v};report(a.fill {|i|i+10});report(a)
             [nil,-20,-4,-3,-1,0,1,3,5,1.9,-1.9].each do |start|
              a=[];seed.each {|v|a << v};report(a.fill('x',start))
              a=[];seed.each {|v|a << v};report(a.fill(start) {|i|i+10})
              [nil,-3,-1,0,1,3,5,1.9].each do |len|
               a=[];seed.each {|v|a << v};report(a.fill('x',start,len))
               a=[];seed.each {|v|a << v};report(a.fill(start,len) {|i|i+10})
              end
             end
             [(0..1),(1...3),(-1..-1),(-4..2),(5..3),(5...5),(5..5),(..1),(...1),(1..),(1...), (nil..nil)].each do |range|
              a=[];seed.each {|v|a << v};begin;report(a.fill('x',range));rescue RangeError=>e;puts e.class,e.message;end
              a=[];seed.each {|v|a << v};begin;report(a.fill(range) {|i|i+10});rescue RangeError=>e;puts e.class,e.message;end
             end
            end
            s='x';a=[1,2,3];r=a.fill(s);r[0] << '!';puts a[2],s;r << 4;puts a.length
            a=[1,2];r=a.fill(a);puts a[0].length,a[1].length;r << 7;puts a[0].length
            """;
        Check(source, "384cc43a35aae18f6be5e83ea99112aea0120bd5b77a80bd632cf4594ed3f56a", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class FillInt
             def initialize(v);@v=v;end
             def to_int;puts 'int';@v;end
             private :to_int
             def to_i;raise 'to_i';end
            end
            class FillDuck
             def initialize(b,e,x);@b=b;@e=e;@x=x;end
             def begin;puts 'begin';@b;end
             def end;puts 'end';@e;end
             def exclude_end?;puts 'exclude';@x;end
             private :begin
             private :end
             private :exclude_end?
             def to_int;raise 'numeric duck';end
            end
            class FillPartial
             def begin;puts 'partial begin';0;end
             def to_int;puts 'fallback';1;end
             private :begin
             private :to_int
            end
            [nil,true,false,'s',[],Object.new,9223372036854775808,-9223372036854775809,1.0/0.0,-1.0/0.0,0.0/0.0].each do |v|
             begin;a=[1,2,3];a.fill('x',v);puts a==['x','x','x'];rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;a=[1,2,3];a.fill('x',0,v);puts a==['x','x','x'];rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [nil,1,-1,'s',false,[],1.0,9223372036854775808].each do |v|
             begin;a=[1,2,3];a.fill('x',FillInt.new(v));puts a.length,a[0],a[1],a[2];rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [true,false,nil,7].each do |exclude|
             a=[1,2,3];a.fill('x',FillDuck.new(FillInt.new(1),FillInt.new(2),exclude));puts a.length,a[0],a[1],a[2]
            end
            a=[1,2,3];a.fill('x',FillPartial.new);puts a[0],a[1],a[2]
            class Range
             def begin;raise 'range begin';end
             def end;raise 'range end';end
             def exclude_end?;raise 'range exclude';end
             def to_int;puts 'range numeric';1;end
            end
            a=[1,2,3];a.fill('x',0..1);puts a==['x','x',3]
            a=[1,2,3];a.fill('x',0..1,1);puts a==[1,'x',3]
            """;
        Check(source, "b1caeb0607d8596aeaaea8ba0386416311be8db5925600207ed0a86f982421dc", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Selectors(bool json, bool optimize)
    {
        const string source = """
            def report;puts $a.length;$a.each {|v|puts v};end
            class FillMutation
             def initialize(action,n);@action=action;@n=n;end
             def to_int
              puts @action
              if @action=='clear';$a.clear
              elsif @action=='grow';$a.push(7,8,9)
              elsif @action=='replace';$a.replace([8,9])
              elsif @action=='nested';$a.fill(7)
              elsif @action=='error';$a.clear;raise 'conversion error'
              end
              @n
             end
             private :to_int
            end
            class FillRangeMutation
             def initialize(action,b,e);@action=action;@b=b;@e=e;end
             def begin;FillMutation.new(@action,@b);end
             def end;FillMutation.new('grow',@e);end
             def exclude_end?;false;end
            end
            ['clear','grow','replace','nested','error'].each do |action|
             [-4,-1,0,2,5].each do |n|
              $a=[1,2,3];begin;$a.fill('x',FillMutation.new(action,n));rescue RuntimeError=>e;puts e.class,e.message;end;report
              $a=[1,2,3];begin;$a.fill('x',FillMutation.new(action,n),FillMutation.new('replace',2));rescue RuntimeError=>e;puts e.class,e.message;end;report
              $a=[1,2,3];begin;$a.fill('x',FillRangeMutation.new(action,n,-1));rescue RuntimeError,RangeError=>e;puts e.class;end;report
             end
            end
            class FillDuckPhase
             def begin;puts 'begin';$a.clear;-1;end
             def end;puts 'end';$a.push(7,8,9,10);-1;end
             def exclude_end?;puts 'exclude';$a << 11;false;end
            end
            $a=[1,2,3];$a.fill('x',FillDuckPhase.new);report
            """;
        Check(source, "422aa7b8a76b0989bee8050d2339c8931d74ead15a2fe7662843543fef455bb7", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Blocks(bool json, bool optimize)
    {
        const string source = """
            def report;puts $a.length;$a.each {|v|puts v.class,v};end
            ['clear','shrink','replace1','replace6','grow','nested','error','break','next'].each do |action|
             [0,2,5].each do |start|
              $a=[1,2,3];begin
               r=$a.fill(start,3) do |i|
                puts 'yield',i;report
                if i==start
                 if action=='clear';$a.clear
                 elsif action=='shrink';$a.pop(2)
                 elsif action=='replace1';$a.replace([8])
                 elsif action=='replace6';fresh=[];fresh.push(8,9,10,11,12,13);$a.replace(fresh)
                 elsif action=='grow';$a.push(20,21)
                 elsif action=='nested';$a.fill(7)
                 elsif action=='error';$a << 8;raise 'block error'
                 elsif action=='break';break 77
                 elsif action=='next';next 88
                 end
                end
                i+40
               end
               puts 'return',r.class
               if action=='break';puts r;end
              rescue RuntimeError=>e;puts e.class,e.message;end
              puts 'after';report
             end
            end
            """;
        Check(source, "0a0af0731443e5b0cd186330e209c0ea95f178a0355645ade57a4d9c5d7e1ef0", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            def report;puts $a.length;$a.each {|v|puts v.class,v};end
            class FillFreezeInt
             def initialize(n,action);@n=n;@action=action;end
             def to_int
              puts 'convert'
              if @action=='clear';$a.clear;end
              host_freeze_for_fill
              raise 'frozen conversion' if @action=='error'
              @n
             end
             private :to_int
            end
            [[],[1],[1,2,3]].each do |seed|
             [nil,-9223372036854775808,-1,0,1,5,9223372036854775807,'x',9223372036854775808].each do |n|
              ['plain','clear','error'].each do |action|
               $a=[];seed.each {|v|$a << v};begin;$a.fill(7,FillFreezeInt.new(n,action),0);rescue FrozenError,TypeError,RangeError,RuntimeError,ArgumentError=>e;puts e.class,e.message;end;report
              end
              $a=[];seed.each {|v|$a << v};host_freeze_for_fill
              begin;$a.fill(7,0,n);rescue FrozenError,TypeError,RangeError,ArgumentError=>e;puts e.class,e.message;end;report
             end
             $a=[];seed.each {|v|$a << v};host_freeze_for_fill
             begin;$a.fill;rescue ArgumentError=>e;puts e.message;end
             begin;$a.fill(1,2,3) {|i|i};rescue ArgumentError=>e;puts e.message;end
             begin;$a.fill(7,-9..-8);rescue RangeError=>e;puts e.class,e.message;end
            end
            [0,2,4].each do |start|
             $a=[1,2,3];$a.fill(start,3) do |i|
              puts 'yield',i;report
              host_freeze_for_fill
              i+40
             end
             puts 'after';report
            end
            $a=[1,2,3];begin;$a.fill(1,4) {|i|host_freeze_for_fill;raise 'block after freeze'};rescue RuntimeError=>e;puts e.class,e.message;end;report
            """;
        Check(source, "4ada670f1fbe8a5d437e9fcfe8130247a95be4adc2233b57ccbd09b7a63ea593", json, optimize, true);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            def arg;puts 'argument';7;end
            a=[1,2,3]
            begin;a.fill;rescue ArgumentError=>e;puts e.message;end
            begin;a.fill(arg,arg,arg,arg);rescue ArgumentError=>e;puts e.message;end
            begin;a.fill(arg,arg,arg) {|i|i};rescue ArgumentError=>e;puts e.message;end
            class Array
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def [](*args);raise 'read';end
             def []=(*args);raise 'write';end
             def replace(*args);raise 'replace';end
             def push(*args);raise 'push';end
             def map(*args);raise 'map';end
            end
            puts a.fill(7,1,2)==[1,7,7]
            puts a.fill(0..1) {|i|i+10}==[10,11,7]
            class Integer
             def begin;puts 'integer begin';1;end
             def end;puts 'integer end';1;end
             def exclude_end?;puts 'integer exclude';false;end
            end
            puts [1,2,3].fill(7,0)==[1,7,3]
            puts [1,2,3].fill(7,0,2)==[7,7,3]
            puts [1,2,3].fill(0) {|i|i+10}==[1,11,3]
            """;
        Check(source, "661d54c87c3a16d7e086d77e7aa881265249b75a69ff0b263f1f361a4ac8b196", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Bounds(bool json, bool optimize)
    {
        const string source = """
            [-9223372036854775808,9223372036854775807].each do |start|
             [-9223372036854775808,-1,0,1,9223372036854775807].each do |len|
              a=[1,2,3];begin;a.fill(7,start,len);puts a==[1,2,3];rescue ArgumentError=>e;puts e.class,e.message;end
             end
            end
            [(9223372036854775807..9223372036854775807),(0..9223372036854775807),(-9223372036854775808..0)].each do |r|
             begin;[1,2,3].fill(7,r);rescue ArgumentError,RangeError=>e;puts e.class,e.message;end
            end
            """;
        Check(source, "9cae820b30114eb4b69a605ac3df10044cb8a4075d404c4f1db7925ace29897b", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCurrentDefinitionsAndPrivacy(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var c = runtime.PrepareBytecode(source, useJson: json); c.Execute(); }
        Run("$a=[1,2,3]");
        using var query = runtime.PrepareBytecode("puts $a.fill(7)==[7,7,7]", useJson: json);
        query.Execute(); Assert.Equal("true\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def fill(*args);[8];end;end"); query.Execute();
        Assert.Equal("false\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def fill(*args);[7,7,7];end;end;class Array;private :fill;end"); query.Execute();
        Run("begin;[1].fill(7);rescue NoMethodError;puts 'private fill';end");
        Assert.Equal("true\nprivate fill\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedOwnedSpareMetadataCachesAndIdentity(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string source) { using var c = runtime.PrepareBytecode(source, useJson: json); c.Execute(); }
        Run("class FillSub < Array;end;$sub=FillSub;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
        var type = Reference(globals["$seed"]!).GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var owns = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var key = Reference(globals["$key"]!);
        var keyFields = key.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var cache = keyFields.Select(f => f.GetValue(key)).ToArray();
        foreach (var owned in new[] { false, true })
        foreach (var selection in new[] { "0,0", "5,-1", "1,1", "5,0", "4,2", "-9,2" })
        {
            var borrowed = (Array)buffer.GetValue(Reference(globals["$seed"]!))!;
            var externalBefore = borrowed.Cast<object>().ToArray();
            var array = constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            if (owned) Run("$a.push(7,8,9,10,11,12,13,14);$a.pop(8)");
            Run("class << $a;def marker;@tag;end;def seed;@tag=7;end;end;$a.seed");
            var metadataFields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var metadata = metadataFields.Select(f => f.GetValue(array)).ToArray();
            var before = buffer.GetValue(array);
            Run($"$r=$a.fill($key,{selection});raise 'meta' if $a.class!=FillSub || $a.marker!=7");
            Assert.Same(array, Reference(globals["$r"]!));
            if (selection is "0,0" or "5,-1")
            {
                Assert.Same(before, buffer.GetValue(array));
                Assert.Equal(owned, (bool)owns.GetValue(array)!);
                Run("raise 'noop' if $a!=[$key,nil,false]");
            }
            else
            {
                Assert.True((bool)owns.GetValue(array)!);
                if (!owned) Assert.NotSame(before, buffer.GetValue(array));
                var expected = selection switch {
                    "1,1" => "[$key,$key,false]", "5,0" => "[$key,nil,false,nil,nil]",
                    "4,2" => "[$key,nil,false,nil,$key,$key]", _ => "[$key,$key,false]" };
                Run($"raise 'contents' if $a!={expected}");
            }
            Assert.Equal(externalBefore, borrowed.Cast<object>().ToArray());
            var after = (Array)buffer.GetValue(array)!;
            var count = (int)type.GetProperty("Count")!.GetValue(array)!;
            for (var i = count; i < after.Length; i++) Assert.True((bool)after.GetValue(i)!.GetType().GetProperty("IsUnset")!.GetValue(after.GetValue(i))!);
            Assert.Equal(metadata, metadataFields.Select(f => f.GetValue(array)).ToArray());
            Assert.Equal(cache, keyFields.Select(f => f.GetValue(key)).ToArray());
        }
        Run("$a=[1,2,3];$r=$a.fill($key);$x=$a[0];$y=$a[2]");
        Assert.Same(Reference(globals["$a"]!), Reference(globals["$r"]!));
        Assert.Same(key, Reference(globals["$x"]!)); Assert.Same(key, Reference(globals["$y"]!));
        // Native ARY_SET can mutate a replacement source shared by rb_ary_replace.
        // Managed replacement keeps source isolation; this row asserts that
        // intentional ownership boundary rather than native physical sharing.
        Run("$source=[];$source.push(8,9,10,11,12,13);$a=[1,2,3];$a.fill {|i|$a.replace($source) if i==0;i+40};raise 'receiver' if $a!=[40,41,42,11,12,13];raise 'source isolation' if $source!=[8,9,10,11,12,13]");
        Run("$r=$a.fill($a);$x=$a[1]"); Assert.Same(Reference(globals["$a"]!), Reference(globals["$x"]!));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ExplicitManagedAllocationCeiling(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        var source = $"""
            a=[1,2,3]
            begin;a.fill(7,{Array.MaxLength},0);rescue ArgumentError=>e;puts e.message;end
            begin;a.fill(7,0,{(long)Array.MaxLength + 1});rescue ArgumentError=>e;puts e.message;end
            begin;a.fill(7,1,{Array.MaxLength});rescue ArgumentError=>e;puts e.message;end
            begin;a.fill(7,{Array.MaxLength}..{Array.MaxLength});rescue ArgumentError=>e;puts e.message;end
            puts a.fill(7,9223372036854775807,-1)==[1,2,3]
            puts a.fill(7,{Array.MaxLength},-1)==[1,2,3]
            """;
        using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute();
        Assert.Equal("argument too big\nargument too big\nargument too big\nargument too big\ntrue\ntrue\n", output.ToString());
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayFillTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_fill", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
