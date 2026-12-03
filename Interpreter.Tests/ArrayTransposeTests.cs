using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayTransposeTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts 'result',a.length;a.each {|row|puts row.length;row.each {|v|puts v}};end
            class TransposeMutation
             def initialize(action,row);@action=action;@row=row;end
             def to_ary
              puts @action
              if @action=='grow';$a.push([7,8],[9,10])
              elsif @action=='clear';$a.clear
              elsif @action=='replace';$a.replace([[7,8],[9,10]])
              elsif @action=='shift';$a.shift
              elsif @action=='future';$a[1]=[11,12]
              elsif @action=='nested';report([[4,5],[6,7]].transpose);$a[1]=[11,12]
              elsif @action=='width';@row << 99
              elsif @action=='prior';$a[0].clear
              elsif @action=='error';$a.clear;raise 'row exploded'
              end
              @row
             end
             private :to_ary
            end
            ['grow','clear','replace','shift','future','nested','width','error'].each do |action|
             $a=[TransposeMutation.new(action,[1,2]),[3,4]]
             begin;report($a.transpose);rescue TypeError,IndexError,RuntimeError=>e;puts e.class,e.message;end
             puts 'remaining',$a.length
            end
            $a=[[1,2],TransposeMutation.new('prior',[3,4])];report($a.transpose);puts $a[0].length
            $a=[TransposeMutation.new('grow',[]),[]];report($a.transpose);puts $a.length
            class NilClass;def to_ary;puts 'nil row';[21,22];end;end
            $a=[TransposeMutation.new('clear',[1,2]),[3,4]];report($a.transpose);puts $a.length
            """;
        Check(source, "f03ae49a1702e7f4a79b8e9f2e2ea4a9f96cbaf027f50226fcf200a6b4141d9a", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class TransposeRow
             def initialize(v);@v=v;end
             def to_ary;puts 'to_ary';@v;end
             private :to_ary
             def to_a;raise 'to_a';end
            end
            [nil,true,false,1,1.5,'x',:x,{},(0..1),Object.new].each do |v|
             begin;[v].transpose;rescue TypeError=>e;puts e.class,e.message;end
             begin;[TransposeRow.new(v)].transpose;rescue TypeError=>e;puts e.class,e.message;end
            end
            puts [TransposeRow.new([1,2]),TransposeRow.new([3,4])].transpose==[[1,3],[2,4]]
            class BadTransposeRow
             def to_ary;puts 'bad row';raise 'conversion exploded';end
            end
            begin;[[1],[2,3],BadTransposeRow.new].transpose;rescue IndexError=>e;puts e.class,e.message;end
            begin;[[],BadTransposeRow.new].transpose;rescue RuntimeError=>e;puts e.class,e.message;end
            begin;[TransposeRow.new([1])].transpose(TransposeRow.new([]));rescue ArgumentError=>e;puts e.message;end
            begin;[].transpose(1,2);rescue ArgumentError=>e;puts e.message;end
            """;
        Check(source, "d9164580231db1d42940e7f545e24376ad79ad0b17c184dd16eca724f08753ae", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FrozenTransposeRow
             def initialize(action);@action=action;end
             def to_ary
              puts @action
              $a.push([7,8]) if @action=='grow'
              host_freeze_for_transpose
              raise 'frozen conversion error' if @action=='error'
              [1,2]
             end
             private :to_ary
            end
            ['plain','grow','error'].each do |action|
             $a=[FrozenTransposeRow.new(action),[3,4]]
             begin;r=$a.transpose;r << [];puts r.length,r[0].length,r[0][0],r[0][1];rescue RuntimeError=>e;puts e.class,e.message;end
             puts $a.length
            end
            [[],[[]],[[1,2],[3,4]]].each do |seed|
             $a=seed;host_freeze_for_transpose;r=$a.transpose;r << [];puts $a.length,r.length
             begin;$a.transpose(1);rescue ArgumentError=>e;puts e.message;end
            end
            """;
        Check(source, "3ec7f027daee15473ab2fb62a3e84d81672fa852981262f4b8696abcc2316b75", json, optimize, true);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            def transpose_argument;puts 'argument';[1];end
            begin;[].transpose(transpose_argument);rescue ArgumentError=>e;puts e.message;end
            row=[1,2];a=[row,row]
            class << a
             def length;raise 'length';end
             def size;raise 'size';end
             def each;raise 'each';end
             def [];raise 'reader';end
             def to_ary;raise 'outer to_ary';end
             def dup;raise 'dup';end
             def push(*args);raise 'push';end
             def []=(*args);raise 'writer';end
            end
            class << row
             def length;raise 'row length';end
             def size;raise 'row size';end
             def each;raise 'row each';end
             def [];raise 'row reader';end
             def to_ary;raise 'row to_ary';end
            end
            puts a.transpose==[[1,1],[2,2]]
            e=[];class << e;def dup;raise 'empty dup';end;end;puts e.transpose==[]
            class TransposeElement
             def to_ary;raise 'element conversion';end
             def ==(other);raise 'element equality';end
            end
            a=[[TransposeElement.new]];puts a.transpose.length
            """;
        Check(source, "cd851a0c3269626034ead53fc827e46d97aae71a80ed914a73e2e7cc2e811961", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(a);puts a.class,a.length;a.each {|row|puts row.class,row.length;row.each {|v|puts v.class,v}};end
            [[],[[]],[[],[]],[[1]],[[1,2]],[[1],[2],[3]],[[1,2],[3,4]],[[nil,false,'x'],[true,7,'y']],[[1],[2,3]],[[1,2],[]],[[],[1]]].each do |a|
             begin;r=a.transpose {raise 'block'};report(r);report(a);r << [9];puts a.length,r.length
             rescue IndexError=>e;puts e.class,e.message;end
            end
            s='x';row=[s,s];a=[row,row];r=a.transpose;r[0][0] << '!';puts s,r[1][1];r[0] << 9;puts r[1].length,row.length,a.length
            row=[];row << row;r=[row,row].transpose;puts r[0][0].length,r[0][1].length;r[0][0] << 7;puts r[0][1].length
            row=[7,8,9];row.pop;row.push(10,11,12);row.pop(3);a=[row,row];a.push([],[]);a.pop(2);report(a.transpose)
            """;
        Check(source, "2a0ef8708f5f5bc57471eb5ad56570e57a575352be34d2005e604c412c0abaac", json, optimize, false);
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
        Run("$a=[[1,2],[3,4]]");
        using var query = runtime.PrepareBytecode("puts $a.transpose==[[1,3],[2,4]]", useJson: json);
        query.Execute(); Assert.Equal("true\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def transpose;[7];end;end"); query.Execute();
        Assert.Equal("false\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def transpose;[[1,3],[2,4]];end;end;class Array;private :transpose;end"); query.Execute();
        Run("begin;[].transpose;rescue NoMethodError;puts 'private';end");
        Assert.Equal("true\nprivate\n", output.ToString());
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
        Run("class TransposeSub < Array;end;$sub=TransposeSub;$key='é';$key.valid_encoding?;$key.ascii_only?;$rowSeed=[$key,nil,false];$outerSeed=[$rowSeed,$rowSeed];$emptySeed=[]");
        var type = Reference(globals["$rowSeed"]!).GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var owns = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$rowSeed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        var metadataFields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var key = Reference(globals["$key"]!);
        var keyFields = key.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var keyBefore = keyFields.Select(f => f.GetValue(key)).ToArray();
        foreach (var owned in new[] { false, true })
        foreach (var empty in new[] { false, true })
        {
            var seedBuffer = (Array)buffer.GetValue(Reference(globals[empty ? "$emptySeed" : "$rowSeed"]!))!;
            var seedBefore = seedBuffer.Cast<object>().ToArray();
            var row = constructor.Invoke([Reference(globals["$sub"]!), seedBuffer]);
            globals["$row"] = implicitValue.Invoke(null, [row]);
            Run("$temp=[$row,$row]");
            var outerBuffer = (Array)buffer.GetValue(Reference(globals[empty ? "$emptySeed" : "$temp"]!))!;
            var outerBefore = outerBuffer.Cast<object>().ToArray();
            var outer = constructor.Invoke([Reference(globals["$sub"]!), outerBuffer]);
            globals["$a"] = implicitValue.Invoke(null, [outer]);
            if (owned) Run("$a.push(1,2,3,4,5,6);$a.pop(6);$row.push(1,2,3,4,5,6);$row.pop(6)");
            Run("class << $a;def marker;@tag;end;def seed;@tag=7;end;end;$a.seed;class << $row;def marker;@tag;end;def seed;@tag=8;end;end;$row.seed");
            var records = new[] { outer, row }.Select(a => (Object:a, Buffer:(Array)buffer.GetValue(a)!, Owns:owns.GetValue(a), Metadata:metadataFields.Select(f => f.GetValue(a)).ToArray())).ToArray();
            var slots = records.Select(r => r.Buffer.Cast<object>().ToArray()).ToArray();
            frozen.SetValue(outer, true); frozen.SetValue(row, true);
            Run("$r=$a.transpose;raise 'class' if $r.class!=Array;begin;$r.marker;raise 'metadata copied';rescue NoMethodError;end");
            var result = Reference(globals["$r"]!);
            Assert.NotSame(outer, result); Assert.False((bool)frozen.GetValue(result)!);
            if (!empty)
            {
                Run("$c0=$r[0];$c1=$r[1];$c2=$r[2];$x=$c0[0];$y=$c0[1];raise 'column class' if $c0.class!=Array || $c1.class!=Array;begin;$c0.marker;raise 'column metadata';rescue NoMethodError;end");
                Assert.Same(key, Reference(globals["$x"]!)); Assert.Same(key, Reference(globals["$y"]!));
                var columns = new[] { "$c0", "$c1", "$c2" }.Select(n => Reference(globals[n]!)).ToArray();
                Assert.NotSame(columns[0], columns[1]); Assert.NotSame(columns[0], columns[2]);
                foreach (var column in columns) { Assert.NotSame(row, column); Assert.NotSame(outer, column); Assert.False((bool)frozen.GetValue(column)!); Assert.Equal(2, ((Array)buffer.GetValue(column)!).Length); }
                Run("$c0 << 9;raise 'column alias' if $c1.length!=2 || $row.length!=3");
            }
            Run("$r << [];raise 'source size' if $a.length!=" + (empty ? "0" : "2"));
            for (var i = 0; i < records.Length; i++)
            {
                var record = records[i]; Assert.Same(record.Buffer, buffer.GetValue(record.Object)); Assert.Equal(record.Owns, owns.GetValue(record.Object));
                Assert.Equal(slots[i], record.Buffer.Cast<object>().ToArray()); Assert.Equal(record.Metadata, metadataFields.Select(f => f.GetValue(record.Object)).ToArray());
                Assert.True((bool)frozen.GetValue(record.Object)!);
            }
            Assert.Equal(seedBefore, seedBuffer.Cast<object>().ToArray()); Assert.Equal(outerBefore, outerBuffer.Cast<object>().ToArray());
        }
        Run("$row=[];$row << $row;$a=[$row,$row];$r=$a.transpose;$x=$r[0][0];$y=$r[0][1]");
        Assert.Same(Reference(globals["$row"]!), Reference(globals["$x"]!)); Assert.Same(Reference(globals["$x"]!), Reference(globals["$y"]!));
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayTransposeTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_transpose", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
