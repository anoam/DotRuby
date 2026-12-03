using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayFetchTests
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
             [-9223372036854775808,-9,-5,-4,-3,-2,-1,0,1,2,3,4,9,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |i|
              begin;puts 'plain',a.fetch(i);rescue IndexError=>e;puts e.class,e.message;end
              puts 'default',a.fetch(i,'fallback')
              puts 'block',a.fetch(i) {|original|puts original; 'yielded'}
             end
            end
            s='x';a=[s];r=a.fetch(0);r << '!';puts a[0]
            d=[];r=[].fetch(3,d);r << 7;puts d.length
            x=[];x << x;r=x.fetch(0);r << 1;puts x.length
            puts [nil,false].fetch(0) {raise 'nil block'},[nil,false].fetch(1) {raise 'false block'}
            puts [].fetch(2) {|i|break 'break'},[].fetch(2) {|i|next 'next'}
            """;
        Check(source, "83755fce8be7ba8108b299fab283be186c2a7c532b0f1d087355f56be676f398", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversions(bool json, bool optimize)
    {
        const string source = """
            class FetchIndex
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';@n;end
             def to_i;raise 'to_i';end
             private :to_int
            end
            [-9223372036854775808,-3,-1,0,2,9223372036854775807,nil,false,'x',1.5,[],9223372036854775808].each do |n|
             i=FetchIndex.new(n)
             begin;puts [1,2].fetch(i,'default');rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            class FetchOriginal
             def to_int;puts 'original int';3;end
             def touch;@seen='touched';end
             def seen;@seen;end
             private :to_int
            end
            i=FetchOriginal.new;puts [].fetch(i) {|arg|arg.touch;'block'},i.seen
            class FetchMutation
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
             [-4,-2,-1,0,1,3].each do |n|
              $a=['a','b']
              begin;puts $a.fetch(FetchMutation.new(action,n));rescue IndexError,RuntimeError=>e;puts e.class,e.message;end
              puts $a.length;$a.each {|v|puts v}
             end
            end
            $a=['a'];puts $a.fetch(9) {|i|$a << 'tail';$a.fetch(-1)},$a.length
            """;
        Check(source, "0400ca2bae521e6431ec2ab6e239eeb916f0f5b79749ce9e34585bd4f1f50990", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ErrorsAndHelpers(bool json, bool optimize)
    {
        const string source = """
            [nil,true,false,:x,{},[],Object.new,'1',9223372036854775808,-9223372036854775809,9.223372036854776e18,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |n|
             begin;puts [].fetch(n,'d');rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            class FetchFailure
             def to_int;puts 'raise';raise 'coercion error';end
             private :to_int
            end
            begin;[].fetch(FetchFailure.new) {raise 'block'};rescue RuntimeError=>e;puts e.message;end
            def argument;puts 'arg';1;end
            begin;[].fetch;rescue ArgumentError=>e;puts e.class,e.message;end
            begin;[].fetch(argument,argument,argument) {raise 'block'};rescue ArgumentError=>e;puts e.class,e.message;end
            begin;[].fetch(index: 1);rescue TypeError=>e;puts e.message;end
            a=['a','b']
            class << a
             def each;raise 'each';end
             def [];raise 'index';end
             def length;raise 'length';end
             def size;raise 'size';end
             def first;raise 'first';end
             def last;raise 'last';end
             def to_ary;raise 'ary';end
             def inspect;raise 'inspect';end
            end
            puts a.fetch(0),a.fetch(-1),a.fetch(9,'default'),a.fetch(9) {|i|i}
            class Float;def to_int;raise 'float to_int';end;end
            puts [1,2].fetch(1.9)
            class Integer;def to_int;raise 'integer to_int';end;end
            puts [1,2].fetch(1)
            """;
        Check(source, "0b0232eb0b5d8c980718fb2aed55698371b31cb5c6f83ad0fee2c1c58ef49c3c", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Warnings(bool json, bool optimize)
    {
        const string source = """
            module Warning
             class << self
              def warn(message)
               puts 'warning',message.class,message.encoding.name,message.include?("warning: block supersedes default value argument\n")
               $a.replace(['warned','tail']) if $mode==1
               $index << 'x' if $mode==2
               raise 'warning exploded' if $mode==3
              end
             end
            end
            class WarningIndex
             def to_int;puts 'index';-1;end
             private :to_int
            end
            [0,1,2,3].each do |mode|
             $mode=mode;$a=['a'];$index='i'
             begin;puts $a.fetch(WarningIndex.new,'default') {|i|puts 'block';'block result'};rescue RuntimeError=>e;puts e.message;end
             puts $a.length,$index
            end
            $mode=0;$a=[]
            puts $a.fetch(9,'default') {|i|puts 'block',i;'result'}
            begin;$a.fetch(1,2,3) {raise 'block'};rescue ArgumentError=>e;puts e.message;end
            """;
        Check(source, "0f94a68ddbb08418ad20a69ba5042d673f9b74f5579bdac34d054e2ed1de9820", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WarningInstanceAndRetainedObject(bool json, bool optimize)
    {
        const string source = """
            module Warning
             def warn(message)
              puts 'instance warning',message.class,message.encoding.name if $armed
              $a << 'grown' if $armed
             end
             private :warn
            end
            SavedWarning=Warning
            Warning=Object.new
            $a=['old'];$armed=true
            puts $a.fetch(-1,'default') {raise 'block'}
            class << SavedWarning
             def warn(message);puts 'singleton warning';raise 'hook error';end
             private :warn
            end
            begin;$a.fetch(Object.new,'default') {raise 'block'};rescue RuntimeError=>e;puts e.message;end
            """;
        Check(source, "625057d86602e340ec4e9f7b8258c37c5f4efb4ca7b3b511cb5535aa2e57dbe9", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void WarningDefaultBarrier(bool json, bool optimize)
    {
        const string source = """
            module Kernel
             def warn(*args);raise 'Kernel warn';end
            end
            module BelowWarning
             def warn(*args);raise 'included warn';end
            end
            module Warning
             include BelowWarning
            end
            puts [1].fetch(0,'d') {raise 'block'}
            module BeforeWarning
             def warn(message)
              puts 'prepended',message.include?("warning: block supersedes default value argument\n")
             end
             private :warn
            end
            module Warning
             prepend BeforeWarning
            end
            puts [2].fetch(0,'d') {raise 'block'}
            """;
        Check(source, "87cfde3cdda39fffa38ca4505178ae747600282f8eb74399583d8a5e8f349f14", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveOrdinaryLookupAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[1];$b=[2]");
        using var query = runtime.PrepareBytecode("puts $a.fetch(0),$b.fetch(0)", useJson: json);
        query.Execute(); Assert.Equal("1\n2\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def fetch(i);11;end;end");
        query.Execute(); Assert.Equal("11\n11\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def fetch(i);21;end;end;class Array;private :fetch;end");
        Run("puts $a.fetch(0);begin;$b.fetch(0);rescue NoMethodError;puts 'private';end");
        Assert.Equal("21\nprivate\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenBorrowedSubclassAndSpareAreReadOnly(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class FetchSub < Array;end;$sub=FetchSub;$element='x';$seed=[$element,nil,false];$default=Object.new");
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
        Run("$r=$a.fetch(0);$d=$a.fetch(9,$default);$b=$a.fetch(9) {|i|$element};raise 'class' if $a.class!=FetchSub;raise 'metadata' if $a.marker!=7;raise 'nil' if $a.fetch(1)!=nil;raise 'false' if $a.fetch(-1)!=false;begin;$a.fetch(-4);raise 'bounds';rescue IndexError;end");
        Assert.Same(Reference(globals["$element"]!), Reference(globals["$r"]!));
        Assert.Same(Reference(globals["$default"]!), Reference(globals["$d"]!));
        Assert.Same(Reference(globals["$element"]!), Reference(globals["$b"]!));
        Assert.Same(borrowed, bufferField.GetValue(array)); Assert.Equal(slots, borrowed.Cast<object>().ToArray());
        Assert.Equal(metadata, fields.Select(f => f.GetValue(array)).ToArray());
        Assert.True((bool)frozen.GetValue(array)!);
        Run("$a=[];$a.push('a','b','c','d','e','f','g','h');$a.pop(6)");
        var spareArray = Reference(globals["$a"]!);
        var spare = (Array)bufferField.GetValue(spareArray)!;
        var spareSlots = spare.Cast<object>().ToArray(); Assert.True(spare.Length > 2);
        Run("raise 'live' if $a.fetch(-1)!='b';raise 'spare' if $a.fetch(2,'default')!='default';begin;$a.fetch(2);raise 'bounds';rescue IndexError;end");
        Assert.Same(spare, bufferField.GetValue(spareArray)); Assert.Equal(spareSlots, spare.Cast<object>().ToArray());
        // Frozen spare-capacity sources permit reads as well.
        frozen.SetValue(spareArray, true);
        Run("raise 'frozen' if $a.fetch(0)!='a'");
        Assert.True((bool)frozen.GetValue(spareArray)!);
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
