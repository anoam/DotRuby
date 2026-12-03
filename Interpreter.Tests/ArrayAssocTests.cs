using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayAssocTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(r);if r==nil;puts 'nil';else;puts r.length,r[0],r[1];end;end
            [[],[nil,false,1,[],[1],[1,2],[1,2,3],[2,1],[nil,false]]].each do |a|
             [nil,false,0,1,2,3].each do |k|
              report(a.assoc(k) {raise 'block'});report(a.rassoc(k) {raise 'block'})
             end
            end
            begin;[].assoc;rescue ArgumentError=>e;puts e.message;end
            begin;[].rassoc;rescue ArgumentError=>e;puts e.message;end
            begin;[].assoc(1,2);rescue ArgumentError=>e;puts e.message;end
            begin;[].rassoc(1,2);rescue ArgumentError=>e;puts e.message;end
            s='x';row=[s,s];a=[row,row];a.assoc('x') << 'added';puts row.length,a.rassoc('x').length
            """;
        Check(source, "ccec336b80c535f801d21433f8e5c1f813172493af7eb90bd81ef5f011c94fc2", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class Conversion
             def initialize(kind);@kind=kind;end
             def to_ary;puts @kind;if @kind==0;nil;elsif @kind==1;[];elsif @kind==2;[7];elsif @kind==3;$row;else;false;end;end
             private :to_ary
            end
            [0,1,2,3,4].each do |kind|
             $row=[7,8];c=Conversion.new(kind)
             begin;r=[c].assoc(7);puts r==nil;if r!=nil;r << 9;end;puts $row.length;rescue TypeError=>e;puts e.message;end
             begin;r=[c].rassoc(8);puts r==nil;if r!=nil;r << 9;end;puts $row.length;rescue TypeError=>e;puts e.message;end
            end
            class Array
             def to_ary;raise 'actual conversion';end
            end
            puts [[7,8]].assoc(7)==[7,8],[[7,8]].rassoc(8)==[7,8]
            """;
        Check(source, "fcf5950fab2b9ea9f7b5655c05b2d625fca6089a87b714520db1e2c6b9f13a21", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Equality(bool json, bool optimize)
    {
        const string source = """
            class Field
             def initialize(result);@result=result;end
             def ==(other);puts 'left';@result;end
             private :==
            end
            class Needle
             def ==(other);raise 'wrong direction';end
            end
            [nil,false,0,'',[],true].each do |result|
             f=Field.new(result);n=Needle.new;puts [[f,0]].assoc(n)==nil,[[0,f]].rassoc(n)==nil
            end
            f=Field.new(false);puts [[f,f]].assoc(f).length,[[f,f]].rassoc(f).length
            class Float
             def ==(other);puts 'float equality';false;end
             private :==
            end
            [0.0,-0.0,1.25,1e300].each do |f|
             puts [[f,f]].assoc(f)==nil,[[f,f]].rassoc(f)==nil
            end
            puts [[1.25,1.25]].assoc(1.25).length,[[1.25,1.25]].rassoc(1.25).length
            puts [[-0.0,-0.0]].assoc(-0.0)==nil,[[-0.0,-0.0]].rassoc(-0.0)==nil
            """;
        Check(source, "5ea1f30171f0cb24aac854eefe9d96899b1796d028a23a45aefa0cbb363782fd", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            class Callback
             def initialize(action,result);@action=action;@result=result;end
             def ==(other)
              puts @action
              if @action=='clear';$a.clear
              elsif @action=='grow';$a << [7,7]
              elsif @action=='replace';$a.replace([[7,7]])
              elsif @action=='shift';$a.shift
              elsif @action=='row';$row.clear
              elsif @action=='error';$a << [8,8];raise 'equality error'
              elsif @action=='reenter';puts $a.assoc(99)==nil,$a.rassoc(99)==nil
              end
              @result
             end
             private :==
            end
            ['clear','grow','replace','shift','row','error'].each do |action|
             [false,0].each do |result|
              [false,true].each do |reverse|
               p=Callback.new(action,result);$row=[p,p];$a=[$row,[2,2]]
               begin;if reverse;r=$a.rassoc(7);else;r=$a.assoc(7);end;puts r==nil;if r!=nil;r << 9;end;rescue RuntimeError=>e;puts e.message;end
               puts $a.length,$row.length
              end
             end
            end
            class Converter
             def to_ary;puts 'convert';$a << [7,7];[1,1];end
            end
            $a=[Converter.new];puts $a.assoc(7).length,$a.length
            $a=[Converter.new];puts $a.rassoc(7).length,$a.length
            class ShrinkConverter
             def to_ary;$a.clear;$row;end
            end
            $row=[7,7];$a=[ShrinkConverter.new];r=$a.assoc(7);r << 8;puts $a.length,$row.length
            $row=[7,7];$a=[ShrinkConverter.new];r=$a.rassoc(7);r << 8;puts $a.length,$row.length
            class Reentry
             def to_ary;puts [[7,7]].assoc(7).length,[[7,7]].rassoc(7).length;[7,7];end
            end
            puts [Reentry.new].assoc(7).length,[Reentry.new].rassoc(7).length
            class ReentrantField
             def ==(other)
              if !@busy;@busy=true;puts $a.assoc(99)==nil,$a.rassoc(99)==nil;@busy=false;end
              false
             end
            end
            p=ReentrantField.new;$a=[[p,p],[7,7]];puts $a.assoc(7).length,$a.rassoc(7).length
            class LateField
             def ==(other);raise 'old equality';end
            end
            class EarlyField
             def ==(other);class << $later;def ==(other);puts 'late equality';true;end;end;false;end
            end
            $later=LateField.new;puts [[EarlyField.new,EarlyField.new],[$later,$later]].assoc(7).length
            $later=LateField.new;puts [[EarlyField.new,EarlyField.new],[$later,$later]].rassoc(7).length
            class ConversionError
             def to_ary;$a << [8,8];raise 'conversion error';end
            end
            $a=[ConversionError.new];begin;$a.assoc(7);rescue RuntimeError=>e;puts e.message,$a.length;end
            $a=[ConversionError.new];begin;$a.rassoc(7);rescue RuntimeError=>e;puts e.message,$a.length;end
            """;
        Check(source, "d0a3f907396ee9ef579407d0df6edbc683ced6e9f740c303cb23fbcd8f0511ce", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FreezeConversion
             def to_ary;host_freeze_for_assoc;[7,7];end
            end
            class FreezeField
             def ==(other);host_freeze_for_assoc;0;end
             private :==
            end
            $a=[[7,7]];host_freeze_for_assoc;puts $a.assoc(7).length,$a.rassoc(7).length,$a.assoc(0)==nil,$a.rassoc(0)==nil
            $a=[FreezeConversion.new];puts $a.assoc(7).length
            $a=[FreezeConversion.new];puts $a.rassoc(7).length
            $a=[[FreezeField.new,FreezeField.new]];puts $a.assoc(7).length
            $a=[[FreezeField.new,FreezeField.new]];puts $a.rassoc(7).length
            """;
        Check(source, "855ca3e31e8b40e128dde192435d90815b7d2ccb3f7a0feafc508e5ce0a7b936", json, optimize, true);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            class Array
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def [];raise 'reader';end
             def first;raise 'first';end
             def last;raise 'last';end
             def to_ary;raise 'to_ary';end
             def include?(x);raise 'include';end
             def index(x);raise 'index';end
             def find;raise 'find';end
             def reverse;raise 'reverse';end
            end
            puts [[7,8]].assoc(7)==[7,8],[[7,8]].rassoc(8)==[7,8]
            class Array
             def rassoc(x);raise 'counterpart';end
            end
            puts [[7,8]].assoc(7)==[7,8]
            class Array
             def assoc(x);raise 'counterpart';end
            end
            """;
        Check(source, "36768a89e8faf166700f48bc8df99361609e43956dd7d2bffebde9439ea5033c", json, optimize, false);
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void HelpersReverse(bool json, bool optimize)
    {
        const string source = """
            class Array
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def [];raise 'reader';end
             def first;raise 'first';end
             def last;raise 'last';end
             def to_ary;raise 'to_ary';end
             def include?(x);raise 'include';end
             def index(x);raise 'index';end
             def find;raise 'find';end
             def reverse;raise 'reverse';end
            end
            puts [[7,8]].assoc(7)==[7,8],[[7,8]].rassoc(8)==[7,8]
            class Array
             def assoc(x);raise 'counterpart';end
            end
            puts [[7,8]].rassoc(8)==[7,8]
            """;
        Check(source, "36768a89e8faf166700f48bc8df99361609e43956dd7d2bffebde9439ea5033c", json, optimize, false);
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
        Run("$a=[[7,8]];$b=[[7,8]]");
        using var query = runtime.PrepareBytecode("puts $a.assoc(7)==[7,8],$a.rassoc(8)==[7,8]", useJson: json);
        query.Execute(); Assert.Equal("true\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def assoc(x);[11];end;end"); query.Execute();
        Assert.Equal("false\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def rassoc(x);[12];end;end"); query.Execute();
        Assert.Equal("false\nfalse\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def assoc(x);[7,8];end;def rassoc(x);[7,8];end;end;class Array;private :assoc;private :rassoc;end"); query.Execute();
        Run("begin;$b.assoc(7);rescue NoMethodError;puts 'private assoc';end;begin;$b.rassoc(8);rescue NoMethodError;puts 'private rassoc';end");
        Assert.Equal("true\ntrue\nprivate assoc\nprivate rassoc\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadonlyStorageAndExactRows(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string src) { using var c = runtime.PrepareBytecode(src, useJson: json); c.Execute(); }
        Run("class AssocSub < Array;end;$sub=AssocSub;$needle='key';$seed=[$needle,$needle]");
        var type = Reference(globals["$seed"]!).GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        object MakeArray(Array elements) => constructor.Invoke([Reference(globals["$sub"]!), elements]);
        foreach (var owned in new[] { false, true })
        {
            var borrowedRow = (Array)buffer.GetValue(Reference(globals["$seed"]!))!;
            var row = MakeArray(borrowedRow);
            globals["$row"] = implicitValue.Invoke(null, [row]);
            Run("$outerSeed=[nil,false,[],$row,$row]");
            var borrowedOuter = (Array)buffer.GetValue(Reference(globals["$outerSeed"]!))!;
            var outer = MakeArray(borrowedOuter);
            globals["$a"] = implicitValue.Invoke(null, [outer]);
            if (owned) Run("$a.push(9,10,11,12,13,14,15,16);$a.pop(8);$row.push(9,10,11,12,13,14,15,16);$row.pop(8)");
            Run("class << $a;def marker;@tag;end;def seed;@tag=7;end;end;$a.seed;class << $row;def marker;@tag;end;def seed;@tag=8;end;end;$row.seed");
            frozen.SetValue(outer, true); frozen.SetValue(row, true);
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var outerFields = fields.Select(f => f.GetValue(outer)).ToArray();
            var rowFields = fields.Select(f => f.GetValue(row)).ToArray();
            var outerBuffer = (Array)buffer.GetValue(outer)!;
            var rowBuffer = (Array)buffer.GetValue(row)!;
            var outerSlots = outerBuffer.Cast<object>().ToArray();
            var rowSlots = rowBuffer.Cast<object>().ToArray();
            var borrowedOuterSlots = borrowedOuter.Cast<object>().ToArray();
            var borrowedRowSlots = borrowedRow.Cast<object>().ToArray();
            Run("$r=$a.assoc('key');$s=$a.rassoc('key');raise 'missing' if $a.assoc(9)!=nil;raise 'spare' if $a.rassoc(nil)!=nil;raise 'meta' if $r.marker!=8;raise 'meta' if $a.marker!=7");
            Assert.Same(row, Reference(globals["$r"]!)); Assert.Same(row, Reference(globals["$s"]!));
            Assert.Equal(outerFields, fields.Select(f => f.GetValue(outer)).ToArray());
            Assert.Equal(rowFields, fields.Select(f => f.GetValue(row)).ToArray());
            Assert.Equal(outerSlots, outerBuffer.Cast<object>().ToArray()); Assert.Equal(rowSlots, rowBuffer.Cast<object>().ToArray());
            Assert.Equal(borrowedOuterSlots, borrowedOuter.Cast<object>().ToArray()); Assert.Equal(borrowedRowSlots, borrowedRow.Cast<object>().ToArray());
            frozen.SetValue(outer, false); frozen.SetValue(row, false);
            Run("$r << 'changed';raise 'identity' if $row.length!=3");
        }
        Run("$row=[];$row << $row;$row << $row;$a=[$row];$r=$a.assoc($row);$s=$a.rassoc($row)");
        Assert.Same(Reference(globals["$row"]!), Reference(globals["$r"]!));
        Assert.Same(Reference(globals["$row"]!), Reference(globals["$s"]!));
        Run("class ConvertedRow;def to_ary;$row;end;private :to_ary;end;$row=[7,8];$a=[ConvertedRow.new];$r=$a.assoc(7);$s=$a.rassoc(8)");
        Assert.Same(Reference(globals["$row"]!), Reference(globals["$r"]!));
        Assert.Same(Reference(globals["$row"]!), Reference(globals["$s"]!));
        // Prime string cache through public queries, then compare every field.
        Run("$key='é';$key.valid_encoding?;$key.ascii_only?;$row=[$key,$key];$a=[$row]");
        var key = Reference(globals["$key"]!);
        var keyFields = key.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var keyBefore = keyFields.Select(f => f.GetValue(key)).ToArray();
        Run("$a.assoc($key);$a.rassoc($key)");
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
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayAssocTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_assoc", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
