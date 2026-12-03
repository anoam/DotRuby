using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayMinTests
{
    public static IEnumerable<object[]> Cases()
    {
        const string basic = """
            [[],[3],[3,1,2],[nil],[false],['b','a'],[2.5,1.5],[-0.0,0.0],[9223372036854775808,2,-9223372036854775809]].each do |a|
             puts 'case';r=a.min;puts r.class,r
             puts(a.min(nil)==r)
             [0,1,2,4].each {|n|r=a.min(n);puts r.class,r.length;r.each {|v|puts v.class,v}}
            end
            begin;[].min(1,2);rescue ArgumentError=>e;puts e.class,e.message;end
            [nil,false,true,'x',[],Object.new].each do |v|
             begin;puts [1,v].min;rescue ArgumentError,NoMethodError=>e;puts e.class;end
            end
            [0.0/0.0,1.5].each do |v|
             begin;puts [v,0.0/0.0].min;rescue ArgumentError=>e;puts e.class,e.message;end
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["basic", basic, "c362fda46d0d0eb1acca70393b909760336ae6dc4ab719426373ba615d50c994", json, optimize];
        const string boundaries = """
            class BoundaryItem;def <=>(other);0;end;end
            a=BoundaryItem.new;b=BoundaryItem.new
            class Array;private :min;end
            puts 'static';begin;[3,1,2].min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'empty';begin;[].min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'dynamic';begin;[a,b].min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'nested-splat';begin;[a,*[b]].min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'runtime-splat';begin;[a,*([b].to_a)].min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'safe';begin;[a,b]&.min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'static63';begin;[a,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,b].min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'static64';begin;[a,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,1,b].min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'n256';begin;[a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a].min;puts 'ok';rescue NoMethodError;puts 'private';end
            puts 'n257';begin;[a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a,a].min;puts 'ok';rescue NoMethodError;puts 'private';end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["boundaries", boundaries, "be6cc7118aed2b36a13b2e21911eb0d8f41ba57b7d753cba0fc1f575812fe490", json, optimize];
        const string callbacks = """
            class MinSign
             def initialize(v);@v=v;end
             def >(z);puts 'greater';@v>0;end
             def <(z);puts 'less';@v<0;end
             private :>
             private :<
            end
            class MinCompare
             def initialize(v);@v=v;end
             def <=>(o);puts 'cmp';@v;end
             private :<=>
            end
            [nil,false,true,'bad',0,9223372036854775808,-9223372036854775809,0.0,MinSign.new(-1),MinSign.new(0),MinSign.new(1)].each do |v|
             [nil,1,2].each do |n|
              begin;r=[MinCompare.new(v),0].min(n);puts r.class;rescue ArgumentError,NoMethodError=>e;puts e.class;end
              begin;r=[3,2].min(n) {|x,y|v};puts r.class;rescue ArgumentError,NoMethodError=>e;puts e.class;end
             end
            end
            [nil,1,2].each do |n|
             $a=[3,2,1];calls=0;r=$a.min(n) {|x,y|calls+=1;$a<<0 if calls==1;x<=>y};puts r,calls,$a.length
             $a=[3,2,1];calls=0;r=$a.min(n) {|x,y|calls+=1;$a.clear;x<=>y};puts r,calls,$a.length
             $a=[3,2,1];calls=0;r=$a.min(n) {|x,y|calls+=1;$a.replace([9,8,7,6]) if calls==1;x<=>y};puts r,calls,$a.length
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["callbacks", callbacks, "ccb0e4ebfa46ce578beca476eb8d5a383fcc030dbd6675eac0f74d25f9c41357", json, optimize];
        const string context_splats = """
            class Array;private :min;end
            a=3;b=1;c=2
            begin;puts [a,*[b,c]].min;rescue NoMethodError;puts 'private';end
            begin;puts [a,*([b,c])].min;rescue NoMethodError;puts 'private';end
            begin;puts [a,*(17;[b,c])].min;rescue NoMethodError;puts 'private';end
            begin;puts [a,*(puts('effect');[b,c])].min;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b]),c].min;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b]),*[]].min;rescue NoMethodError;puts 'private';end
            begin;puts [*[],*([a,b])].min;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b]),*([c])].min;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b])].min;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,*([b,c])])].min;rescue NoMethodError;puts 'private';end
            begin;puts [a,*[]].min;rescue NoMethodError;puts 'private';end
            begin;puts [*[],a].min;rescue NoMethodError;puts 'private';end
            begin;puts [a,*[],a].min;rescue NoMethodError;puts 'private';end
            begin;puts [*[]].min;rescue NoMethodError;puts 'private';end
            begin;puts [*[*[]]].min;rescue NoMethodError;puts 'private';end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["context-splats", context_splats, "4cb220b0ffd60b5c66fdd1a68416962fabb18ae8eb0a72fb2606ce1f4e7a3049", json, optimize];
        const string controls = """
            [nil,1,2,9].each do |n|
             puts([3,2,1].min(n) {|x,y|break 77})
             puts([3,2,1].min(n) {|x,y|next x<=>y})
             count=0;r=[3,2,1].min(n) {|x,y|count+=1;redo if count==1;x<=>y};puts r,count
             begin;[3,2,1].min(n) {|x,y|raise 'min error'};rescue RuntimeError=>e;puts e.message;end
             outer=0;r=[3,2,1].min(n) {|x,y|outer+=1;puts [2,1].min(1) if outer==1;x<=>y};puts r,outer
            end
            def min_return(n);[3,2,1].min(n) {|x,y|return 88};end
            puts min_return(nil),min_return(1)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["controls", controls, "6ddcb6b889a1a082e9e0ae4984339060d039f42baa4abd48efea454cda9ea2ae", json, optimize];
        const string count = """
            class MinCount
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';$a << 0;@n;end
             private :to_int
             def to_i;raise 'wrong protocol';end
            end
            [-1,0,1,4,2.9,-0.9,288230376151711744,1152921504606846976,2305843009213693951,2305843009213693952,9223372036854775808,false,'x',nil].each do |v|
             $a=[3,1,2]
             begin;r=$a.min(v);puts r.class;r.each {|x|puts x} if r.class==Array;rescue ArgumentError,TypeError,RangeError=>e;puts e.class,e.message;end
             puts $a.length
            end
            [-1,0,1,4,1.0,nil].each do |v|
             $a=[3,1,2]
             begin;r=$a.min(MinCount.new(v));puts r.class,r;rescue ArgumentError,TypeError=>e;puts e.class,e.message;end
             puts $a.length
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["count", count, "df1ff05a84ecdd093004bcc70cfbc40d7d6d07ae1a50c315684e8c61c6ed7978", json, optimize];
        const string default_live = """
            class DefaultMinMutation
             def initialize(action);@action=action;end
             def <=>(other)
              puts "cmp:#{other}"
              if @action=='grow';$a<<0
              elsif @action=='clear';$a.clear
              elsif @action=='replace';$a.replace([9,8,7,6])
              elsif @action=='raise';$a<<0;raise 'comparison error'
              end
              1
             end
             private :<=>
            end
            ['grow','clear','replace','raise'].each do |action|
             $a=[DefaultMinMutation.new(action),2,1]
             begin;puts $a.min;rescue RuntimeError=>e;puts e.message;end
             puts $a.length
            end
            class MinFallback
             def coerce(other);puts 'coerce';$a<<0;[3,4];end
            end
            $a=[3,2,MinFallback.new,1];puts $a.min,$a.length
            class Array
             def length;raise 'length';end
             def size;raise 'size';end
             def each;raise 'each';end
             def [](i);raise 'index';end
            end
            x=[3,1,2];puts x.min;puts x.min(2)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["default-live", default_live, "8182216f9b0ba05a42a627eacfc7cb49a3e280735d733086302a941fd26a91e8", json, optimize];
        const string guards = """
            a='b';b='a';class << a;def <=>(o);puts 'singleton';-1;end;end
            x=[a,b];puts x.min,x.min(1)
            a='b';b='a';class << b;def <=>(o);puts 'right singleton';1;end;end
            x=[a,b];puts x.min,x.min(1)
            class Integer;private :<=>;end
            puts [3,1,2].min,[3,1,2].min(2)
            class Float;private :<=>;end
            puts [3.0,1.0,2.0].min,[3.0,1.0,2.0].min(2)
            class String;private :<=>;end
            puts ['b','a'].min,['b','a'].min(1)
            module MinOverride
             def <=>(other);puts 'override';0;end
             private :<=>
            end
            class Integer;prepend MinOverride;end
            class Float;prepend MinOverride;end
            class String;prepend MinOverride;end
            puts [3,1,2].min,[3,1,2].min(2)
            puts [3.0,1.0,2.0].min,[3.0,1.0,2.0].min(2)
            puts ['b','a'].min,['b','a'].min(1)
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["guards", guards, "1dc43bbca23389bf1b840515a3cc9bb17ab3b62a1b4614af7e74c48e13570d13", json, optimize];
        const string literal = """
            class LiteralMinItem
             def initialize(i);@i=i;end
             def id;@i;end
             def <=>(other);puts "cmp#{@i}:#{other.id}";0;end
            end
            a=LiteralMinItem.new(1);b=LiteralMinItem.new(2)
            puts [a,b].min.id
            x=[a,b];puts x.min.id
            puts [a,b].min(nil).id
            puts [a,b].min {|x,y|puts "block#{x.id}:#{y.id}";0}.id
            puts [].min
            puts [a,b]&.min.id
            puts ([a,b]).min.id
            puts (0;[a,b]).min.id
            puts [*x].min.id
            class Array;private :min;end
            begin;puts [a,b].min.id;rescue NoMethodError;puts 'private literal';end
            begin;puts x.min.id;rescue NoMethodError;puts 'private variable';end
            begin;puts [a,b]&.min.id;rescue NoMethodError;puts 'private safe';end
            class Array
             def min;puts 'replacement';self[0];end
            end
            puts [a,b].min.id
            module LiteralMinPrepend
             def min;puts 'prepend';super;end
            end
            class Array;prepend LiteralMinPrepend;end
            puts [a,b].min.id
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["literal", literal, "8008e77a71d2578394616268fb5c2072e1d112ac51d7c6f889c69904fcba3c6c", json, optimize];
        const string missing = """
            class MinMissing < BasicObject
             def method_missing(name,other);$trace<<name;0;end
             private :method_missing
            end
            class MinMissingSign < BasicObject
             def method_missing(name,other);$trace<<name;false;end
             private :method_missing
            end
            [nil,1,2].each do |n|
             $trace=[];a=MinMissing.new;r=[a,MinMissing.new,MinMissing.new].min(n);puts $trace.join(',');puts(r==a) if n==nil
             $trace=[];r=[3,2,1].min(n) {|x,y|MinMissingSign.new};puts $trace.join(',');puts r
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["missing", missing, "dd72c9038c1991f496c545417c345560edc619c4e515408041a485a186222d7f", json, optimize];
        const string parentheses = """
            class Array;private :min;end
            a=3;b=1
            begin;puts [(3),(1)].min;rescue NoMethodError;puts 'private';end
            begin;puts [((3)),((1))].min;rescue NoMethodError;puts 'private';end
            begin;puts [*([3,1])].min;rescue NoMethodError;puts 'private';end
            begin;puts [*([a,b])].min;rescue NoMethodError;puts 'private';end
            begin;puts [*(begin;[a,b];end)].min;rescue NoMethodError;puts 'private';end
            begin;puts [*(0;[a,b])].min;rescue NoMethodError;puts 'private';end
            begin;puts [*(puts('effect');[a,b])].min;rescue NoMethodError;puts 'private';end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["parentheses", parentheses, "98e8ecbf74dbaf82e747d9345f34a44f81efa39b9257eb8b79b04727cd1595e5", json, optimize];
        const string selection = """
            class MinItem
             def initialize(k,i);@k=k;@i=i;end
             def key;@k;end
             def id;@i;end
             def <=>(other);$trace << "#{@i}:#{other.id}";@k<=>other.key;end
             private :<=>
            end
            [[2,0,1],[2,0,2,1,0,2,1,0],[3,0,2,1,3,0,2,1,3,0,2,1,3,0,2,1], [1,1,1,1,1,1,1,1,1]].each do |keys|
             a=[];i=0;keys.each {|k|a<<MinItem.new(k,i);i+=1}
             [nil,1,2,3,30].each do |n|
              [false,true].each do |block|
               $trace=[]
               if block;r=a.min(n) {|x,y|$trace<<"#{x.id}:#{y.id}";x.key<=>y.key}
               else;r=a.min(n)
               end
               puts "n=#{n};block=#{block}";puts $trace.join(',')
               if n==nil;puts r.id;else;puts r.map {|x|x.id}.join(',');end
              end
             end
            end
            # Stateful and nontransitive callbacks exercise the selection/sort schedule.
            a=[0,1,2,3,4,5,6,7,8,9,10,11,12,13,14,15]
            trace=[];calls=0;r=a.min(3) {|x,y|trace<<"#{x}:#{y}";calls+=1;(calls%3)-1};puts trace.join(','),r.join(',')
            trace=[];r=a.min(5) {|x,y|trace<<"#{x}:#{y}";(x%3)<=> (y%3)};puts trace.join(','),r.join(',')
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["selection", selection, "03456a9aee8fffd0f876f963e76b3e6ba121ec31eb47973c253731c84bd83faa", json, optimize];
        const string sign_defaults = """
            ['bad',:bad,String,Array,Module,Object,{},[],false,true].each do |value|
             [nil,1,2].each do |n|
              begin;r=[3,2].min(n) {|x,y|value};puts r;rescue ArgumentError,TypeError,NoMethodError=>e;puts e.class;end
             end
            end
            class String;def >(other);puts 'string greater';false;end;private :>;end
            class Symbol;def >(other);puts 'symbol greater';false;end;private :>;end
            ['bad',:bad].each do |value|
             begin;puts [3,2].min(nil) {|x,y|value};rescue ArgumentError=>e;puts e.class;end
            end
            module Comparable
             def <(other);puts 'comparable less';true;end
             private :<
            end
            ['bad',:bad].each {|value|puts [3,2].min(nil) {|x,y|value}}
            class Module;def >(other);puts 'module greater';false;end;private :>;end
            begin;puts [3,2].min(nil) {|x,y|Array};rescue TypeError=>e;puts e.class,e.message;end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["sign-defaults", sign_defaults, "02840acd179a8449323eab2dcf8724a09da0a6ddfcae4019c173936d02310aee", json, optimize];
        const string sign_super = """
            module MinSignSuper
             def >(other);puts 'greater super';super;end
             def <(other);puts 'less super';super;end
            end
            class String;prepend MinSignSuper;end
            class Symbol;prepend MinSignSuper;end
            class Module;prepend MinSignSuper;end
            ['x',:x,Array].each do |value|
             begin;puts [3,2].min(nil) {|x,y|value};rescue ArgumentError,TypeError=>e;puts e.class;end
            end
            module MinCompareSuper
             def <=>(other);puts 'compare super';super;end
             private :<=>
            end
            class Symbol;prepend MinCompareSuper;end
            class Module;prepend MinCompareSuper;end
            a=[:b,:a];puts a.min,a.min(1)
            a=[Array,Object];puts a.min==Array;puts a.min(1)[0]==Array
            module OtherMinModule;end
            class MinDescendant;include OtherMinModule;end
            puts Array>Object,Array<Object,Array>Array,Array<Array
            puts(MinDescendant<OtherMinModule);puts(OtherMinModule>MinDescendant)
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
            $sign_trace=[];puts [3,2].min(nil) {|x,y|SignComparable.new};puts $sign_trace.join(',')
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["sign-super", sign_super, "58dbdc8299452235873b1af4adc1e6e3813388d796b2dd2ce1fda6547f234045", json, optimize];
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
        Run("class MinSub < Array;end;$sub=MinSub;$seed=[3,1,2];$warm='é';$warm.valid_encoding?;$warm.ascii_only?");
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
            Run("raise 'scalar' if $a.min!=1;raise 'block' if $a.min {|x,y|x<=>y}!=1;$r=$a.min(9);raise 'result' if $r!=[1,2,3] || $r.class!=Array || $r.equal?($a);$z=$a.min(0);raise 'zero' if $z.class!=Array || $z.length!=0;$r<<8;raise 'meta' if $a.class!=MinSub || $a.marker!=7");
            Assert.Same(originalBuffer, buffer.GetValue(array));
            Assert.Equal(original, originalBuffer.Cast<object>().ToArray());
            Assert.Equal(owns, ownership.GetValue(array));
            Assert.Equal(borrowedBefore, borrowed.Cast<object>().ToArray());
        }
        Run("$x=Object.new;$a=[$x];$r=$a.min(1);raise 'shallow' if !$r[0].equal?($x);$s=[$warm];$s.min;$s.min(1)");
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
        using var query = runtime.PrepareBytecode("puts $a.min;puts [3,1,2].min;puts $a.min(2)", useJson: json);
        query.Execute(); Assert.Equal("1\n1\n1\n2\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Integer;def <=>(o);0;end;private :<=>;end");
        query.Execute(); Assert.Equal("3\n3\n1\n3\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def min(n=nil);puts 'current';77;end;end");
        query.Execute(); Assert.Equal("current\n77\ncurrent\n77\ncurrent\n77\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
