using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableMapTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-yield", """
def observe(payload=:missing, k: :missing)
  puts payload.class, k
end

class KeywordYields
  include Enumerable

  def each
    puts(yield **$source).nil?
    yield $source
    yield 11, **$source
    yield 12, $source
    yield **$empty
    yield $empty
    yield [21, 22], **$empty
    yield [31, 32], $empty
  end

  private :each
end

$nested = [7]
$source = {k: 8, nested: $nested}
$empty = {}
e = KeywordYields.new
r = e.map do |first, second|
  [first, second]
end
puts r.length, r[0][0].equal?($source), r[1][0].equal?($source)
puts r[2][0], r[2][1].equal?($source), r[3][0], r[3][1].equal?($source)
puts r[4][0].nil?, r[5][0].equal?($empty)
puts r[6][0], r[6][1], r[7][0] == [31, 32], r[7][1].equal?($empty)
observe(r[0][0]); observe(r[1][0]); observe(r[2][1]); observe(r[3][1])
puts r[0][0][:nested].equal?($nested), r[2][1][:nested].equal?($nested)
r[0][0][:k] = 90
r[0][0][:nested] << 19
puts r[0][0][:k], $source[:k], $nested.length

class RetainedKeywordYields
  include Enumerable

  def each
    $late = ->() { yield **$source }
    $late_empty = ->() { yield **$empty }
    yield k: 42
    yield **$empty
  end
end

e = RetainedKeywordYields.new
map = e.map
collect = e.collect
r = collect.each { |item| observe(item); item }
puts r.length, r[1].nil?, $late.call.nil?, $late_empty.call.nil?, r.length
puts r[2].equal?($source), r[2][:nested].equal?($nested), r[3].nil?
r.clear
puts $late.call.nil?, r.length
observe(r[0])
class RetainedKeywordYields
  def collect
    yield 62
  end

  private :collect
