using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayValuesAtTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            [[],[nil],[false],[1,'x',nil,false]].each do |a|
             puts 'zero',a.values_at.length
             [-9223372036854775808,-5,-4,-3,-2,-1,0,1,2,3,4,8,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |i|
              r=a.values_at(i,i,0,-1);puts 'scalar',r.length;r.each {|v|puts v}
             end
             [-6,-4,-2,0,2,4,6].each do |b|
              [-6,-3,-1,0,2,4,6].each do |e|
               [b..e,b...e].each do |range|
                begin;r=a.values_at(1,range,-1);puts 'range',r.length;r.each {|v|puts v};rescue RangeError=>x;puts x.class,x.message;end
               end
              end
             end
             [(..2),(...2),(1..),(1...), (nil..nil),(-2..), (..-2)].each do |range|
              begin;r=a.values_at(range);puts 'open',r.length;r.each {|v|puts v};rescue RangeError=>x;puts x.class,x.message;end
             end
            end
            s='x';a=[s];r=a.values_at(0,0);r[0] << '!';puts a[0],r[1];r << 9;puts a.length
            x=[];x << x;r=x.values_at(0);r[0] << 7;puts x.length,r.length
            puts [].values_at(9223372036854775807..9223372036854775807).length
            [[],[1]].each do |a|
             [[(0..9223372036854775807)],[0,(0..9223372036854775807)],[0,0,(0..9223372036854775807)]].each do |i|
              begin;a.values_at(*i);rescue IndexError=>e;puts e.class,e.message;end
             end
            end
            """;
        Check(source, "1b754443cc77b7dc8c767ff96705b40af6b9f49f76d4ac3c9e36b90778b08f03", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class ValuesIndex
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';@n;end
             def to_i;raise 'to_i';end
             private :to_int
            end
            [nil,true,false,'x',:x,[],{},Object.new,9223372036854775808,-9223372036854775809,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |i|
             begin;[1].values_at(i);rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;[1].values_at(ValuesIndex.new(i));rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [0,-1,9223372036854775807].each do |i|;r=[1,2].values_at(ValuesIndex.new(i));r.each {|v|puts v};end
            class ValuesDuck
             def begin;puts 'begin';ValuesIndex.new(-1);end
             def end;puts 'end';ValuesIndex.new(4);end
             def exclude_end?;puts 'exclude';false;end
             private :begin;private :end;private :exclude_end?
             def to_int;raise 'numeric';end
            end
            r=[1,2,3].values_at(ValuesDuck.new);puts r.length;r.each {|v|puts v}
            class ValuesPartial
             def begin;puts 'partial begin';nil;end
             def to_int;puts 'partial int';-1;end
             private :begin;private :to_int
            end
            class ValuesPartialEnd < ValuesPartial
             def end;puts 'partial end';nil;end
             private :end
            end
            [ValuesPartial.new,ValuesPartialEnd.new].each {|i|puts [1,2].values_at(i)[0]}
            class ValuesBadRange
             def begin;puts 'bad begin';ValuesIndex.new(-9);end
             def end;puts 'bad end';ValuesIndex.new(0);end
             def exclude_end?;puts 'bad exclude';false;end
             def inspect;puts 'inspect';'bad range';end
             private :begin;private :end;private :exclude_end?;private :inspect
            end
            begin;[1].values_at(ValuesBadRange.new);rescue RangeError=>e;puts e.class,e.message;end
            class ValuesBadRange
             def inspect;puts 'inspect raises';raise 'inspect exploded';end
            end
            begin;[1].values_at(ValuesBadRange.new);rescue RuntimeError=>e;puts e.message;end
            class ValuesBadRange
             def inspect;91;end
            end
            begin;[1].values_at(ValuesBadRange.new);rescue RangeError=>e;puts e.message;end
            class Integer
             def begin;raise 'integer begin';end
             def end;raise 'integer end';end
             def exclude_end?;raise 'integer exclude';end
             def to_int;raise 'integer int';end
            end
            class Float;def to_int;raise 'float int';end;end
            puts [1,2].values_at(0,1.9)[0]
            """;
        Check(source, "6721b45001ae1002802deb7831b38799c1a6a82aad6271486db5431c98ad8a36", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            class ValuesGrow
             def to_int;puts 'grow';$a.push('c','d');-1;end
             private :to_int
            end
            class ValuesEndpoint
             def initialize(n);@n=n;end
             def to_int;puts 'endpoint';$a << 'tail';@n;end
             private :to_int
            end
            class ValuesRange
             def begin;puts 'begin';$a << 'begin';ValuesEndpoint.new(-1);end
             def end;puts 'end';$a << 'end';ValuesEndpoint.new(5);end
             def exclude_end?;puts 'exclude';$a << 'exclude';0;end
             private :begin;private :end;private :exclude_end?
            end
            $a=['a','b'];r=$a.values_at(ValuesGrow.new,(-1..4),-1,(nil..nil),ValuesRange.new,-1);puts r.length;r.each {|v|puts v};puts 'live',$a.length
            class ValuesClear
             def to_int;puts 'clear';$a.clear;-1;end
             private :to_int
            end
            $a=['a','b'];r=$a.values_at(0,ValuesClear.new,-1);puts r.length;r.each {|v|puts v};puts $a.length
            class ValuesError
             def to_int;puts 'error';$a << 'changed';raise 'conversion exploded';end
             private :to_int
            end
            $a=['a'];begin;$a.values_at(0,ValuesError.new,ValuesGrow.new);rescue RuntimeError=>e;puts e.message;end;puts $a.length
            r=(0..1)
            class Range
             def begin;raise 'range begin';end
             def end;raise 'range end';end
             def exclude_end?;raise 'range exclude';end
            end
            puts [1,2].values_at(r).length
            """;
        Check(source, "1184cd23baf7195b3a12e34360678d74ad20354e658cb55c96478e215f7922f0", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Helpers(bool json, bool optimize)
    {
        const string source = """
            a=[1,2]
            class << a
             def [];raise '[]';end
             def slice;raise 'slice';end
             def each;raise 'each';end
             def length;raise 'length';end
             def size;raise 'size';end
             def to_ary;raise 'ary';end
             def inspect;raise 'inspect';end
            end
            r=a.values_at(1,0..3,-1) {raise 'block'};puts r.length;r.each {|v|puts v}
            class Array;def values_at(*args);[71];end;end
            puts [1].values_at(0)[0]
            class << a;def values_at(*args);[72];end;end
            puts a.values_at(0)[0]
            class Array;private :values_at;end
            begin;[1].values_at(0);rescue NoMethodError;puts 'private';end
            puts a.values_at(0)[0]
            """;
        Check(source, "91632221fded1884fd06ed35b31322a6e3c53e03dfc640a368589c6c70acaee7", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenBorrowedSubclassSpareAndCycles(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class ValuesSub < Array;end;$sub=ValuesSub;$element='x';$seed=[$element,nil,false]");
        var type = Reference(globals["$seed"]!).GetType();
        var bufferField = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var slots = borrowed.Cast<object>().ToArray();
        var array = (RubyObject)type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!), borrowed]);
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [array]);
        Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
        frozen.SetValue(array, true);
        var fields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
        var metadata = fields.Select(f => f.GetValue(array)).ToArray();
        Run("$r=$a.values_at(0,0,0..4,-1);$empty=$a.values_at;raise 'base' if $r.class!=Array;raise 'base empty' if $empty.class!=Array;raise 'metadata' if $a.marker!=7;raise 'class' if $a.class!=ValuesSub;raise 'contents' if $r!=[$element,$element,$element,nil,false,nil,nil,false]");
        var result = Reference(globals["$r"]!);
        Assert.NotSame(array, result); Assert.False((bool)frozen.GetValue(result)!);
        Assert.Same(borrowed, bufferField.GetValue(array)); Assert.Equal(slots, borrowed.Cast<object>().ToArray());
        Assert.Equal(metadata, fields.Select(f => f.GetValue(array)).ToArray()); Assert.True((bool)frozen.GetValue(array)!);
        Run("$r[0] << '!';raise 'shallow' if $a[0]!='x!';$r.clear;$empty << 9;raise 'container' if $a.length!=3");
        Run("$a=[];$a.push('a','b','c','d','e','f','g','h');$a.pop(6)");
        var spareArray = Reference(globals["$a"]!);
        var spare = (Array)bufferField.GetValue(spareArray)!;
        var spareSlots = spare.Cast<object>().ToArray(); Assert.True(spare.Length > 2);
        frozen.SetValue(spareArray, true);
        Run("raise 'logical' if $a.values_at(0..4,-1)!=['a','b',nil,nil,nil,'b']");
        Assert.Same(spare, bufferField.GetValue(spareArray)); Assert.Equal(spareSlots, spare.Cast<object>().ToArray());
        Run("$cycle=[];$cycle << $cycle;$r=$cycle.values_at(0,0..0)");
        var cycle = Reference(globals["$cycle"]!);
        var cycleResult = Reference(globals["$r"]!);
        var resultSlots = (Array)bufferField.GetValue(cycleResult)!;
        Assert.All(resultSlots.Cast<object>(), value => Assert.Same(cycle, Reference(value)));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ShrinkingCallbacksSafelyPadLogicalSlots(bool json, bool optimize)
    {
        // CRuby copies stale raw backing here (StorageGap.rb). Managed arrays
        // retain their established logical-count/cleared-tail safety contract.
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        using var code = runtime.PrepareBytecode("""
            class SafeValuesRange
             def begin;$a.clear;0;end
             def end;2;end
             def exclude_end?;false;end
            end
            $a=[1,2,3];raise 'clear padding' if $a.values_at(SafeValuesRange.new)!=[nil,nil,nil]
            class SafeValuesRange
             def begin;$a.replace([9]);0;end
            end
            $a=[1,2,3];raise 'replace padding' if $a.values_at(SafeValuesRange.new)!=[9,nil,nil]
            """, useJson: json);
        code.Execute();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveCurrentLookupAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[1];$b=[2]");
        using var query = runtime.PrepareBytecode("puts $a.values_at(0)[0],$b.values_at(0)[0]", useJson: json);
        query.Execute(); Assert.Equal("1\n2\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def values_at(*args);[11];end;end");
        query.Execute(); Assert.Equal("11\n11\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def values_at(*args);[21];end;end;class Array;private :values_at;end");
        Run("puts $a.values_at(0)[0];begin;$b.values_at(0);rescue NoMethodError;puts 'private';end");
        Assert.Equal("21\nprivate\n", output.ToString());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Check(string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var code = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null).PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
