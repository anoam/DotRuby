using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArraySortTests
{
    public static IEnumerable<object[]> Cases()
    {
        const string basic = """
            [[],[3],[nil],[false],[3,1,2],['c','a','b'],[2.5,1,1.5],[:c,:a,:b],[9223372036854775808,2,-9223372036854775809]].each do |a|
             puts 'case';r=a.sort;puts r.class,r.length,r;puts r.equal?(a);puts a
             puts a.sort {|x,y|y<=>x}
            end
            begin;[].sort(1);rescue ArgumentError=>e;puts e.class,e.message;end
            begin;[].sort(1,2) {|x,y|raise 'block'};rescue ArgumentError=>e;puts e.class,e.message;end
            [nil,false,true,'x',Object.new].each {|v|begin;[1,v].sort;rescue ArgumentError,NoMethodError=>e;puts e.class;end}
            [0.0/0.0,1.5].each {|v|begin;[v,0.0/0.0].sort;rescue ArgumentError=>e;puts e.class,e.message;end}
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["basic", basic, "03e59b1993e66fa4788c48600d6ac437abe3bf40464dd7e7eb96e3cfd291c3fc", json, optimize];
        const string controls = """
            puts([3,2,1].sort {|x,y|break 77})
            puts([3,2,1].sort {|x,y|next x<=>y})
            count=0;puts([3,2,1].sort {|x,y|count+=1;redo if count==1;x<=>y});puts count
            begin;[3,2,1].sort {|x,y|raise 'sort error'};rescue RuntimeError=>e;puts e.message;end
            def sort_return;[3,2,1].sort {|x,y|return 88};end
            puts sort_return
            puts catch(:done) {[3,2,1].sort {|x,y|throw :done,101}}
            [1,2,3,4,5,6].each do |stop|
             trace=[];calls=0;a=[6,5,4,3,2,1]
             begin;a.sort {|x,y|trace<<"#{x}:#{y}";calls+=1;raise 'stop' if calls==stop;x<=>y};rescue RuntimeError=>e;puts e.message;end
             puts trace.join(','),a
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["controls", controls, "e4189156ae9a7048c5f08ee338772f45ac2a62002ac7d570bf3b389ebcc010dc", json, optimize];
        const string float_left = """
            class SortConverted
             def <=>(o);puts 'converted cmp';$sortvalue;end
            end
            class SortRight
             def coerce(o);puts 'coerce';[SortConverted.new,self];end
             def <=>(o);puts 'right cmp';$sortvalue;end
             private :coerce
             private :<=>
            end
            class SortInt
             def initialize(n);@n=n;end
             def to_int;puts 'to_int';@n;end
             private :to_int
             def >(o);raise 'wrong >';end
             def <(o);raise 'wrong <';end
            end
            [-1,0,1,-0.9,0.9,1.9,2147483647,2147483648,-2147483649,9223372036854775808,nil,false,'x',SortInt.new(-1),SortInt.new(1),SortInt.new(nil)].each do |v|
             $sortvalue=v
             begin;r=[1.0,SortRight.new].sort;puts r[0].class;rescue ArgumentError,TypeError,RangeError=>e;puts e.class,e.message;end
            end
            [1.5,2,9223372036854775808].each {|v|puts [1.0,v].sort}
            class Float
             def <=>(o);puts 'float override';-1;end
            end
            puts [2.0,1.0].sort
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["float-left", float_left, "7486058c145681e33214c46084b834b93f7b4fa6b50ce10cdbfb4db8b038137f", json, optimize];
        const string guards = """
            a='b';b='a'
            class << a
             def <=>(o);puts 'singleton cmp';-1;end
             private :<=>
            end
            puts [a,b].sort
            class Integer
             def <=>(o);puts 'integer cmp';o-self;end
             private :<=>
            end
            puts [3,1,2].sort
            class String
             def <=>(o);puts 'string cmp';-1;end
             private :<=>
            end
            puts ['b','a'].sort
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["guards", guards, "cbf0d54def25ea0fe284591d35323a455b61a5298c22e130b895cf7e286d621c", json, optimize];
        const string live = """
            ['grow','clear','replace','recurse','error'].each do |action|
             $a=[5,4,3,2,1];calls=0
             begin
             r=$a.sort do |x,y|
              puts "cmp#{x}:#{y}";puts $a.join(',');calls+=1
              if calls==1
               if action=='grow';$a<<0
               elsif action=='clear';$a.clear
               elsif action=='replace';$a.replace([9,8,7])
               elsif action=='recurse';puts $a.sort.join(',')
               elsif action=='error';$a<<0;raise 'mutation error'
               end
              end
              x<=>y
             end
             puts 'result',r
             rescue RuntimeError=>e;puts e.message
             end
             puts 'source',$a
            end
            class DefaultSortMutation
             def initialize(n);@n=n;end
             def id;@n;end
             def <=>(o);puts "cmp#{@n}:#{o.id}";$a.clear;@n<=>o.id;end
            end
            $a=[DefaultSortMutation.new(3),DefaultSortMutation.new(1),DefaultSortMutation.new(2)];r=$a.sort;r.each {|x|puts x.id};puts $a.length
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["live", live, "9f2dd7a00845f22ad2816c0889ffb6d17d4a40041817a50593ef73c7fa9756ed", json, optimize];
        const string order = """
            class SortItem
             def initialize(k,i);@k=k;@i=i;end
             def key;@k;end
             def id;@i;end
             def <=>(o);$trace<<"#{@i}:#{o.id}";@k<=>o.key;end
             private :<=>
            end
            [0,1,2,3,4,7,8,78,79,128,129].each do |n|
             a=[];i=0;n.times {a<<SortItem.new((i+2)%3,i);i+=1}
             [false,true].each do |block|
              $trace=[]
              if block;r=a.sort {|x,y|$trace<<"#{x.id}:#{y.id}";x.key<=>y.key};else;r=a.sort;end
              ids=[];r.each {|x|ids<<x.id};puts n,block,$trace.join(','),ids.join(',')
             end
            end
            [false,true].each do |cycle|
             trace=[];calls=0;r=[0,1,2,3,4,5,6].sort do |x,y|
             trace<<"#{x}:#{y}";calls+=1
             if cycle;(x-y)%3-1;else;calls%3-1;end
             end
             puts trace.join(','),r
            end
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["order", order, "c37ff446ed44f4230f139757b2ecf5a275a97ee705157494f85321679a22dd4b", json, optimize];
        const string ownership = """
            class Array
             def dup;raise 'dup override';end
             def sort!;raise 'bang override';end
             def each;raise 'each override';end
            end
            puts [3,1,2].sort
            puts [3,1,2].sort {|x,y|x<=>y}
            module SortAbove
             def sort;puts 'above';super;end
            end
            class Array;prepend SortAbove;end
            puts [3,1,2].sort
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["ownership", ownership, "473fcbc23404cae38a8871ba6951d416625bc1cd2c8412f3d63137eed34cf777", json, optimize];
        const string signs = """
            class SortSign
             def initialize(n);@n=n;end
             def >(o);puts '>';@n>0;end
             def <(o);puts '<';@n<0;end
             private :>
             private :<
            end
            [nil,false,true,'bad',:bad,String,Array,Module,Object,{},[],0,9223372036854775808,-9223372036854775809,0.0,SortSign.new(-1),SortSign.new(0),SortSign.new(1)].each do |v|
             begin;puts [3,2,1].sort {|x,y|v};rescue ArgumentError,TypeError,NoMethodError=>e;puts e.class;end
            end
            class SortMissing < BasicObject
             def method_missing(n,o);$trace<<n;0;end
             private :method_missing
            end
            $trace=[];a=SortMissing.new;b=SortMissing.new;r=[a,b].sort;puts $trace.join(','),r[0].equal?(a),r[1].equal?(b)
            class SortMissingSign < BasicObject
             def method_missing(n,o);$trace<<n;false;end
             private :method_missing
            end
            $trace=[];puts [3,2,1].sort {|x,y|SortMissingSign.new};puts $trace.join(',')
            """;
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                yield return ["signs", signs, "45b0977f03d02738ea4a5e5656af3d71a1b335cdef2ecaf0719ce4288f2d462c", json, optimize];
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
        Run("class SortSub < Array;end;$sub=SortSub;$seed=[3,1,2];$warm='é';$warm.valid_encoding?;$warm.ascii_only?");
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
            Run("$r=$a.sort;raise 'pair' if $r!=[1,2,3] || $r.class!=Array || $r.equal?($a);$b=$a.sort {|x,y|x<=>y};raise 'block' if $b!=[1,2,3] || $b.equal?($r);$r<<8;raise 'meta' if $a.class!=SortSub || $a.marker!=7");
            Assert.Same(originalBuffer, buffer.GetValue(array));
            Assert.Equal(original, originalBuffer.Cast<object>().ToArray());
            Assert.Equal(owns, ownership.GetValue(array));
            Assert.Equal(borrowedBefore, borrowed.Cast<object>().ToArray());
        }
        Run("$x=Object.new;$a=[$x];$r=$a.sort;raise 'shallow' if !$r[0].equal?($x);$s=[$warm];$s.sort;$s.sort {|x,y|x<=>y}");
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedUsesCurrentComparisonAndSort(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[3,1,2]");
        using var query = runtime.PrepareBytecode("puts $a.sort", useJson: json);
        query.Execute(); Assert.Equal("1\n2\n3\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Integer;def <=>(other);other-self;end;private :<=>;end");
        query.Execute(); Assert.Equal("3\n2\n1\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def sort;77;end;end");
        query.Execute(); Assert.Equal("77\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
