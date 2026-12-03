using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableFlatMapTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-yield", """
def observe(value=:missing, k: :missing)
  puts value.class, k
end

class FlatMapBatch
  def initialize(items)
    @items = items
  end

  def to_ary
    puts :to_ary
    @items
  end

  private :to_ary
end

class FlatMapYields
  include Enumerable

  def each
    $later = ->(first, second) { yield first, **second }
    puts((yield **$empty).nil?)
    puts((yield **$source).nil?)
    puts((yield $source).nil?)
    puts((yield $empty).nil?)
    99
  end

  private :each
end

def exercise(enumerator)
  fallback = FlatMapBatch.new(nil)
  result = enumerator.each do |first, second|
    puts :block, first.class, second.class
    if first.nil?
      fallback
    else
      FlatMapBatch.new([first, [second]])
    end
  end

  puts result.length, result[0].equal?(fallback)
  puts result[1].equal?($source), result[1][:nested].equal?($nested)
  puts result[2].class, result[2][0].nil?
  puts result[3].equal?($source), result[5].equal?($empty)
  observe(result[1])

  puts $later.call([21, 22], $empty).nil?
  puts result.length, result[7], result[8][0]
  puts $later.call(31, $source).nil?
  puts result.length, result[9], result[10][0].equal?($source)
  puts result[10][0][:nested].equal?($nested)
  observe(result[10][0])
end

