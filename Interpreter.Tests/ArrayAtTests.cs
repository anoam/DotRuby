using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayAtTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Indices(bool json, bool optimize)
    {
        const string source = """
            [[],[nil],[false],[1,'x',nil,false]].each do |a|
             [-9223372036854775808,-5,-4,-3,-2,-1,0,1,2,3,4,8,9223372036854775807,0.9,1.9,-0.9,-1.9].each do |i|
              puts a.at(i)
             end
            end
            s='x';a=[s];puts a.at(0).equal?(s);a.at(0)<<'!';puts s
            x=[];x<<x;puts x.at(0).equal?(x)
            a=[1];puts a.at(0){raise 'block'}
            """;
        Check(source, "3e9dd21094a08641d02501807ff278da931c1a1921b2f32627f64386bc2f6469", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Conversion(bool json, bool optimize)
    {
        const string source = """
            class AtIndex
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';@n;end
             def to_i;raise 'to_i';end
             private :to_int
            end
            [nil,true,false,'x',:x,[],{},Object.new,(0..1),9223372036854775808,-9223372036854775809,1e100,-1e100,1.0/0.0,-1.0/0.0,0.0/0.0].each do |i|
             begin;[1].at(i);rescue TypeError,RangeError=>e;puts e.class,e.message;end
             begin;[1].at(AtIndex.new(i));rescue TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [0,-1,9223372036854775807].each {|i|puts [1,2].at(AtIndex.new(i))}
            class AtDuck
             def begin;raise 'begin';end
             def end;raise 'end';end
             def exclude_end?;raise 'exclude';end
             def to_int;1;end
             private :to_int
            end
            puts [1,2].at(AtDuck.new)
            """;
        Check(source, "c34ef6ab08247f3d4f26e63c6f22d45ca755c9aed259e4ccef430cb9f61d2ef4", json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Mutation(bool json, bool optimize)
    {
        const string source = """
            class AtMutation
             def initialize(mode,index);@mode=mode;@index=index;end
             def to_int
              if @mode==0;$a.clear;end
              if @mode==1;$a.replace([8,9]);end
              if @mode==2;$a<<4;end
              if @mode==3;$a[0]=7;end
              if @mode==4;$a.freeze;end
              if @mode==5;puts $a.at(0);$a.shift;end
              if @mode==6;$a.clear;raise 'conversion';end
              if @mode==7;$a.clear;return 'bad';end
              @index
             end
             private :to_int
            end
            [0,1,2,3,4,5,6,7].each do |m|
             [0,1,-1,-3].each do |i|
              $a=[1,2,3]
              begin;puts $a.at(AtMutation.new(m,i));rescue RuntimeError,TypeError=>e;puts e.class,e.message;end
              puts $a.length
             end
            end
            """;
        Check(source, "3363e882f463df5250d0b30e3d7b4ca159d052fa8bf7c3cd402619244218a57a", json, optimize, installFreeze: true);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void DispatchArity(bool json, bool optimize)
    {
        const string source = """
            class AtArity
             def to_int;raise 'conversion before arity';end
            end
            [[],[AtArity.new,0]].each do |args|
             begin;[1].at(*args);rescue ArgumentError=>e;puts e.class,e.message;end
            end
            module AtWrapper
             def at(i);puts 'wrapper';super;end
            end
            class Array
             def [];raise 'aref';end
             def length;raise 'length';end
             def size;raise 'size';end
             prepend AtWrapper
            end
            puts [1,2].at(-1)
            class Array;private :at;end
            begin;[1].at(0);rescue NoMethodError;puts 'private';end
            """;
        Check(source, "55e215b112c8ee264182231d20dee060b47d2c0eb6e4c62de1985198ef02c4d9", json, optimize);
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
        using var query = runtime.PrepareBytecode("puts $a.at(0),$b.at(0)", useJson: json);
        query.Execute(); Assert.Equal("1\n2\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def at(index);11;end;end");
        query.Execute(); Assert.Equal("11\n11\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def at(index);21;end;end;class Array;private :at;end");
        Run("puts $a.at(0);begin;$b.at(0);rescue NoMethodError;puts 'private';end");
        Assert.Equal("21\nprivate\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadPreservesBorrowedFrozenSubclassMetadataAndLogicalCount(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class AtSource < Array;end;$sub=AtSource;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
        var seed = Reference(globals["$seed"]!); var type = seed.GetType();
        var flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var buffer = type.GetField("buffer", flags)!; var owns = type.GetField("ownsBuffer", flags)!;
        var external = (Array)((Array)buffer.GetValue(seed)!).Clone(); var slots = external.Cast<object>().ToArray();
        var a = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!), external]);
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [a]);
        Run("class << $a;def marker;@tag;end;def seed;@tag=17;end;end;$a.seed");
        type.GetProperty("IsFrozen", flags)!.SetValue(a, true);
        var fields = typeof(RubyObject).GetFields(flags); var metadata = fields.Select(f => f.GetValue(a)).ToArray();
        var key = Reference(globals["$key"]!); var cacheFields = key.GetType().GetFields(flags); var cache = cacheFields.Select(f => f.GetValue(key)).ToArray();
        Run("raise 'identity' unless $a.at(0).equal?($key) && $a.at(-3).equal?($key);raise 'nil' unless $a.at(1).nil? && $a.at(3).nil? && $a.at(-4).nil?;raise 'false' unless $a.at(-1).equal?(false);raise 'metadata' unless $a.marker==17 && $a.class==AtSource");
        Assert.Same(external, buffer.GetValue(a)); Assert.False((bool)owns.GetValue(a)!);
        Assert.Equal(slots, external.Cast<object>().ToArray()); Assert.Equal(metadata, fields.Select(f => f.GetValue(a)).ToArray());
        Assert.Equal(cache, cacheFields.Select(f => f.GetValue(key)).ToArray());
        Run("$a=[];$a.push(1,2,3,4,5,6,7,8);$a.pop(6)");
        a = Reference(globals["$a"]!); var backing = (Array)buffer.GetValue(a)!; slots = backing.Cast<object>().ToArray();
        Run("raise 'logical count' unless $a.at(1)==2 && $a.at(2).nil? && $a.at(7).nil? && $a.at(-1)==2");
        Assert.Same(backing, buffer.GetValue(a)); Assert.Equal(slots, backing.Cast<object>().ToArray());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private static void Check(string source, string expected, bool json, bool optimize, bool installFreeze = false)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        if (installFreeze)
        {
            // Generic Ruby freeze is outside the supported surface. Supply its
            // native body only inside this conversion-mutation fixture.
            var arrayClass = typeof(RubyInterpreter).GetField("arrayClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
            var assembly = typeof(RubyInterpreter).Assembly;
            var body = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayAtTests).GetMethod(nameof(Freeze), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
            var method = Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, body], null);
            arrayClass.GetType().GetMethod("DefineMethod", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(arrayClass, ["freeze", method]);
        }
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private static T Freeze<T>(T receiver, ReadOnlySpan<T> arguments)
    {
        var array = Reference(receiver!);
        array.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(array, true);
        return receiver;
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
