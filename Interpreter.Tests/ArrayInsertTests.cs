using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayInsertTests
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
             [-9223372036854775808,-10,-9,-5,-4,-3,-2,-1,0,1,2,3,4,8,9,12,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |i|
              [0,1,3].each do |n|
               a=[];seed.each {|v|a << v}
               begin
                if n==0;r=a.insert(i)
                elsif n==1;r=a.insert(i,'v')
                else;r=a.insert(i,nil,false,'v')
                end
                puts 'self',r==a
               rescue IndexError=>e;puts e.class,e.message;end
               puts 'remaining',a.length;a.each {|v|puts v.class,v}
              end
             end
            end
            s='x';a=[s];r=a.insert(0,s,a);s << '!';puts a[0],a[3],r==a,a[1]==a
            """;
        Check(source, "e67b65052d6fe9de6fa43ee3bc1e3778901f1bc36388c9da744e1b0d4c85ab41", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class InsertIndex
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';@n;end
             private :to_int
             def to_i;raise 'to_i';end
             def begin;raise 'begin';end
             def end;raise 'end';end
             def exclude_end?;raise 'exclude';end
            end
            [-9223372036854775808,-4,-3,-1,0,2,9223372036854775807,nil,false,'x',1.5,[],9223372036854775808].each do |n|
             [false,true].each do |objects|
              a=[1,2];begin
               if objects;a.insert(InsertIndex.new(n),7);else;a.insert(InsertIndex.new(n));end
              rescue TypeError,RangeError,IndexError=>e;puts e.class,e.message;end
              puts a.length;a.each {|v|puts v}
             end
            end
            [nil,true,false,'x',Object.new,[],(0..1),9223372036854775808,-9223372036854775809,1.0/0.0,-1.0/0.0,0.0/0.0].each do |i|
             begin;[1,2].insert(i);rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            class Range;def to_int;puts 'range int';1;end;end
            a=[7,8];a.insert(0..1,9);a.each {|v|puts v}
            """;
        Check(source, "e95aa2e1d3104a0b3af56c77e03fd166d01a631a817a109b970cf36fc866f491", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            class InsertMutation
             def initialize(action,n);@action=action;@n=n;end
             def to_int
              puts @action
              if @action=='clear';$a.clear
              elsif @action=='grow';$a.push('c','d')
              elsif @action=='replace';$a.replace(['new'])
              elsif @action=='shift';$a.shift
              elsif @action=='nested';$a.insert(-1,'nested')
              elsif @action=='error';$a.clear;raise 'index exploded'
              end
              @n
             end
             private :to_int
            end
            ['clear','grow','replace','shift','nested','error'].each do |action|
             [-5,-3,-2,-1,0,1,2,4].each do |n|
              [false,true].each do |objects|
               $a=['a','b'];begin
                if objects;$a.insert(InsertMutation.new(action,n),'insert');else;$a.insert(InsertMutation.new(action,n));end
               rescue RuntimeError,IndexError=>e;puts e.class,e.message;end
               puts 'remaining',$a.length;$a.each {|v|puts v}
              end
             end
            end
            """;
        Check(source, "62df6a3ee338bab9c1dbc7288defde4e01fa1e51e31090ff99ea4eb17704f5ff", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ArityRawValuesAndHelpers(bool json, bool optimize)
    {
        const string source = """
            def insert_argument;puts 'argument';Object.new;end
            a=[1,2];begin;a.insert;rescue ArgumentError=>e;puts e.message;end
            class RawInsert
             def to_ary;raise 'to_ary';end
             def to_int;raise 'to_int value';end
             def to_a;raise 'to_a';end
            end
            x=RawInsert.new;nested=[3,4];a.insert(1,x,nested,nil,false);puts a.length,a[1]==x,a[2]==nested
            class << a
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def [];raise 'reader';end
             def []=(*args);raise 'writer';end
             def slice(*args);raise 'slice';end
             def push(*args);raise 'push';end
             def unshift(*args);raise 'unshift';end
             def concat(*args);raise 'concat';end
             def replace(*args);raise 'replace';end
             def inspect;raise 'inspect';end
            end
            puts a.insert(-1,insert_argument,insert_argument)==a
            puts a.insert(1) {raise 'block'}==a
            class Array;def insert(*args);puts 'override';11;end;end
            puts [1].insert(0,7)
            """;
        Check(source, "edfac058bc20bbc079f075bcb19bfa12e98c41d413e65bc5aca9c482ee2d4997", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FreezeInsertIndex
             def initialize(n,action);@n=n;@action=action;end
             def to_int
              puts 'convert'
              if @action=='clear';$a.clear
              elsif @action=='grow';$a.push(7,8)
              end
              host_freeze_for_insert
              raise 'conversion failed' if @action=='error'
              @n
             end
             private :to_int
            end
            [[],[1,2]].each do |seed|
             [-9223372036854775808,-5,-3,-1,0,1,9,9223372036854775807,nil,'x',9223372036854775808].each do |n|
              ['plain','clear','grow','error'].each do |action|
               [false,true].each do |objects|
                $a=[];seed.each {|v|$a << v};begin
                 if objects;$a.insert(FreezeInsertIndex.new(n,action),3);else;$a.insert(FreezeInsertIndex.new(n,action));end
                rescue FrozenError,TypeError,RangeError,RuntimeError,IndexError=>e;puts e.class,e.message;end
                puts $a.length
               end
              end
              $a=[];seed.each {|v|$a << v};host_freeze_for_insert
              begin;$a.insert(FreezeInsertIndex.new(n,'plain'),3);rescue FrozenError,TypeError,RangeError=>e;puts e.class,e.message;end
             end
             $a=[];seed.each {|v|$a << v};host_freeze_for_insert
             begin;$a.insert;rescue ArgumentError=>e;puts e.message;end
             begin;$a.insert(nil);rescue FrozenError=>e;puts e.class,e.message;end
            end
            """;
        Check(source, "99eaa6b4cb7a9990e138a932d4c5ff8c4d4b00db089a24ce0b4f0071ba836f9c", json, optimize, true);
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
        using var query = runtime.PrepareBytecode("puts $a.insert(-1,7).length", useJson: json);
        query.Execute(); Assert.Equal("3\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def insert(*args);[11];end;end"); query.Execute();
        Assert.Equal("1\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def insert(*args);[21,22];end;end;class Array;private :insert;end"); query.Execute();
        Assert.Equal("2\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("begin;$b.insert(0);rescue NoMethodError;puts 'private';end");
        Assert.Equal("private\n", output.ToString());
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
        Run("class InsertSub < Array;end;$sub=InsertSub;$seed=['x',nil,false];$element=$seed[0]");
        var arrayType = Reference(globals["$seed"]!).GetType();
        var bufferField = arrayType.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = arrayType.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var before = borrowed.Cast<object>().ToArray();
        var constructor = arrayType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var index in new[] { -4, -3, -1, 0, 1, 2, 3, 7 })
        {
            var array = (RubyObject)constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
            var fields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var metadata = fields.Select(f => f.GetValue(array)).ToArray();
            Run($"$r=$a.insert({index},$element,$a);raise 'metadata' if $a.class!=InsertSub || $a.marker!=7");
            Assert.Same(array, Reference(globals["$r"]!));
            Assert.Equal(metadata, fields.Select(f => f.GetValue(array)).ToArray());
            Assert.Equal(before, borrowed.Cast<object>().ToArray());
            Assert.NotSame(borrowed, bufferField.GetValue(array)); AssertClearedTail(array);
            var offset = index < 0 ? index + 4 : index;
            Run($"$selected=$a[{offset}];$cycle=$a[{offset+1}]");
            Assert.Same(Reference(globals["$element"]!), Reference(globals["$selected"]!));
            Assert.Same(array, Reference(globals["$cycle"]!));
        }
        foreach (var index in new[] { -4, -1, 0, 1, 3, 7 })
        {
            Run("$a=[];$a.push('a','b','c','d','e','f','g','h');$a.pop(5)");
            var array = Reference(globals["$a"]!); var buffer = (Array)bufferField.GetValue(array)!;
            Assert.True(buffer.Length >= 8);
            Run($"$r=$a.insert({index},$element)");
            Assert.Same(buffer, bufferField.GetValue(array)); AssertClearedTail(array);
        }
        Run("$a=[1,2];$r=$a.insert(-9223372036854775808)");
        var unchanged = Reference(globals["$a"]!); var unchangedBuffer = bufferField.GetValue(unchanged);
        Run("$r=$a.insert(9223372036854775807)");
        Assert.Same(unchanged, Reference(globals["$r"]!)); Assert.Same(unchangedBuffer, bufferField.GetValue(unchanged));
        frozen.SetValue(unchanged, true);
        Run("begin;$a.insert(0);raise 'frozen';rescue FrozenError;end");
        Assert.Same(unchangedBuffer, bufferField.GetValue(unchanged));
        Run("$a=[1];begin;$a.insert(2147483591,2);raise 'bound';rescue IndexError=>e;puts e.message;end");
        Assert.Equal("index 2147483591 too big\n", output.ToString());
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayInsertTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_insert", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
