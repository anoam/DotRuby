using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayCompareTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def cmp(a,b);r=a<=>b;puts r.class,r;end
            [[],[1],[1,2],[1,3],[2],[nil],[false],[true],['a'],['b'],[[1]],[[1,2]]].each do |a|
             [[],[1],[1,2],[1,3],[2],[nil],[false],[true],['a'],['b'],[[1]],[[1,2]]].each {|b|cmp(a,b)}
            end
            [0.0,-0.0,1.5,-1.5,1.0/0.0,-1.0/0.0,0.0/0.0,9007199254740993,9223372036854775808].each do |x|
             [0,1,-1,1.5,0.0/0.0,9007199254740992.0,9223372036854775808].each {|y|cmp([x],[y]);cmp([y],[x])}
            end
            o=Object.new;cmp([o],[o]);cmp([o],[Object.new]);cmp([:a],[:b]);cmp([Array],[Object])
            a=[1,2];puts (a<=>a);puts (a<=>[1,2]) {raise 'block'}
            begin;[].<=>;rescue ArgumentError=>e;puts e.class,e.message;end
            begin;[].<=>(puts('evaluated'),2);rescue ArgumentError=>e;puts e.class,e.message;end
            """;
        Check(source, "4da847ec3add2e9df675edaff1d22dccbde7a693d055100d80dee8d44280ed4f", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Protocols(bool json, bool optimize)
    {
        const string source = """
            class CmpConvert
             def initialize(v);@v=v;end
             def to_ary;puts 'to_ary';@v;end
             private :to_ary
             def to_a;raise 'to_a';end
            end
            [nil,false,7,'x',[],[1]].each do |v|
             begin;r=[1]<=>CmpConvert.new(v);puts r.class,r;rescue TypeError=>e;puts e.class,e.message;end
            end
            [nil,false,true,7,'x',Object.new].each {|v|r=[]<=>v;puts r.class,r}
            class CmpResult
             def initialize(r);@r=r;end
             def <=>(o);puts 'element';@r;end
             private :<=>
             def ==(o);raise 'equal';end
            end
            [0,1,-7,9223372036854775808,0.0,-0.0,nil,false,true,'answer',[],Object.new].each do |v|
             a=CmpResult.new(v);r=[a,9]<=>[a,8];puts r.class;puts r unless r.class==Object
             puts r==v unless v.class==Object
            end
            class CmpDefault
             def ==(o);puts 'default equal';'truthy';end
             private :==
            end
            puts [CmpDefault.new]<=>[Object.new]
            """;
        Check(source, "f85c0b48ae2d1edb96350d4b75bc6a886e82f76c6cd4c3ca2568cf89bb08e903", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Callbacks(bool json, bool optimize)
    {
        const string source = """
            class CmpMutation
             def initialize(action,result);@action=action;@result=result;end
             def <=>(other)
              puts @action
              if @action=='grow';$a << 8;$b << 7
              elsif @action=='shrink';$a.clear;$b.clear
              elsif @action=='replace';$a.replace([9,4]);$b.replace([9,5])
              elsif @action=='right';$b.clear
              elsif @action=='error';$a << 8;raise 'callback error'
              elsif @action=='reenter';puts($a<=>$b)
              end
              @result
             end
            end
            ['grow','shrink','replace','right','error','reenter'].each do |action|
             [0,9].each do |result|
              $a=[CmpMutation.new(action,result),2,3];$b=[0,2,3]
              begin;puts($a<=>$b);rescue RuntimeError=>e;puts e.class,e.message;end
              puts $a.length,$b.length
             end
            end
            class CmpMutateConvert
             def to_ary;puts 'convert';$a.replace([4]);$a;end
            end
            $a=[9,8];puts($a<=>CmpMutateConvert.new);puts $a.length,$a[0]
            """;
        Check(source, "fe54a7a5dc5b20d9f3bb482fedf993847e2c15a8e670feb16a487811d41be8ad", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Recursion(bool json, bool optimize)
    {
        const string source = """
            a=[];a<<a;b=[];b<<b;puts(a<=>b);puts(b<=>a)
            a<<1;b<<2;puts(a<=>b);puts(b<=>a)
            c=[];c<<c;c<<1;puts(a<=>c)
            a=[];b=[];a<<b;b<<a;c=[];d=[];c<<d;d<<c;puts(a<=>c);puts(b<=>d)
            a<<1;puts(a<=>c);puts(c<=>a)
            x=[1];puts([x,x]<=>[[1],[1]]);puts([x,x]<=>[[1],[2]])
            class CmpError
             def <=>(o);raise 'again';end
            end
            a=[CmpError.new];b=[1];[1,2].each do |n|
             begin;puts(a<=>b);rescue RuntimeError=>e;puts e.message;end
            end
            a.replace([3]);puts(a<=>b)
            """;
        Check(source, "a00805cda33f5de2794c0a1d85fafa536442e158bb5cf04b054550330695ce8d", json, optimize, false);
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
             def length;raise 'length';end
             def size;raise 'size';end
             def [];raise 'index';end
             def each;raise 'each';end
             def to_ary;raise 'array to_ary';end
             def ==(o);raise 'array equal';end
            end
            puts([1,2]<=>[1,3]);puts([1]<=>[1,2]);puts([]<=>[]);puts([[1]]<=>[[1]])
            class CmpShared
             def <=>(o);puts 'shared callback';0;end
             private :<=>
             def ==(o);raise 'shared equality';end
            end
            x=CmpShared.new;puts([x]<=>[x]);puts([x,1]<=>[x,2])
            class CmpDirection
             def <=>(o);puts 'left only';nil;end
            end
            class CmpRight
             def <=>(o);raise 'right';end
            end
            puts([CmpDirection.new]<=>[CmpRight.new])
            """;
        Check(source, "33af4708afd0f608ef3ccafbbdf63644b522db4992c7a6e14ff127f570c88324", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Frozen(bool json, bool optimize)
    {
        const string source = """
            class FrozenCmp
             def <=>(o);host_freeze_for_compare;0;end
            end
            $a=[FrozenCmp.new,2];$b=[0,3];puts($a<=>$b);puts($a<=>$b)
            $a=[1,2];$b=[1,2];host_freeze_for_compare;puts($a<=>$b)
            begin;$a.<=>(1,2);rescue ArgumentError=>e;puts e.class,e.message;end
            """;
        Check(source, "82a73d30deeb0248882fccf5c9e5783daba0a61563a602916349dd2425695177", json, optimize, true);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FallbackOwners(bool json, bool optimize)
    {
        const string source = """
            class Object;def <=>(o);puts 'object cmp';-4;end;private :<=>;end
            class Numeric;def <=>(o);puts 'numeric cmp';-5;end;private :<=>;end
            puts([1]<=>[2]);puts([1.5]<=>[2.5]);puts([:a]<=>[:b]);puts([Array]<=>[Object]);puts([Object.new]<=>[Object.new])
            puts('x'<=>1);puts('x'<=>1.5);puts('x'<=>:a);puts('x'<=>Array);puts('x'<=>Object.new)
            class Float;def <=>(o);puts 'float own';6;end;private :<=>;end
            class Integer;def <=>(o);puts 'integer own';7;end;private :<=>;end
            class Symbol;def <=>(o);puts 'symbol own';8;end;private :<=>;end
            class Module;def <=>(o);puts 'module own';9;end;private :<=>;end
            puts([1]<=>[2]);puts([1.5]<=>[2.5]);puts([:a]<=>[:b]);puts([Array]<=>[Object])
            """;
        Check(source, "3ba2c9771aa425f54883a47d698a2a0c9e09f410bf1e26bdb48068c62c044358", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void MixinOwners(bool json, bool optimize)
    {
        const string source = """
            module CmpIncluded;def <=>(o);puts 'included';11;end;private :<=>;end
            module CmpPrepended;def <=>(o);puts 'prepended';12;end;private :<=>;end
            class Integer;include CmpIncluded;end
            class Float;include CmpIncluded;end
            class Symbol;include CmpIncluded;end
            class Module;include CmpIncluded;end
            puts([1]<=>[2]);puts([1.5]<=>[2.5]);puts([:a]<=>[:b]);puts([Array]<=>[Object])
            class Integer;prepend CmpPrepended;end
            class Float;prepend CmpPrepended;end
            class Symbol;prepend CmpPrepended;end
            class Module;prepend CmpPrepended;end
            puts([1]<=>[2]);puts([1.5]<=>[2.5]);puts([:a]<=>[:b]);puts([Array]<=>[Object])
            """;
        Check(source, "f97402a1d22a4e013b72a5110d1dc3659efddd60ed6772c259b8e146ef3530d8", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void KernelOwners(bool json, bool optimize)
    {
        const string source = """
            class BasicObject;def <=>(o);puts 'basic cmp';20;end;end
            puts([Object.new]<=>[Object.new]);puts([1]<=>[2]);puts([1.5]<=>[2.5]);puts([:a]<=>[:b]);puts([Array]<=>[Object])
            module Kernel;def <=>(o);puts 'kernel cmp';21;end;private :<=>;end
            puts([Object.new]<=>[Object.new]);puts([1]<=>[2]);puts([1.5]<=>[2.5]);puts([:a]<=>[:b]);puts([Array]<=>[Object])
            class NativeNumeric < Numeric;def ==(o);raise 'numeric equality';end;end
            n=NativeNumeric.new;puts([n]<=>[n]);puts([n]<=>[NativeNumeric.new])
            o=Object.new;class << o;def <=>(other);puts 'object singleton';22;end;private :<=>;end
            puts([o]<=>[o])
            """;
        Check(source, "06138d71934229b50b5b505fa1d579f1f7e1081f4bf913eec74360446255df2d", json, optimize, false);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedDispatch(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string src) { using var c = runtime.PrepareBytecode(src, useJson: json); c.Execute(); }
        Run("$a=[1];$b=[2]");
        using var query = runtime.PrepareBytecode("puts($a<=>$b)", useJson: json);
        query.Execute(); Assert.Equal("-1\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Integer;def <=>(o);17;end;private :<=>;end"); query.Execute();
        Assert.Equal("17\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def <=>(o);21;end;end"); query.Execute();
        Assert.Equal("21\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class << $a;def <=>(o);31;end;end;class Array;private :<=>;end"); query.Execute();
        Run("begin;[1]<=>[2];rescue NoMethodError;puts 'private';end");
        Assert.Equal("31\nprivate\n", output.ToString());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedOwnedSpareMetadataAndCache(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = Globals(runtime);
        void Run(string src) { using var c = runtime.PrepareBytecode(src, useJson: json); c.Execute(); }
        Run("class CompareSub < Array;end;$sub=CompareSub;$key='é';$key.valid_encoding?;$key.ascii_only?;$seed=[$key,nil,false]");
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
        {
            var borrowed = (Array)buffer.GetValue(Reference(globals["$seed"]!))!;
            var borrowedBefore = borrowed.Cast<object>().ToArray();
            var array = constructor.Invoke([Reference(globals["$sub"]!), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            if (owned) Run("$a.push(7,8,9,10,11,12,13,14);$a.pop(8)");
            Run("class << $a;def marker;@tag;end;def seed;@tag=7;end;end;$a.seed");
            frozen.SetValue(array, true);
            var metadataFields = typeof(RubyObject).GetFields(BindingFlags.Instance | BindingFlags.NonPublic);
            var metadata = metadataFields.Select(f => f.GetValue(array)).ToArray();
            var sourceBuffer = (Array)buffer.GetValue(array)!;
            var sourceBefore = sourceBuffer.Cast<object>().ToArray();
            var ownership = owns.GetValue(array);
            Run("raise 'compare' if ($a<=>[$key,nil,false])!=0;raise 'self' if ($a<=>$a)!=0;raise 'prefix' if ($a<=>[$key])!=1;raise 'meta' if $a.class!=CompareSub || $a.marker!=7");
            Assert.Same(sourceBuffer, buffer.GetValue(array));
            Assert.Equal(sourceBefore, sourceBuffer.Cast<object>().ToArray());
            Assert.Equal(ownership, owns.GetValue(array));
            Assert.Equal(borrowedBefore, borrowed.Cast<object>().ToArray());
            Assert.Equal(metadata, metadataFields.Select(f => f.GetValue(array)).ToArray());
        }
        Assert.Equal(keyBefore, keyFields.Select(f => f.GetValue(key)).ToArray());
        Run("class CompareResult;def <=>(o);$result;end;end;$result=Object.new;$r=[CompareResult.new]<=>[0]");
        Assert.Same(Reference(globals["$result"]!), Reference(globals["$r"]!));
    }

    [ThreadStatic] private static RubyInterpreter? freezeRuntime;
    private static T FreezeCallback<T>(T receiver, ReadOnlySpan<T> arguments)
    {
        foreach (var name in new[] { "$a", "$b" })
        {
            var target = Reference(Globals(freezeRuntime!)[name]!);
            target.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(target, true);
        }
        return receiver;
    }
    private static void InstallFreeze(RubyInterpreter runtime)
    {
        freezeRuntime = runtime;
        var objectClass = typeof(RubyInterpreter).GetField("objectClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var define = objectClass.GetType().GetMethod("DefineMethod", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var assembly = typeof(RubyInterpreter).Assembly;
        var callback = Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!, typeof(ArrayCompareTests).GetMethod(nameof(FreezeCallback), BindingFlags.Static | BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
        define.Invoke(objectClass, ["host_freeze_for_compare", Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, null, [false, callback], null)]);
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
