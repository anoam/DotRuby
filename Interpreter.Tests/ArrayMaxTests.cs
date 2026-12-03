using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayMaxTests
{
    public static IEnumerable<object[]> Cases()
    {
        const string basic = """
            [[],[3],[3,1,2],[nil],[false],['b','a'],[2.5,1.5],[-0.0,0.0],[9223372036854775808,2,-9223372036854775809]].each do |a|
             puts 'case';r=a.max;puts r.class,r
             puts(a.max(nil)==r)
             [0,1,2,4].each {|n|r=a.max(n);puts r.class,r.length;r.each {|v|puts v.class,v}}
            end
            begin;[].max(1,2);rescue ArgumentError=>e;puts e.class,e.message;end
            [nil,false,true,'x',[],Object.new].each do |v|
             begin;puts [1,v].max;rescue ArgumentError,NoMethodError=>e;puts e.class;end
            end
            [0.0/0.0,1.5].each do |v|
             begin;puts [v,0.0/0.0].max;rescue ArgumentError=>e;puts e.class,e.message;end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["basic", basic, "909f2b4dd604f7960395bfedb3b4dd418299f3e4ecda9c4c77ecffd5ceaca435", json, optimize];
        const string boundaries = """
            class BoundaryItem;def <=>(other);0;end;end
            a=BoundaryItem.new;b=BoundaryItem.new
            class Array;private :max;end
            puts 'static';begin;[3,1,2].max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'empty';begin;[].max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'dynamic';begin;[a,b].max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'nested-splat';begin;[a,*[b]].max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'runtime-splat';begin;[a,*([b].to_a)].max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'safe';begin;[a,b]&.max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'static63';begin;[a,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,b].max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'static64';begin;[a,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,b].max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'n256';begin;[a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a].max;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'n257';begin;[a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a].max;puts 'ok';rescue NoMethodError;puts 'private';end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["boundaries", boundaries, "be6cc7118aed2b36a13b2e21911eb0d8f41ba57b7d753cba0fc1f575812fe490", json, optimize];
        const string callbacks = """
            class MaxSign
             def initialize(v);@v=v;end
             def >(z);puts 'greater';@v>0;end
             def <(z);puts 'less';@v<0;end
             private :>
             private :<
            end
            class MaxCompare
             def initialize(v);@v=v;end
             def <=>(o);puts 'cmp';@v;end
             private :<=>
            end
            [nil,false,true,'bad',0,9223372036854775808,-9223372036854775809,0.0,MaxSign.new(-1),MaxSign.new(0),MaxSign.new(1)].each do |v|
             [nil,1,2].each do |n|
              begin;r=[MaxCompare.new(v),0].max(n);puts r.class;rescue ArgumentError,NoMethodError=>e;puts e.class;end
              begin;r=[3,2].max(n) {|x,y|v};puts r.class;rescue ArgumentError,NoMethodError=>e;puts e.class;end
             end
            end
            [nil,1,2].each do |n|
             $a=[3,2,1];calls=0;r=$a.max(n) {|x,y|calls+=1;$a<<0 if calls==1;x<=>y};puts r,calls,$a.length
             $a=[3,2,1];calls=0;r=$a.max(n) {|x,y|calls+=1;$a.clear;x<=>y};puts r,calls,$a.length
             $a=[3,2,1];calls=0;r=$a.max(n) {|x,y|calls+=1;$a.replace([9,8,7,6]) if calls==1;x<=>y};puts r,calls,$a.length
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["callbacks", callbacks, "03619867a5c9cedaa3dd0fbf5a629ba31d70641c8cbb3bbe16696b2e9ed564b9", json, optimize];
        const string context_splats = """
            class Array;private :max;end
            a=3;b=1;c=2
            begin;puts [a,*[b,c]].max;rescue NoMethodError;puts 'private';end
            begin;puts [a,*([b,c])].max;rescue NoMethodError;puts 'private';end
            begin;puts [a,*(17;[b,c])].max;rescue NoMethodError;puts 'private';end
            begin;puts [a,*(puts('effect');[b,c])].max;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b]),c].max;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b]),*[]].max;rescue NoMethodError;puts 'private';end
            begin;puts [*[],*([a,b])].max;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b]),*([c])].max;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b])].max;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,*([b,c])])].max;rescue NoMethodError;puts 'private';end
            begin;puts [a,*[]].max;rescue NoMethodError;puts 'private';end
            begin;puts [*[],a].max;rescue NoMethodError;puts 'private';end
            begin;puts [a,*[],a].max;rescue NoMethodError;puts 'private';end
            begin;puts [*[]].max;rescue NoMethodError;puts 'private';end
            begin;puts [*[*[]]].max;rescue NoMethodError;puts 'private';end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["context-splats", context_splats, "6644254ae3776f3e5879e7ab940b415d2be33d0e517297cd2540d3a47271ffc6", json, optimize];
        const string controls = """
            [nil,1,2,9].each do |n|
             puts([3,2,1].max(n) {|x,y|break 77})
             puts([3,2,1].max(n) {|x,y|next x<=>y})
             count=0;r=[3,2,1].max(n) {|x,y|count+=1;redo if count==1;x<=>y};puts r,count
             begin;[3,2,1].max(n) {|x,y|raise 'max error'};rescue RuntimeError=>e;puts e.message;end
             outer=0;r=[3,2,1].max(n) {|x,y|outer+=1;puts [2,1].max(1) if outer==1;x<=>y};puts r,outer
            end
            def max_return(n);[3,2,1].max(n) {|x,y|return 88};end
            puts max_return(nil),max_return(1)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["controls", controls, "3426f084ee78431d30073eaf85f58383ce2ac4c63d78a2b808dd84ef864e959e", json, optimize];
        const string count = """
            class MaxCount
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';$a << 0;@n;end
             private :to_int
             def to_i;raise 'wrong protocol';end
            end
            [-1,0,1,4,2.9,-0.9,288230376151711744,1152921504606846976,2305843009213693951,2305843009213693952,9223372036854775808,false,'x',nil].each do |v|
             $a=[3,1,2]
             begin;r=$a.max(v);puts r.class;r.each {|x|puts x} if r.class==Array;rescue ArgumentError,TypeError,RangeError=>e;puts e.class,e.message;end
             puts $a.length
            end
            [-1,0,1,4,1.0,nil].each do |v|
             $a=[3,1,2]
             begin;r=$a.max(MaxCount.new(v));puts r.class,r;rescue ArgumentError,TypeError=>e;puts e.class,e.message;end
             puts $a.length
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["count", count, "0248db2ab65ef3e6944039a3c4fd99863751a2fecfd28199f0de90cac8d0f082", json, optimize];
        const string default_live = """
            class DefaultMaxMutation
             def initialize(action);@action=action;end
             def <=>(other)
              puts "cmp:#{other}"
              if @action=='grow';$a<<0
              elsif @action=='clear';$a.clear
              elsif @action=='replace';$a.replace([9,8,7,6])
              elsif @action=='raise';$a<<0;raise 'comparison error'
              end
              -1
             end
             private :<=>
            end
            ['grow','clear','replace','raise'].each do |action|
             $a=[DefaultMaxMutation.new(action),2,1]
             begin;puts $a.max;rescue RuntimeError=>e;puts e.message;end
             puts $a.length
            end
            class MaxFallback
             def coerce(other);puts 'coerce';$a<<0;[4,3];end
            end
            $a=[3,2,MaxFallback.new,1];puts $a.max,$a.length
            class Array
             def length;raise 'length';end
             def size;raise 'size';end
             def each;raise 'each';end
             def [](i);raise 'index';end
            end
            x=[3,1,2];puts x.max;puts x.max(2)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["default-live", default_live, "3cf9429da8991c6073c0798ceffe31bf9a52653b67e19a6743ff565082bd2acc", json, optimize];
        const string guards = """
            a='b';b='a';class << a;def <=>(o);puts 'singleton';-1;end;end
            x=[a,b];puts x.max,x.max(1)
            a='b';b='a';class << b;def <=>(o);puts 'right singleton';1;end;end
            x=[a,b];puts x.max,x.max(1)
            class Integer;private :<=>;end
            puts [3,1,2].max,[3,1,2].max(2)
            class Float;private :<=>;end
            puts [3.0,1.0,2.0].max,[3.0,1.0,2.0].max(2)
            class String;private :<=>;end
            puts ['b','a'].max,['b','a'].max(1)
            module MaxOverride
             def <=>(other);puts 'override';0;end
             private :<=>
            end
            class Integer;prepend MaxOverride;end
            class Float;prepend MaxOverride;end
            class String;prepend MaxOverride;end
            puts [3,1,2].max,[3,1,2].max(2)
            puts [3.0,1.0,2.0].max,[3.0,1.0,2.0].max(2)
            puts ['b','a'].max,['b','a'].max(1)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["guards", guards, "b2890e140c8535cceb678a0fceadd16b766836659529ffb5192987a70551be3f", json, optimize];
        const string literal = """
            class LiteralMaxItem
             def initialize(i);@i=i;end
             def id;@i;end
             def <=>(other);puts "cmp#{@i}:#{other.id}";0;end
            end
            a=LiteralMaxItem.new(1);b=LiteralMaxItem.new(2)
            puts [a,b].max.id
            x=[a,b];puts x.max.id
            puts [a,b].max(nil).id
            puts [a,b].max {|x,y|puts "block#{x.id}:#{y.id}";0}.id
            puts [].max
            puts [a,b]&.max.id
            puts ([a,b]).max.id
            puts (0;[a,b]).max.id
            puts [*x].max.id
            class Array;private :max;end
            begin;puts [a,b].max.id;rescue NoMethodError;puts 'private literal';end
            begin;puts x.max.id;rescue NoMethodError;puts 'private variable';end
            begin;puts [a,b]&.max.id;rescue NoMethodError;puts 'private safe';end
            class Array
             def max;puts 'replacement';self[0];end
            end
            puts [a,b].max.id
            module LiteralMaxPrepend
             def max;puts 'prepend';super;end
            end
            class Array;prepend LiteralMaxPrepend;end
            puts [a,b].max.id
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["literal", literal, "8008e77a71d2578394616268fb5c2072e1d112ac51d7c6f889c69904fcba3c6c", json, optimize];
        const string missing = """
            class MaxMissing < BasicObject
             def method_missing(name,other);$trace<<name;0;end
             private :method_missing
            end
            class MaxMissingSign < BasicObject
             def method_missing(name,other);$trace<<name;false;end
             private :method_missing
            end
            [nil,1,2].each do |n|
             $trace=[];a=MaxMissing.new;r=[a,MaxMissing.new,MaxMissing.new].max(n);puts $trace.join(',');puts(r==a) if n==nil
             $trace=[];r=[3,2,1].max(n) {|x,y|MaxMissingSign.new};puts $trace.join(',');puts r
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["missing", missing, "25e642022f3637a7aef956c029df0d47f0c33a1269e6e1032610c54e9a44863d", json, optimize];
        const string parentheses = """
            class Array;private :max;end
            a=3;b=1
            begin;puts [(3),(1)].max;rescue NoMethodError;puts 'private';end
            begin;puts [((3)),((1))].max;rescue NoMethodError;puts 'private';end
            begin;puts [*([3,1])].max;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b])].max;rescue NoMethodError;puts 'private';end
            begin;puts [*(begin;[a,b];end)].max;rescue NoMethodError;puts 'private';end
            begin;puts [*(0;[a,b])].max;rescue NoMethodError;puts 'private';end
            begin;puts [*(puts('effect');[a,b])].max;rescue NoMethodError;puts 'private';end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["parentheses", parentheses, "5601b1516d5199833aabe43749baaffc4f636179181486db3a9ad16fc94cff8b", json, optimize];
        const string selection = """
            class MaxItem
             def initialize(k,i);@k=k;@i=i;end
             def key;@k;end
             def id;@i;end
             def <=>(other);$trace << "#{@i}:#{other.id}";@k<=>other.key;end
             private :<=>
            end
            [[2,0,1],[2,0,2,1,0,2,1,0],[3,0,2,1,3,0,2,1,3,0,2,1,3,0,2,1], [1,1,1,1,1,1,1,1,1]].each do |keys|
             a=[];i=0;keys.each {|k|a<<MaxItem.new(k,i);i+=1}
             [nil,1,2,3,30].each do |n|
              [false,true].each do |block|
               $trace=[]
               if block;r=a.max(n) {|x,y|$trace<<"#{x.id}:#{y.id}";x.key<=>y.key}
               else;r=a.max(n)
               end
               puts "n=#{n};block=#{block}";puts $trace.join(',')
               if n==nil;puts r.id;else;puts r.map {|x|x.id}.join(',');end
              end
             end
            end
            # Stateful and nontransitive callbacks exercise the selection/sort schedule.
            a=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15]
            trace=[];calls=0;r=a.max(3) {|x,y|trace<<"#{x}:#{y}";calls+=1;(calls%3)-1};puts trace.join(','),r.join(',')
            trace=[];r=a.max(5) {|x,y|trace<<"#{x}:#{y}";(x%3)<=> (y%3)};puts trace.join(','),r.join(',')
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["selection", selection, "2c9ce36be9dea34a5f58b720a304e3a604c1b47ef1daec147161d683d7d85086", json, optimize];
        const string sign_defaults = """
            ['bad',:bad,String,Array,Module,Object,{},[],false,true].each do |value|
             [nil,1,2].each do |n|
              begin;r=[3,2].max(n) {|x,y|value};puts r;rescue ArgumentError,TypeError,NoMethodError=>e;puts e.class;end
             end
            end
            class String;def >(other);puts 'string greater';false;end;private :>;end
            class Symbol;def >(other);puts 'symbol greater';false;end;private :>;end
            ['bad',:bad].each do |value|
             begin;puts [3,2].max(nil) {|x,y|value};rescue ArgumentError=>e;puts e.class;end
            end
            module Comparable
             def <(other);puts 'comparable less';true;end
             private :<
            end
            ['bad',:bad].each {|value|puts [3,2].max(nil) {|x,y|value}}
            class Module;def >(other);puts 'module greater';false;end;private :>;end
            begin;puts [3,2].max(nil) {|x,y|Array};rescue TypeError=>e;puts e.class,e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["sign-defaults", sign_defaults, "7664567f7c8e5ce96812193e9843f9229dc8be2f61a44ac5d270b6f3eb89b34a", json, optimize];
        const string sign_super = """
            module MaxSignSuper
             def >(other);puts 'greater super';super;end
             def <(other);puts 'less super';super;end
            end
            class String;prepend MaxSignSuper;end
            class Symbol;prepend MaxSignSuper;end
            class Module;prepend MaxSignSuper;end
            ['x',:x,Array].each do |value|
             begin;puts [3,2].max(nil) {|x,y|value};rescue ArgumentError,TypeError=>e;puts e.class;end
            end
            module MaxCompareSuper
             def <=>(other);puts 'compare super';super;end
             private :<=>
            end
            class Symbol;prepend MaxCompareSuper;end
            class Module;prepend MaxCompareSuper;end
            a=[:b,:a];puts a.max,a.max(1)
            a=[Array,Object];puts a.max==Array;puts a.max(1)[0]==Array
            module OtherMaxModule;end
            class MaxDescendant;include OtherMaxModule;end
            puts Array>Object,Array<Object,Array>Array,Array<Array
            puts(MaxDescendant<OtherMaxModule);puts(OtherMaxModule>MaxDescendant)
            puts(Array>String).class
            class SignMissingBase < BasicObject
             def method_missing(name,other);$sign_trace<<name;false;end
             private :method_missing
            end
            class SignComparable
             include Comparable
             def <=>(other);puts 'nested comparison';SignMissingBase.new;end
             private :<=>
            end
            $sign_trace=[];puts [3,2].max(nil) {|x,y|SignComparable.new};puts $sign_trace.join(',')
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["sign-super", sign_super, "bffdfb85934eba04bc67023ead8f01474e04b88cd88bb1d872b63fd6a0c7550b", json, optimize];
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
    public void BorrowedFrozenSpareAndResultIdentity(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Ref(string name) => globals[name]!.GetType().GetProperty("Reference")!.GetValue(globals[name])!;
        Run("class MaxSub < Array;end;$sub=MaxSub;$seed=[3,1,2];$warm='é';$warm.valid_encoding?;$warm.ascii_only?");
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
            Run("raise 'scalar' if $a.max!=3;raise 'block' if $a.max {|x,y|x<=>y}!=3;$r=$a.max(9);raise 'result' if $r!=[3,2,1] || $r.class!=Array || $r.equal?($a);$z=$a.max(0);raise 'zero' if $z.class!=Array || $z.length!=0;$r<<8;raise 'meta' if $a.class!=MaxSub || $a.marker!=7");
            Assert.Same(originalBuffer, buffer.GetValue(array));
            Assert.Equal(original, originalBuffer.Cast<object>().ToArray());
            Assert.Equal(owns, ownership.GetValue(array));
            Assert.Equal(borrowedBefore, borrowed.Cast<object>().ToArray());
        }
        Run("$x=Object.new;$a=[$x];$r=$a.max(1);raise 'shallow' if !$r[0].equal?($x);$s=[$warm];$s.max;$s.max(1)");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedUsesCurrentDefinitions(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[3,1,2]");
        using var query = runtime.PrepareBytecode("puts $a.max;puts [3,1,2].max;puts $a.max(2)", useJson: json);
        query.Execute(); Assert.Equal("3\n3\n3\n2\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Integer;def <=>(o);0;end;private :<=>;end");
        query.Execute(); Assert.Equal("3\n3\n3\n1\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def max(n=nil);puts 'current';77;end;end");
        query.Execute(); Assert.Equal("current\n77\ncurrent\n77\ncurrent\n77\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
