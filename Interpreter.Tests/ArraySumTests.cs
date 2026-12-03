using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArraySumTests
{
    public static IEnumerable<object[]> Cases()
    {
        const string case_addition = """
            [1,9223372036854775808,1.5].each do |x|
             [2,9223372036854775808,2.5].each {|y|puts x+y}
             [nil,false,true,:symbol,'text',Object.new].each do |y|
             begin;puts x+y;rescue TypeError=>e;puts e.class,e.message;end
             end
             begin;x.+;rescue ArgumentError=>e;puts e.message;end
             begin;x.+(1,2);rescue ArgumentError=>e;puts e.message;end
            end
            class CoercePair
             def coerce(x);puts x;['a','b'];end
             private :coerce
            end
            puts 1+CoercePair.new;puts 1.5+CoercePair.new
            class BadPair
             def coerce(x);nil;end
            end
            begin;puts 1+BadPair.new;rescue TypeError=>e;puts e.message;end
            class WrongPair
             def coerce(x);[1];end
            end
            begin;puts 1.0+WrongPair.new;rescue TypeError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["addition", case_addition, "d40814e68cce79c3ab62a23deec3243c61942c1e0b8431336543771ced42d77d", json, optimize];
        const string case_basic = """
            [[],[1,2,3],[4611686018427387903,1,-4611686018427387904],[9223372036854775808,-9223372036854775809,3]].each {|a| puts a.sum,a.sum(10)}
            x=Object.new;puts [].sum(x).equal?(x);puts [].sum(nil)==nil;puts [].sum(false)==false
            puts ['a','b'].sum('z');puts [[1],[2]].sum([])
            puts [1,2,3].sum {|v|v+10}
            begin;[].sum(1,2) {|x|puts 'bad'};rescue ArgumentError=>e;puts e.message;end
            b=9223372036854775808;puts [0].sum(b).equal?(b),[].sum(b).equal?(b),[b].sum.equal?(b),[0,0].sum(b).equal?(b)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["basic", case_basic, "1ae596a772ccda5c162ce55d6aa36f679a49586ed1e297acdcb8fe8605eb8f0f", json, optimize];
        const string case_coerce_arity = """
            class ArityCoerce
             def coerce;42;end
            end
            begin;puts 1+ArityCoerce.new;rescue ArgumentError=>e;puts e.message;end
            class ArityTwo
             def coerce(a,b);42;end
            end
            begin;puts 1.0+ArityTwo.new;rescue ArgumentError=>e;puts e.message;end
            class ArityRespond
             def respond_to?(a,b,c);true;end
             def coerce(x);[1,x];end
            end
            begin;puts 1+ArityRespond.new;rescue ArgumentError=>e;puts e.message;end
            class ArityRest
             def respond_to?(a,*rest);puts a,rest;true;end
             def coerce(x);[1,x];end
            end
            puts 2+ArityRest.new
            class PairPlus < BasicObject
             def method_missing(n,x);$trace<<n;$trace<<x;42;end
             private :method_missing
            end
            class CoerceMissingPlus
             def coerce(x);[PairPlus.new,x];end
            end
            $trace=[];puts 3+CoerceMissingPlus.new;puts $trace
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["coerce-arity", case_coerce_arity, "d4cb53eb186b0edfd03fb5996dd0e7fec82e26300f6944a84399fe8fc0ba626c", json, optimize];
        const string case_coerce_hooks = """
            class HookBase
             def coerce(x);puts 'base';[10,x];end
             private :coerce
            end
            class HookChild < HookBase
             def respond_to?(name,priv);puts name,priv;true;end
             def coerce(x);puts 'child';super;end
             private :coerce
            end
            puts 2+HookChild.new
            class HookNo < HookBase
             def respond_to?(name);puts name;false;end
            end
            begin;puts 2+HookNo.new;rescue TypeError=>e;puts e.message;end
            class HookMissing
             def respond_to_missing?(n,p);puts n,p;true;end
             private :respond_to_missing?
             def method_missing(n,x);puts n,x;[5,x];end
             private :method_missing
            end
            puts 2+HookMissing.new
            class HookDeny < HookMissing
             def respond_to_missing?(n,p);puts 'deny';false;end
             private :respond_to_missing?
            end
            begin;puts 2+HookDeny.new;rescue TypeError=>e;puts e.message;end
            class HookNil
             def method_missing(n,x);nil;end
             private :method_missing
            end
            begin;puts 2+HookNil.new;rescue TypeError=>e;puts e.message;end
            class HookRaises
             def method_missing(n,x);raise NoMethodError,'inside';end
             private :method_missing
            end
            begin;puts 2+HookRaises.new;rescue TypeError=>e;puts e.message;end
            class HookClaims < HookRaises
             def respond_to?(n,p);true;end
            end
            begin;puts 2+HookClaims.new;rescue NoMethodError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["coerce-hooks", case_coerce_hooks, "b0efea4248045c8bee6f3951272a71b2910345bbe9a625b9ed4660e073887459", json, optimize];
        const string case_default_coerce = """
            class MissingFloat < Numeric
             def respond_to_missing?(n,p);puts n,p;true;end
             private :respond_to_missing?
             def method_missing(n,*a);puts n,a.length;2.5;end
             private :method_missing
            end
            puts 1+MissingFloat.new;puts 1.5+MissingFloat.new;puts [1,MissingFloat.new].sum
            class DefinedVetoFloat < Numeric
             def respond_to?(n,p);puts n,p;n==:coerce;end
             def to_f;puts 'wrong';2.5;end
             private :to_f
            end
            begin;puts 1+DefinedVetoFloat.new;rescue TypeError=>e;puts e.message;end
            class NilFloat < Numeric
             def to_f;nil;end
             private :to_f
            end
            begin;puts 1.0+NilFloat.new;rescue TypeError=>e;puts e.message;end
            class MissingNilFloat < Numeric
             def method_missing(n,*a);nil;end
             private :method_missing
            end
            begin;puts 1+MissingNilFloat.new;rescue TypeError=>e;puts e.message;end
            class MissingNoFloat < Numeric
             def method_missing(n,*a);raise NoMethodError,'inside-float';end
             private :method_missing
            end
            begin;puts 1+MissingNoFloat.new;rescue TypeError=>e;puts e.message;end
            class MissingClaimFloat < MissingNoFloat
             def respond_to_missing?(n,p);true;end
             private :respond_to_missing?
            end
            begin;puts 1+MissingClaimFloat.new;rescue NoMethodError=>e;puts e.message;end
            class PrivateFloatBase < Numeric
             def to_f;puts 'base-float';2.5;end
             private :to_f
            end
            class PrivateFloatChild < PrivateFloatBase
             def to_f;puts 'child-float';super;end
             private :to_f
            end
            puts 2+PrivateFloatChild.new
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["default-coerce", case_default_coerce, "36f1649ab923c10f40892c973a5e85e96428c2623947b4cadcca13d2ce7a3760", json, optimize];
        const string case_float_to_generic = """
            class FloatTransition
             def coerce(x);puts 'coerce';puts x;[x,0.0];end
             private :coerce
            end
            count=0;puts [1.0e16,1.0,FloatTransition.new,-1.0e16].sum {|x|count+=1;x};puts count
            class Float
             def +(x);puts 'publicfloat';77;end
            end
            puts [1.0e16,1.0,FloatTransition.new].sum
            puts [1.0e16,1.0].sum
            puts [1.0e16,1.0].sum(0.0)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["float-to-generic", case_float_to_generic, "50e91f0a6823f25b91647336712f284b51d04276d2c63fcc7803d1e4ae03de2d", json, optimize];
        const string case_floats = """
            [[1.0e16,1.0,-1.0e16],[1,1.0e16,1.0,-1.0e16],[0.0/0.0,3.0],[1.0/0.0,-1.0/0.0],[1.0/0.0,3],[1.0e308,1.0e308],[-0.0],[-0.0,-0.0]].each {|a|puts a.sum,a.sum(0.0),a.sum(-0.0)}
            puts [].sum(-0.0);puts [-0.0].sum(-0.0)
            class CoerceFloat
             def coerce(x);puts 'coerce';puts x;[x,0.0];end
             private :coerce
            end
            puts [1.0e16,1.0,CoerceFloat.new,-1.0e16].sum
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["floats", case_floats, "f07b5d4cdb68ccd74e1298f62708e0616756782751cb3760f39f4f18c1ffb166", json, optimize];
        const string case_generic = """
            class PlusBase
             def +(x);puts 'base';puts x;self;end
             private :+
            end
            class PlusChild < PlusBase
             def +(x);puts 'child';super;end
             private :+
            end
            x=PlusChild.new;puts [1,2].sum(x).equal?(x)
            class PlusMissing < BasicObject
             def method_missing(n,x);$trace<<n;$trace<<x;self;end
             private :method_missing
            end
            $trace=[];x=PlusMissing.new;r=[1,2].sum(x);puts r.equal?(x),$trace
            class PairMissing < BasicObject
             def method_missing(n,x);$trace<<n;$trace<<x;['p','q'];end
             private :method_missing
            end
            $trace=[];puts [PairMissing.new].sum;puts $trace
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["generic", case_generic, "fc2c18deec36773a86670efd7863c0db4da5c33917337344a84c68598ed5c121", json, optimize];
        const string case_huge_warning = """
            class << Warning
             def warn(message);puts 'warning';puts message;end
            end
            huge=2**2000
            puts 1.0+huge;puts huge+1.0;puts [1.0,huge].sum;puts [huge,1.0].sum
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["huge-warning", case_huge_warning, "500702317f85c1b55234e03e797405d69a7d60f0c58b906d55315ed298f4761f", json, optimize];
        const string case_live = """
            ['grow','clear','replace','recurse'].each do |action|
             a=[1,2,3];n=0;r=a.sum do |x|
             puts x;n+=1
             if n==1
             if action=='grow';a<<4;elsif action=='clear';a.clear;elsif action=='replace';a.replace([9,8]);else;puts a.sum;end
             end
             x
             end
             puts action,r,a
            end
            puts([1,2].sum {|x|break 71});puts([1,2].sum {|x|next x+1})
            n=0;puts([1,2].sum {|x|n+=1;redo if n==1;x});puts n
            def returning_sum;[1,2].sum {|x|return 72};end;puts returning_sum
            puts catch(:s) {[1,2].sum {|x|throw :s,73}}
            begin;[1,2].sum {|x|raise 'stop'};rescue RuntimeError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["live", case_live, "124e59c6e61d7a313b954b6e9108a2659f2eb7b6b2e9c4d656cd5ae0faafb970", json, optimize];
        const string case_overrides = """
            class Integer
             def +(o);puts 'integer+';99;end
            end
            class Float
             def +(o);puts 'float+';88;end
            end
            puts [1,2,3].sum;puts [4611686018427387903,1,9223372036854775808].sum
            puts [1.0e16,1.0,-1.0e16].sum;puts [1.0,2.0].sum(0.0)
            puts 1+2;puts 1+2.5;puts 1.5+2
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["overrides", case_overrides, "aab46a88b3d8473c83f89fe9abe54282b241dd9d90edd7f01039c079e14f4a3a", json, optimize];
        const string case_symbol_errors = """
            [:'two words',:'@',:'a:b',:'',:"a\nb"].each {|s|[1,9223372036854775808,1.5].each {|x|begin;puts x+s;rescue TypeError=>e;puts e.message;end}}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["symbol-errors", case_symbol_errors, "9a223e0818fe25b012197f23c3ec602960398ad345a149154d1d7c5864075e73", json, optimize];
        const string case_warning_active = """
            class << Warning
             def warn(message);$warnings+=1;puts message.class;end
            end
            $warnings=0;huge=2**2000
            puts 1.0+huge;puts huge+1.0;puts [1.0,huge].sum;puts [huge,1.0].sum;puts $warnings
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["warning-active", case_warning_active, "bef3fed0f6af28a0a234392686b17e1c9943195f17c8ef66e1a062c58dd449f9", json, optimize];
        const string case_warning_default_coerce = """
            class << Warning
             def warn(message);puts 'warning';$warning_count+=1;end
            end
            class WarnDefaultFloat < Numeric
             def to_f;puts 'to_f';2.5;end
             private :to_f
            end
            $warning_count=0;huge=2**2000
            puts huge+WarnDefaultFloat.new;puts [huge,WarnDefaultFloat.new].sum
            puts $warning_count
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["warning-default-coerce", case_warning_default_coerce, "ecfa04f26e352e730f4270a6262c33bdb768d5f4d81e52097c7c0645c51afa9f", json, optimize];
        const string case_warning_live = """
            class << Warning
             def warn(message);puts 'warn';if $fail;raise 'warn error';else;$a.clear;end;end
            end
            huge=2**2000;$fail=false;$a=[1.0,huge,7];puts $a.sum;puts $a.length
            $fail=true;begin;puts [1.0,huge].sum;rescue RuntimeError=>e;puts e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["warning-live", case_warning_live, "bc0b5f5b9080b7382136c6f1898ebf6f7400e524b1cc1a657cddcef14e92a458", json, optimize];
    }
    [Theory]
    [MemberData(nameof(Cases))]
    public void Native(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        if (name is "warning-active" or "warning-live" or "warning-default-coerce")
        {
            // Native ran the EXACT script under -w; the special Ruby global API
            // retains its existing bound. Seed actual state before target Prepare.
            var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
            using var setup = runtime.PrepareBytecode("$sum_verbose_seed=true", useJson: json);
            setup.Execute();
            globals["$VERBOSE"] = globals["$sum_verbose_seed"];
        }
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedFrozenSubclassUsesLogicalCountWithoutWrite(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string text) { using var code = runtime.PrepareBytecode(text, useJson: json); code.Execute(); }
        Run("class SumSub < Array;end;$sub=SumSub;$seed=[2,3,99]");
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
        var type = Reference(globals["$seed"]!).GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var owns = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var ctor = type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single();
        var valueType = globals["$seed"]!.GetType();
        var wrap = valueType.GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var count in new[] { 0, 1, 2 })
        {
            var borrowed = (Array)buffer.GetValue(Reference(globals["$seed"]!))!;
            var original = borrowed.Cast<object>().ToArray();
            var target = ctor.Invoke([Reference(globals["$sub"]!), borrowed]);
            type.GetProperty("Count")!.SetValue(target, count);
            frozen.SetValue(target, true);
            globals["$a"] = wrap.Invoke(null, [target]);
            var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => (f, f.GetValue(target))).ToArray();
            Run("puts $a.sum;puts $a.sum {|x|x+1};puts $a.class.equal?($sub)");
            Assert.Same(borrowed, buffer.GetValue(target));
            Assert.False((bool)owns.GetValue(target)!);
            Assert.True((bool)frozen.GetValue(target)!);
            Assert.Equal(original, borrowed.Cast<object>().ToArray());
            foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(target));
        }
        Assert.Equal("0\n0\ntrue\n2\n3\ntrue\n5\n7\ntrue\n", output.ToString());
    }
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