$empty = {}
$nested = [17]
$source = {k: 8, nested: $nested}
receiver = FlatMapYields.new
puts :flat_map
exercise(receiver.flat_map)
puts :collect_concat
exercise(receiver.collect_concat)
""", "ee37d74faf49600e80f6a7b9381e47064f3488bae92cf5175d96cc76f122f74b", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
class E;include Enumerable;def each;yield;yield nil;yield false;yield 1,2;yield [3,4];91;end;end
e=E.new;puts e.flat_map{|x|puts x.class;x};puts e.collect_concat{|x,y|puts x,y;9};puts e.flat_map{17};begin;e.flat_map(1){puts 'bad'};rescue ArgumentError=>x;puts x.message;end;begin;e.collect_concat(1);rescue ArgumentError=>x;puts x.message;end
puts({1=>2,3=>4}.flat_map{|k,v|k+v});puts [5,6].each.collect_concat{|x|x+1};class Empty;include Enumerable;def each;false;end;end;r=Empty.new.flat_map{raise 'bad'};puts r.class,r.length;r<<7;puts r
""", "6a1112f20bb673834296bda2c04fd9f7f0e45853e3c1b750052eca5bd682f65a", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end;class W<E;def flat_map;puts 'wrapper';super;end;end;puts W.new.flat_map{|x|x};class Missing;include Enumerable;def method_missing(n,*args);puts n,args.length;yield 7;if false;super;end;end;private :method_missing;end;puts Missing.new.collect_concat{|x|x+1};a=[1,2];class <<a;def each;yield 99;end;end;puts a.flat_map{|x|x};class Array;def flat_map;puts 'array wrapper';super;end;end;puts a.flat_map{|x|x};class MissingEach;include Enumerable;end;begin;MissingEach.new.flat_map{1};rescue NoMethodError=>e;puts e.class;end
""", "995d9eb2aa156351b4a7a4175b8a32f2cc27fa3e06aa73db0ba740a5d6ab0395", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;yield 2;ensure;puts 'each ensure';end;end;end
puts(E.new.flat_map{|x|begin;break 7;ensure;puts 'block ensure';end});def mapped_return;E.new.collect_concat{|x|return 11};17;end;puts mapped_return;puts catch(:tag){E.new.flat_map{|x|throw :tag,19};23};puts E.new.flat_map{|x|next x+10};count=0;puts E.new.flat_map{|x|count=count+1;redo if count==1;x};puts count;begin;E.new.collect_concat{|x|raise 'block'};rescue RuntimeError=>e;puts e.message;end;class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.flat_map{|x|x+1};class Bad;include Enumerable;def each;begin;yield 1;ensure;raise 'ensure';end;end;end;begin;Bad.new.flat_map{1};rescue RuntimeError=>e;puts e.message;end
""", "3d72ac5e9c5547df6060a75a2a138a358c1d75c6c3065df589449da9fa57ae2c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained", """
class E;include Enumerable;def each;$late=->(x,y){yield x,y};puts(yield 1,2).nil?;99;end;end;e=E.new;r=e.flat_map{|x,y|puts x,y;x+y};puts r;puts $late.call(3,4).nil?;puts r; r<<100;puts $late.call(5,6).nil?;puts r;class B;include Enumerable;def each;$late=->(){yield 8};end;end;r=B.new.collect_concat{|x|break 17};puts r.length;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;class R;include Enumerable;def each;$late=->(){yield 9};end;end;def escaped_return;r=R.new.flat_map{|x|return x};r;end;r=escaped_return;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;puts r.length
""", "107e8bfa5cc3b15d7b63aa743917d91fdbe95158e0b3e7dd90a81abf1022ae0b", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["mutation-reentry", """
class E;include Enumerable;def each;@a=[1,2];@a.each{|x|yield x};end;def append;@a<<3;end;end;e=E.new;puts e.collect_concat{|x|e.append if x==1;x};class E;def each;yield 1;yield 2;end;end;puts e.flat_map{|x|puts e.collect_concat{|y|y+10};x};a=[1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end;$a=a;puts Wrapper.new.flat_map{|x|a.clear;x};s='x';class Payload;include Enumerable;def each;yield $payload;end;end;$payload=s;r=Payload.new.flat_map{|x|x};puts r[0].equal?(s);s<<'y';puts r
""", "de314b97a7c2686b4dd47ec84afc3ca15e548ec5ea1eceee3c048aee4a722116", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["enumerators", """
class E;include Enumerable;def each;puts 'each';yield 5;end;def size;puts 'size';7;end;private :each;private :size;end;e=E.new;m=e.flat_map;c=e.collect_concat;puts 'created';puts m.class,m.each.equal?(m),m.size,c.size;copy=c.each(17);puts copy.size.nil?;class E;def each;puts 'current each';yield 9;end;private :each;def collect_concat;puts 'current collect_concat';yield 13;end;private :collect_concat;def size;puts 'current size';false;end;private :size;end;puts m.size==false;puts m.each{|x|x+1};puts c.each{|x|x+1};begin;copy.each{1};rescue ArgumentError=>e;puts e.message;end
""", "985b914d38c15462edd61e14b0251488b0dfcfbdb238cd4a29c234bafe8cd83d", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager each';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.flat_map;$size=Object.new;puts m.size.equal?($size);class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?;class M;include Enumerable;def each;end;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.collect_concat.size;class N;include Enumerable;def each;end;end;puts N.new.flat_map.size.nil?;class R;include Enumerable;def each;end;def size;raise 'size failure';end;private :size;end;r=R.new.flat_map;begin;r.size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ensure-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};begin;yield 1;ensure;yield 2;puts 'ensure';end;end;end;r=E.new.flat_map{|x|x+10};puts r;puts $late.call(3).nil?;puts r;class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end;puts N.new.flat_map{|x|raise 'first' if x==1;x};class Z;include Enumerable;def each;$late=->(){yield};end;end;r=Z.new.flat_map{|x|puts x.nil?;next 7};puts r.length;puts $late.call.nil?;puts r
""", "470e3f0be3c8406ba3797d38d0e1ffa425e67261ca1f3716e838d54a9d10b63f", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["returned-protocol", """
class E;include Enumerable;def each;yield 1;end;end
class V;def to_ary;puts 'private to_ary';$ary;end;private :to_ary;end
v=V.new;$ary=[41,[42]];r=E.new.flat_map{v};puts r.length,r[0],r[1].class,r[1][0];$ary=nil;r=E.new.flat_map{v};puts r.length,r[0].equal?(v)
class N;end;n=N.new;puts E.new.collect_concat{n}[0].equal?(n);puts E.new.flat_map{nil}[0].nil?,E.new.flat_map{false}[0]==false,E.new.flat_map{0}[0]
$ary=false;begin;E.new.flat_map{v};rescue TypeError=>e;puts e.message;end
class V;def respond_to?(n,p);puts n,p;false;end;end;r=E.new.flat_map{v};puts r[0].equal?(v)
class M;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;[51,52];end;private :method_missing;end;puts E.new.flat_map{M.new}
a=[61,62];class <<a;def respond_to?(n,p);raise 'must bypass';end;def to_ary;raise 'must bypass';end;end;puts E.new.flat_map{a}
""", "05f2ae51e7ad0df3ba290065ef872b1369811c5938a38b386899f36d8bc2102a", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["returned-errors", """
class E;include Enumerable;def each;begin;yield 1;ensure;puts 'each ensure';end;end;end
class V;def to_ary;puts 'convert';raise 'conversion failure';end;end;begin;E.new.flat_map{puts 'block';V.new};rescue RuntimeError=>e;puts e.message;end
class V;def to_ary(x);end;private :to_ary;end;begin;E.new.flat_map{V.new};rescue ArgumentError=>e;puts e.message;end
class Deny;def respond_to_missing?(n,p);puts n,p;false;end;def method_missing(n,*args);raise 'must not call';end;end;d=Deny.new;puts E.new.flat_map{d}[0].equal?(d)
class SuperMissing;def method_missing(n,*args);puts n,args.length;super;end;end;s=SuperMissing.new;puts E.new.flat_map{s}[0].equal?(s)
class AssertMissing;def respond_to?(n,p);puts n,p;true;end;def method_missing(n,*args);puts n,args.length;super;end;end;begin;E.new.flat_map{AssertMissing.new};rescue NoMethodError=>e;puts e.class;end
class Arity;def respond_to?(a,b,c);end;end;begin;E.new.flat_map{Arity.new};rescue ArgumentError=>e;puts e.message;end
""", "95521a70f5027aa9638d36c82ff3e3519ab445e811f52e12eed1cd5cdba61d27", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["binding-then-return", """
class V;def to_ary;puts 'binding conversion';[41,42];end;private :to_ary;end
class R;def to_ary;puts 'returned conversion';[51,52];end;private :to_ary;end
class E;include Enumerable;def each;yield $value;end;end;$value=V.new;puts E.new.flat_map{|a,b|puts a,b;R.new}
class C;def to_ary;$calls=$calls+1;puts $calls;if $calls==1;[61,62];else;[71,72];end;end;end;$value=C.new;$calls=0;puts E.new.flat_map{|a,b|puts a,b;$value};puts $calls
class Z;include Enumerable;def each;yield;yield 1,2;end;end;puts Z.new.flat_map{|x|puts x.nil?,x==1;[9]}
""", "160c23fb3a2429c05ab5f4bbfd1b8ca2e038de8e5bd30487ff92e401f5787324", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["conversion-mutation", """
class E;include Enumerable;def each;$late=->(){yield 1};end;end
$answer=[1,2,3,4];$r=E.new.flat_map{$answer};puts $late.call.nil?;puts $r;$answer=$r;puts $late.call.nil?;puts $r
class V;def to_ary;puts 'convert';$source.shift;$source<<9;$source;end;private :to_ary;end;$source=[1,2,3,4,5,6,7,8,9,10];$answer=V.new;puts $late.call.nil?;puts $r;puts $source
class R;def to_ary;$answer=[19];puts $late.call.nil?;[17,18];end;end;$answer=R.new;puts $late.call.nil?;puts $r
""", "af12ed1d72f43badcf5b5a0615c3b2722d3504561f8a9ff2e783639e94d792e6", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["current-conversion", """
class E;include Enumerable;def each;yield 1;yield 2;end;end
class V;def to_ary;puts 'old';[11];end;private :to_ary;end;v=V.new;puts E.new.flat_map{|x|if x==2;class V;def to_ary;puts 'new';[21,22];end;private :to_ary;end;end;v}
class Integer;def to_ary;puts 'integer conversion';[91,92];end;private :to_ary;end;r=E.new.flat_map{7};puts r.length==4,r[0]==91,r[1]==92,r[2]==91,r[3]==92
""", "8d662dbda17d386c1f02330175041233b746de4b60df5aa60f092619fbdb0c56", json, optimize, exits];
    }
    [Theory][MemberData(nameof(Cases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private static IDictionary Globals(RubyInterpreter runtime) => (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;

    [Theory][InlineData(false, false)][InlineData(false, true)][InlineData(true, false)][InlineData(true, true)]
    public void NativeDefaultSlotLiveGrowthAndFrozenRetainedResult(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class E;include Enumerable;def each;i=0;while i<$count;yield i;i=i+1;end;$late=->(){yield 777};91;end;end");
        var globals = Globals(runtime);
        foreach (var count in new[] { 0, 1, 3, 4, 19, 20, 36, 37, 78, 79, 129 })
        {
            Run($"$count={count};$result=E.new.flat_map{{|x|x}}");
            var result = Reference(globals["$result"]!);
            var type = result.GetType();
            var length = type.GetProperty("Count")!;
            var slot = type.GetField("nativeEmbedCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!;
            var capacity = type.GetField("nativeCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!;
            Assert.Equal(3, slot.GetValue(result));
            var expected = 3;
            while (expected < count) expected += 1 + Math.Max(expected / 2, 16);
            Assert.Equal(expected, capacity.GetValue(result));
            Assert.Equal(count, length.GetValue(result));
            Run("$result<<55;$late.call");
            Assert.Same(result, Reference(globals["$result"]!));
            Assert.Equal(count + 2, length.GetValue(result));
            while (expected < count + 2) expected += 1 + Math.Max(expected / 2, 16);
            Assert.Equal(expected, capacity.GetValue(result));
            Assert.Equal(3, slot.GetValue(result));
        }
        Run("class E;include Enumerable;def each;$late=->(){yield 7};end;end;$calls=0;$answer=[];$r=E.new.flat_map{|x|$calls=$calls+1;$answer};");
        var frozenResult = Reference(globals["$r"]!);
        frozenResult.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(frozenResult, true);
        Run("puts $late.call.nil?,$calls,$r.length\nclass V;def to_ary;puts 'convert';$converted;end;private :to_ary;end;$answer=V.new;$converted=[];puts $late.call.nil?,$calls,$r.length;$converted=[9];begin;$late.call;rescue FrozenError=>e;puts e.class;end;puts $calls,$r.length;$converted=nil;begin;$late.call;rescue FrozenError=>e;puts e.class;end;puts $calls,$r.length;$converted=false;begin;$late.call;rescue TypeError=>e;puts e.class;end;puts $calls,$r.length");
        Assert.Equal("true\n1\n0\nconvert\ntrue\n2\n0\nconvert\nFrozenError\n3\n0\nconvert\nFrozenError\n4\n0\nconvert\nTypeError\n5\n0\n", output.ToString());
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void GenericTraversalPreservesFrozenBorrowedSubclassSource(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class S<Array;end;$sub=S;$seed=[3,1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end");
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)buffer.GetValue(seed)!;
        var before = borrowed.Cast<object>().ToArray();
        var source = type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single().Invoke([Reference(globals["$sub"]!), borrowed]);
        type.GetProperty("Count")!.SetValue(source, 2);
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => (f, f.GetValue(source))).ToArray();
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$r=Wrapper.new.flat_map{|x|x};$base=Array;$result_class=$r.class;$r<<9");
        Assert.NotSame(source, Reference(globals["$r"]!));
        Assert.Same(Reference(globals["$base"]!), Reference(globals["$result_class"]!));
        Assert.Equal(3, type.GetProperty("Count")!.GetValue(Reference(globals["$r"]!)));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(source));
        Assert.Equal(before, borrowed.Cast<object>().ToArray());
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void SequentialBatchGrowthCapturesCurrentOffsetAndSelfAlias(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class E;include Enumerable;def each;$late=->(){yield 1};end;end;$answer=[];$r=E.new.flat_map{$answer}");
        var globals = Globals(runtime);
        var result = Reference(globals["$r"]!);
        var type = result.GetType();
        var capacity = type.GetField("nativeCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var slot = type.GetField("nativeEmbedCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var count = 0;
        var expected = 3;
        foreach (var batch in new[] { 40, 0, 1, 50, 100, 2 })
        {
            // Shift creates a logical offset; spare backing cells must not leak.
            Run($"$answer=[-1];i=0;while i<{batch};$answer<<i;i=i+1;end;$answer.shift;$late.call");
            count += batch;
            if (count > expected) expected = count + Math.Max(expected / 2, 16);
            Assert.Equal(expected, capacity.GetValue(result));
            Assert.Equal(3, slot.GetValue(result));
            Assert.Equal(count, type.GetProperty("Count")!.GetValue(result));
            Run("$length=$answer.length");
        }
        Run("$answer=$r;$late.call");
        count += count;
        if (count > expected) expected = count + Math.Max(expected / 2, 16);
        Assert.Equal(expected, capacity.GetValue(result));
        Assert.Equal(count, type.GetProperty("Count")!.GetValue(result));
        Run("$same=true;i=0;while i<$r.length/2;$same=false if $r[i]!=$r[i+$r.length/2];i=i+1;end");
        Run("$truth=true");
        Assert.Same(Reference(globals["$truth"]!), Reference(globals["$same"]!));
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void ReturnedActualFrozenBorrowedSubclassBypassesConversion(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class S<Array;def to_ary;raise 'must bypass';end;def respond_to?(n,p);raise 'must bypass';end;end;$sub=S;$seed=[3,1,2];class E;include Enumerable;def each;yield 1;end;end");
        var globals = Globals(runtime);
        var seed = Reference(globals["$seed"]!);
        var type = seed.GetType();
        var buffer = type.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)buffer.GetValue(seed)!;
        var before = borrowed.Cast<object>().ToArray();
        var source = type.GetConstructors(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public).Single().Invoke([Reference(globals["$sub"]!), borrowed]);
        type.GetProperty("Count")!.SetValue(source, 2);
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(source, true);
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => (f, f.GetValue(source))).ToArray();
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
        Run("$r=E.new.collect_concat{$a};$same=$r[0]==3 && $r[1]==1 && $r.length==2");
        Run("$truth=true");
        Assert.Same(Reference(globals["$truth"]!), Reference(globals["$same"]!));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(source));
        Assert.Equal(before, borrowed.Cast<object>().ToArray());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