end
puts collect.each { |item| item }
r = map.each { |item| item }
observe(r[0])
puts r.length, r[1].nil?
""", "f0bec3250061e752ef3fbdcfb84362e1af6fa719871cb9bcdcda8cd3f6f35b42", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
class E;include Enumerable;def each;yield;yield nil;yield false;yield 1,2;yield [3,4];91;end;end
e=E.new;puts e.map{|x|puts x.class;x};puts e.collect{|x,y|puts x,y;9};puts e.map{17};begin;e.map(1){puts 'bad'};rescue ArgumentError=>x;puts x.message;end;begin;e.collect(1);rescue ArgumentError=>x;puts x.message;end
puts({1=>2,3=>4}.map{|k,v|k+v});puts [5,6].each.collect{|x|x+1};class Empty;include Enumerable;def each;false;end;end;r=Empty.new.map{raise 'bad'};puts r.class,r.length;r<<7;puts r
""", "6a1112f20bb673834296bda2c04fd9f7f0e45853e3c1b750052eca5bd682f65a", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end;class W<E;def map;puts 'wrapper';super;end;end;puts W.new.map{|x|x};class Missing;include Enumerable;def method_missing(n,*args);puts n,args.length;yield 7;if false;super;end;end;private :method_missing;end;puts Missing.new.collect{|x|x+1};a=[1,2];class <<a;def each;yield 99;end;end;puts a.map{|x|x};class Array;def map;puts 'array wrapper';super;end;end;puts a.map{|x|x};class MissingEach;include Enumerable;end;begin;MissingEach.new.map{1};rescue NoMethodError=>e;puts e.class;end
""", "cc5683a1f2be20aabae18131552d770d98d6a1f08bd2bd0ef1ab912b8eba9e25", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;yield 2;ensure;puts 'each ensure';end;end;end
puts(E.new.map{|x|begin;break 7;ensure;puts 'block ensure';end});def mapped_return;E.new.collect{|x|return 11};17;end;puts mapped_return;puts catch(:tag){E.new.map{|x|throw :tag,19};23};puts E.new.map{|x|next x+10};count=0;puts E.new.map{|x|count=count+1;redo if count==1;x};puts count;begin;E.new.collect{|x|raise 'block'};rescue RuntimeError=>e;puts e.message;end;class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.map{|x|x+1};class Bad;include Enumerable;def each;begin;yield 1;ensure;raise 'ensure';end;end;end;begin;Bad.new.map{1};rescue RuntimeError=>e;puts e.message;end
""", "3d72ac5e9c5547df6060a75a2a138a358c1d75c6c3065df589449da9fa57ae2c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained", """
class E;include Enumerable;def each;$late=->(x,y){yield x,y};puts(yield 1,2).nil?;99;end;end;e=E.new;r=e.map{|x,y|puts x,y;x+y};puts r;puts $late.call(3,4).nil?;puts r; r<<100;puts $late.call(5,6).nil?;puts r;class B;include Enumerable;def each;$late=->(){yield 8};end;end;r=B.new.collect{|x|break 17};puts r.length;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;class R;include Enumerable;def each;$late=->(){yield 9};end;end;def escaped_return;r=R.new.map{|x|return x};r;end;r=escaped_return;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;puts r.length
""", "107e8bfa5cc3b15d7b63aa743917d91fdbe95158e0b3e7dd90a81abf1022ae0b", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["mutation-reentry", """
class E;include Enumerable;def each;@a=[1,2];@a.each{|x|yield x};end;def append;@a<<3;end;end;e=E.new;puts e.collect{|x|e.append if x==1;x};class E;def each;yield 1;yield 2;end;end;puts e.map{|x|puts e.collect{|y|y+10};x};a=[1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end;$a=a;puts Wrapper.new.map{|x|a.clear;x};s='x';class Payload;include Enumerable;def each;yield $payload;end;end;$payload=s;r=Payload.new.map{|x|x};puts r[0].equal?(s);s<<'y';puts r
""", "de314b97a7c2686b4dd47ec84afc3ca15e548ec5ea1eceee3c048aee4a722116", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["enumerators", """
class E;include Enumerable;def each;puts 'each';yield 5;end;def size;puts 'size';7;end;private :each;private :size;end;e=E.new;m=e.map;c=e.collect;puts 'created';puts m.class,m.each.equal?(m),m.size,c.size;copy=c.each(17);puts copy.size.nil?;class E;def each;puts 'current each';yield 9;end;private :each;def collect;puts 'current collect';yield 13;end;private :collect;def size;puts 'current size';false;end;private :size;end;puts m.size==false;puts m.each{|x|x+1};puts c.each{|x|x+1};begin;copy.each{1};rescue ArgumentError=>e;puts e.message;end
""", "21483daad8cff0a9911bf56d97c802e2200f15bde2907e15903c751d3b96cff0", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager each';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.map;$size=Object.new;puts m.size.equal?($size);class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?;class M;include Enumerable;def each;end;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.collect.size;class N;include Enumerable;def each;end;end;puts N.new.map.size.nil?;class R;include Enumerable;def each;end;def size;raise 'size failure';end;private :size;end;r=R.new.map;begin;r.size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ensure-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};begin;yield 1;ensure;yield 2;puts 'ensure';end;end;end;r=E.new.map{|x|x+10};puts r;puts $late.call(3).nil?;puts r;class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end;puts N.new.map{|x|raise 'first' if x==1;x};class Z;include Enumerable;def each;$late=->(){yield};end;end;r=Z.new.map{|x|puts x.nil?;next 7};puts r.length;puts $late.call.nil?;puts r
""", "470e3f0be3c8406ba3797d38d0e1ffa425e67261ca1f3716e838d54a9d10b63f", json, optimize, exits];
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
            Run($"$count={count};$result=E.new.map{{|x|x}}");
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
        Run("""
            class F
              include Enumerable
              def each
                $late=->(){yield k: 7}
                $empty=->(){yield **{}}
              end
            end
            def observe_frozen(positional=:missing, k: :missing)
              puts positional.class, k
            end
            $calls=0
            $result=F.new.collect{|x|$calls=$calls+1;observe_frozen(x);x}
            """);
        var frozenResult = Reference(globals["$result"]!);
        frozenResult.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(frozenResult, true);
        Run("""
            begin;$late.call;rescue FrozenError=>e;puts e.class;end
            begin;$empty.call;rescue FrozenError=>e;puts e.class;end
            puts $calls,$result.length
            """);
        Assert.Equal("Hash\nmissing\nFrozenError\nNilClass\nmissing\nFrozenError\n2\n0\n", output.ToString());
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
        Run("$r=Wrapper.new.map{|x|x};$base=Array;$result_class=$r.class;$r<<9");
        Assert.NotSame(source, Reference(globals["$r"]!));
        Assert.Same(Reference(globals["$base"]!), Reference(globals["$result_class"]!));
        Assert.Equal(3, type.GetProperty("Count")!.GetValue(Reference(globals["$r"]!)));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(source));
        Assert.Equal(before, borrowed.Cast<object>().ToArray());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
