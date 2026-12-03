using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayMinMaxTests
{
    public static IEnumerable<object[]> Cases()
    {
        const string basic = """
            [[],[3],[3,1,2],[nil],[false],['b','a'],[2.5,1.5],[-0.0,0.0],[9223372036854775808,2,-9223372036854775809]].each do |a|
             puts 'case';r=a.minmax;puts r.class,r.length,r
             r=a.minmax {|x,y|x<=>y};puts r.class,r.length,r
            end
            begin;[].minmax(nil);rescue ArgumentError=>e;puts e.class,e.message;end
            begin;[].minmax(1,2) {|x,y|raise 'block'};rescue ArgumentError=>e;puts e.class,e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["basic", basic, "eef62a9dc9fdfe54c56bec950df4f32ea8aba977dfc359bfdda6cfcb7ed4a3d6", json, optimize];
        const string controls = """
            puts([3,2,1].minmax {|x,y|break 77})
            puts([3,2,1].minmax {|x,y|next x<=>y})
            count=0;r=[3,2,1].minmax {|x,y|count+=1;redo if count==1;x<=>y};puts r,count
            begin;[3,2,1].minmax {|x,y|raise 'pair error'};rescue RuntimeError=>e;puts e.message;end
            def pair_return;[3,2,1].minmax {|x,y|return 88};end
            puts pair_return
            class ControlPair
             include Enumerable
             def each
              begin
               yield 3
               yield 2
              ensure
               puts 'ensure'
              end
             end
            end
            puts(ControlPair.new.minmax {|x,y|break 99})
            begin;ControlPair.new.minmax {|x,y|raise 'comparison'};rescue RuntimeError=>e;puts e.message;end
            puts catch(:done) {[3,2,1].minmax {|x,y|throw :done,101}}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["controls", controls, "c7a129ace930fcd7c448ab5dcc97dbcbcf4f0a56ce52a9307288862803926c79", json, optimize];
        const string live = """
            ['grow','clear','replace','raise'].each do |action|
             $a=[3,2,1];calls=0
             begin
              r=$a.minmax do |x,y|
               puts "cmp#{x}:#{y}";calls+=1
               if calls==1
                if action=='grow';$a<<0
                elsif action=='clear';$a.clear
                elsif action=='replace';$a.replace([9,8,7,6,5])
                elsif action=='raise';$a<<0;raise 'comparison error'
                end
               end
               x<=>y
              end
              puts r
             rescue RuntimeError=>e;puts e.message
             end
             puts $a.length
            end
            class TwoPassPair
             def initialize(id);@id=id;end
             def id;@id;end
             def <=>(other)
              puts "cmp#{@id}:#{other.id}";$calls+=1
              $a<<TwoPassPair.new(0) if $calls==1
              @id<=>other.id
             end
            end
            $a=[TwoPassPair.new(3),TwoPassPair.new(2),TwoPassPair.new(1)];$calls=0;r=$a.minmax;puts r[0].id,r[1].id,$a.length
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["live", live, "c61bcd0725e398efcc160c3f3143599c88ac63f2b038483b2f37dca70442ef6d", json, optimize];
        const string order = """
            class PairItem
             def initialize(k,i);@k=k;@i=i;end
             def key;@k;end
             def id;@i;end
             def <=>(other);$trace << "#{@i}:#{other.id}";@k<=>other.key;end
             private :<=>
            end
            class PairEach
             include Enumerable
             def initialize(a);@a=a;end
             def each;@a.each {|v|yield v};end
             private :each
            end
            [[],[1],[2,0],[2,0,1],[2,0,2,1,0,2,1,0],[1,1,1,1,1,1,1],[4,1,2,3,0]].each do |keys|
             a=[];i=0;keys.each {|k|a<<PairItem.new(k,i);i+=1}
             [false,true].each do |generic|
              [false,true].each do |block|
               $trace=[];r=nil;x=a;x=PairEach.new(a) if generic
               if block;r=x.minmax {|u,v|$trace<<"#{u.id}:#{v.id}";u.key<=>v.key};else;r=x.minmax;end
               puts "generic=#{generic};block=#{block}",$trace.join(',');puts r[0].id,r[1].id if r[0]!=nil
              end
             end
            end
            trace=[];calls=0;r=[0,1,2,3,4,5,6].minmax {|x,y|trace<<"#{x}:#{y}";calls+=1;(calls%3)-1};puts trace.join(','),r
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["order", order, "7aea42a74f56bc7855227636e4d4dc1034874abe9a398b273e18f62b09fec596", json, optimize];
        const string ownership = """
            module PairBetween
             def minmax;puts 'between';super;end
            end
            class Array
             include PairBetween
             def min;raise 'min override';end
             def max;raise 'max override';end
             def each;puts 'each override';yield 9;yield 4;yield 7;end
            end
            module PairAbove
             def minmax;puts 'above';super;end
            end
            class Array;prepend PairAbove;end
            puts [3,1,2].minmax
            puts [3,1,2].minmax {|x,y|puts "cmp#{x}:#{y}";x<=>y}
            module PairBetween
             def minmax;puts 'new between';55;end
             private :minmax
            end
            puts [3,1,2].minmax {|x,y|raise 'not called'}
            module Enumerable
             def minmax;puts 'new enumerable';66;end
            end
            class Array
             include Enumerable
            end
            puts [3,1,2].minmax
            puts [3,1,2].minmax {|x,y|0}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["ownership", ownership, "923385d034099809e5dbf5fbff3eebdc769e2b90066ec6a80aeb8b675a0bde20", json, optimize];
        const string packing = """
            class YieldPair
             include Enumerable
             def each
              yield
              yield 2
              yield 3,4
              yield [5,6]
              yield 7,8,9
             ensure
              puts 'each ensure'
             end
             private :each
            end
            r=YieldPair.new.minmax {|a,b|puts 'cmp',a.class,a,b.class,b;0};puts 'result',r[0].class,r[1].class
            class NoPair
             include Enumerable
             def method_missing(name);puts name;yield 8;yield 3;end
             private :method_missing
            end
            puts NoPair.new.minmax
            puts NoPair.new.minmax {|x,y|x<=>y}
            h={b:2,a:1,c:3};r=h.minmax;puts r[0],r[1]
            r=h.minmax {|a,b|a[1]<=>b[1]};puts r[0],r[1]
            puts [3,1,2].each.minmax
            puts [3,1,2].each.minmax {|x,y|x<=>y}
            class NoEachPair;include Enumerable;end
            begin;NoEachPair.new.minmax;rescue NoMethodError=>e;puts e.class;end
            begin;YieldPair.new.minmax(1);rescue ArgumentError=>e;puts e.class,e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["packing", packing, "3a6d905a6adba138620bca87369e87ec116e10d3af6bc813a60ce74bea370ab6", json, optimize];
        const string pass_order = """
            class PassPair
             def initialize(n);@n=n;end
             def id;@n;end
             def <=>(other)
              puts "cmp#{@n}:#{other.id}";$calls+=1
              $a.replace([PassPair.new(9),PassPair.new(8)]) if $mutate && $calls==1
              @n<=>other.id
             end
            end
            [false,true].each do |change|
             $a=[PassPair.new(3),PassPair.new(1),PassPair.new(5),PassPair.new(0)];$calls=0;$mutate=change
             r=$a.minmax;puts 'result',r[0].id,r[1].id,$a.length
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["pass-order", pass_order, "8bbcf3acc3e382b85ce9941520193ce6ce3121068830dcecbaa8a634cead8ee3", json, optimize];
        const string reentry = """
            class ReenterPair
             include Enumerable
             def each
              $resume=->(v){yield v}
              yield 4
              yield 2
              yield 3
             ensure
              puts 'each ensure'
             end
            end
            calls=0;r=ReenterPair.new.minmax do |a,b|
             puts "cmp#{a}:#{b}";calls+=1
             $resume.call(9) if calls==1
             a<=>b
            end
            puts 'result',r
            puts 'retained',$resume.call(0)
            class EnsurePair
             include Enumerable
             def each
              yield 3
              yield 1
             ensure
              yield 2
              yield 4
              puts 'ensure done'
             end
            end
            puts EnsurePair.new.minmax {|x,y|puts "cmp#{x}:#{y}";x<=>y}
            outer=0;r=[3,1,2].minmax {|x,y|outer+=1;puts [9,8,7].minmax {|a,b|a<=>b} if outer==1;x<=>y};puts r,outer
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["reentry", reentry, "e9e14912f02d54f74c312cedb148bbd8d5bc494c235592bee4896b2509a08b43", json, optimize];
        const string signs = """
            [nil,false,true,'bad',:bad,String,Array,Module,Object,{},[]].each do |v|
             begin;puts [3,2,1].minmax {|x,y|v};rescue ArgumentError,TypeError,NoMethodError=>e;puts e.class;end
            end
            class PairSign
             def initialize(n);@n=n;end
             def >(o);puts '>';@n>0;end
             def <(o);puts '<';@n<0;end
             private :>
             private :<
            end
            [-1,0,1].each {|n|puts [3,2,1].minmax {|x,y|PairSign.new(n)}}
            class MissingPair < BasicObject
             def method_missing(name,other);$trace<<name;0;end
             private :method_missing
            end
            $trace=[];a=MissingPair.new;b=MissingPair.new;r=[a,b].minmax;puts $trace.join(',');puts r[0].equal?(a),r[1].equal?(a)
            class MissingPairSign < BasicObject
             def method_missing(name,other);$trace<<name;false;end
             private :method_missing
            end
            $trace=[];puts [3,2,1].minmax {|x,y|MissingPairSign.new};puts $trace.join(',')
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["signs", signs, "85528ad4c533b8765571d718f891e5a0a4d8e070f608082674577b1bb9e69ba4", json, optimize];
        const string keywordYield = """
            def minmax_tag(entry = :missing, k: :missing)
              "#{entry.class}:#{k}"
            end

            def minmax_shape(entry = :missing, k: :missing)
              return "keyword:#{k}" if k != :missing
              return 'nil' if entry.nil?
              return "#{entry[0].class}/#{minmax_tag(entry[1])}" if entry.class == Array
              minmax_tag(entry)
            end

            $minmax_keyword = {k: 'shallow'}
            $minmax_positional = {k: 'positional'}
            class KeywordMinMaxEntries
              include Enumerable
              def each
                yield **$minmax_keyword
                yield $minmax_positional, **{}
                yield **{}
                yield nil
                yield :tail, **$minmax_keyword
              end
              private :each
            end

            seen = []
            pair = KeywordMinMaxEntries.new.minmax do |left, right|
              seen << [left, right]
              puts "#{minmax_shape(left)} #{minmax_shape(right)}"
              0
            end
            puts seen.size, seen[0][1].equal?($minmax_positional), seen[4][0].equal?(seen[5][0])
            puts pair[0].equal?(pair[1]), pair[0].equal?(seen[0][0]), pair[0].equal?($minmax_keyword)
            puts pair[0][:k].equal?($minmax_keyword[:k]), minmax_tag(pair[1])

            array = [8, 4]
            class << array
              def each
                yield **{}
                yield **$minmax_keyword
              end
              private :each
            end
            puts array.minmax
            array.minmax { |left, right| puts left.nil?, minmax_tag(right); 0 }
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["yielded-keyword-arguments", keywordYield, "3fa23529251af3d5fe0e7d27efdb198f49594c6c2ad273a48235f698f22a905a", json, optimize];
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void Native(string name, string source, string expected, bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedUsesCurrentEachAndDynamicSuper(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[3,1,2]");
        using var query = runtime.PrepareBytecode("puts $a.minmax;puts $a.minmax {|x,y|x<=>y}", useJson: json);
        query.Execute(); Assert.Equal("1\n3\n1\n3\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def each;yield 8;yield 4;end;private :each;end");
        query.Execute(); Assert.Equal("1\n3\n4\n8\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("module Enumerable;def minmax;77;end;private :minmax;end");
        query.Execute(); Assert.Equal("1\n3\n77\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("module CurrentPairBetween;def minmax;88;end;end;class Array;include CurrentPairBetween;end");
        query.Execute(); Assert.Equal("1\n3\n88\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("module CurrentPairAbove;def minmax;super;end;end;class Array;prepend CurrentPairAbove;end");
        query.Execute(); Assert.Equal("1\n3\n88\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def minmax;99;end;end");
        query.Execute(); Assert.Equal("99\n99\n", output.ToString());
    }
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void BorrowedFrozenSpareAndResultIdentity(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Ref(string name) => globals[name]!.GetType().GetProperty("Reference")!.GetValue(globals[name])!;
        Run("class MinMaxSub < Array;end;$sub=MinMaxSub;$seed=[3,1,2];$warm='é';$warm.valid_encoding?;$warm.ascii_only?");
        var type = Ref("$seed").GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var ownership = type.GetField("ownsBuffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var frozen = type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var constructor = type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var implicitValue = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!;
        foreach (var owned in new[] { false, true })
        {
            var borrowed = (Array)buffer.GetValue(Ref("$seed"))!;
            var borrowedBefore = borrowed.Cast<object>().ToArray();
            var array = constructor.Invoke([Ref("$sub"), borrowed]);
            globals["$a"] = implicitValue.Invoke(null, [array]);
            if (owned) Run("$a.push(8,9,10,11,12,13,14,15);$a.pop(8)");
            Run("class << $a;def marker;@tag;end;def seed;@tag=7;end;end;$a.seed");
            frozen.SetValue(array, true);
            var originalBuffer = (Array)buffer.GetValue(array)!;
            var original = originalBuffer.Cast<object>().ToArray();
            var owns = ownership.GetValue(array);
            Run("$r=$a.minmax;raise 'pair' if $r!=[1,3] || $r.class!=Array || $r.equal?($a);$b=$a.minmax {|x,y|x<=>y};raise 'block' if $b!=[1,3] || $b.equal?($r);$r<<8;raise 'meta' if $a.class!=MinMaxSub || $a.marker!=7");
            Assert.Same(originalBuffer, buffer.GetValue(array));
            Assert.Equal(original, originalBuffer.Cast<object>().ToArray());
            Assert.Equal(owns, ownership.GetValue(array));
            Assert.Equal(borrowedBefore, borrowed.Cast<object>().ToArray());
        }
        Run("$x=Object.new;$a=[$x];$r=$a.minmax;raise 'shallow' if !$r[0].equal?($x);$s=[$warm];$s.minmax;$s.minmax {|x,y|x<=>y}");
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
