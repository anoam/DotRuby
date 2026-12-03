using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableFilterMapTests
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

class FilterMapYields
  include Enumerable

  def each
    $later = ->(first, second) { yield first, **second }
    puts((yield **$empty).nil?)
    puts((yield **$source).nil?)
    yield $source
    yield $empty
    99
  end

  private :each
end

$empty = {}
$nested = [17]
$source = {k: 8, nested: $nested}
result = FilterMapYields.new.filter_map do |first, second|
  if first.nil?
    false
  else
    [first, second]
  end
end

puts result.length
puts result[0][0].equal?($source), result[0][0][:nested].equal?($nested)
puts result[1][0].equal?($source), result[2][0].equal?($empty)
observe(result[0][0])
observe(result[1][0])
puts $later.call([21, 22], $empty).nil?
puts result.length, result[3][0], result[3][1]
puts $later.call(31, $source).nil?
puts result.length, result[4][0], result[4][1].equal?($source)
observe(result[4][1])
""", "e0a98e9e3144c8a21d2ea7d1fd1f14050bf140d45a8003b32b7a600911b20fa6", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
class E;include Enumerable;def each;yield;yield nil;yield false;yield 1,2;yield [3,4];91;end;end
e=E.new;puts e.filter_map{|x|puts x.class;x};puts e.filter_map{|x,y|puts x,y;9};puts e.filter_map{17};begin;e.filter_map(1){puts 'bad'};rescue ArgumentError=>x;puts x.message;end;begin;e.filter_map(1);rescue ArgumentError=>x;puts x.message;end
puts({1=>2,3=>4}.filter_map{|k,v|k+v});puts [5,6].each.filter_map{|x|x+1};class Empty;include Enumerable;def each;false;end;end;r=Empty.new.filter_map{raise 'bad'};puts r.class,r.length;r<<7;puts r
""", "ae60f5bcb3fb7cada6775b77cff6b1fd76d6f5199be83fee42e0f7a8d017a649", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end;class W<E;def filter_map;puts 'wrapper';super;end;end;puts W.new.filter_map{|x|x};class Missing;include Enumerable;def method_missing(n,*args);puts n,args.length;yield 7;if false;super;end;end;private :method_missing;end;puts Missing.new.filter_map{|x|x+1};a=[1,2];class <<a;def each;yield 99;end;end;puts a.filter_map{|x|x};class Array;def filter_map;puts 'array wrapper';super;end;end;puts a.filter_map{|x|x};class MissingEach;include Enumerable;end;begin;MissingEach.new.filter_map{1};rescue NoMethodError=>e;puts e.class;end
""", "995d9eb2aa156351b4a7a4175b8a32f2cc27fa3e06aa73db0ba740a5d6ab0395", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;yield 2;ensure;puts 'each ensure';end;end;end
puts(E.new.filter_map{|x|begin;break 7;ensure;puts 'block ensure';end});def mapped_return;E.new.filter_map{|x|return 11};17;end;puts mapped_return;puts catch(:tag){E.new.filter_map{|x|throw :tag,19};23};puts E.new.filter_map{|x|next x+10};count=0;puts E.new.filter_map{|x|count=count+1;redo if count==1;x};puts count;begin;E.new.filter_map{|x|raise 'block'};rescue RuntimeError=>e;puts e.message;end;class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.filter_map{|x|x+1};class Bad;include Enumerable;def each;begin;yield 1;ensure;raise 'ensure';end;end;end;begin;Bad.new.filter_map{1};rescue RuntimeError=>e;puts e.message;end
""", "3d72ac5e9c5547df6060a75a2a138a358c1d75c6c3065df589449da9fa57ae2c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained", """
class E;include Enumerable;def each;$late=->(x,y){yield x,y};puts(yield 1,2).nil?;99;end;end;e=E.new;r=e.filter_map{|x,y|puts x,y;x+y};puts r;puts $late.call(3,4).nil?;puts r; r<<100;puts $late.call(5,6).nil?;puts r;class B;include Enumerable;def each;$late=->(){yield 8};end;end;r=B.new.filter_map{|x|break 17};puts r.length;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;class R;include Enumerable;def each;$late=->(){yield 9};end;end;def escaped_return;r=R.new.filter_map{|x|return x};r;end;r=escaped_return;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;puts r.length
""", "107e8bfa5cc3b15d7b63aa743917d91fdbe95158e0b3e7dd90a81abf1022ae0b", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["mutation-reentry", """
class E;include Enumerable;def each;@a=[1,2];@a.each{|x|yield x};end;def append;@a<<3;end;end;e=E.new;puts e.filter_map{|x|e.append if x==1;x};class E;def each;yield 1;yield 2;end;end;puts e.filter_map{|x|puts e.filter_map{|y|y+10};x};a=[1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end;$a=a;puts Wrapper.new.filter_map{|x|a.clear;x};s='x';class Payload;include Enumerable;def each;yield $payload;end;end;$payload=s;r=Payload.new.filter_map{|x|x};puts r[0].equal?(s);s<<'y';puts r
""", "de314b97a7c2686b4dd47ec84afc3ca15e548ec5ea1eceee3c048aee4a722116", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["enumerators", """
class E;include Enumerable;def each;puts 'each';yield 5;end;def size;puts 'size';7;end;private :each;private :size;end;e=E.new;m=e.filter_map;c=e.filter_map;puts 'created';puts m.class,m.each.equal?(m),m.size,c.size;copy=c.each(17);puts copy.size.nil?;class E;def each;puts 'current each';yield 9;end;private :each;def filter_map;puts 'current filter_map';yield 13;end;private :filter_map;def size;puts 'current size';false;end;private :size;end;puts m.size==false;puts m.each{|x|x+1};puts c.each{|x|x+1};begin;copy.each{1};rescue ArgumentError=>e;puts e.message;end
""", "46e3daf62468f87f48c562cf2bd02fb64e75c92c8344747341f82fd6344b0862", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager each';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.filter_map;$size=Object.new;puts m.size.equal?($size);class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?;class M;include Enumerable;def each;end;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.filter_map.size;class N;include Enumerable;def each;end;end;puts N.new.filter_map.size.nil?;class R;include Enumerable;def each;end;def size;raise 'size failure';end;private :size;end;r=R.new.filter_map;begin;r.size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ensure-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};begin;yield 1;ensure;yield 2;puts 'ensure';end;end;end;r=E.new.filter_map{|x|x+10};puts r;puts $late.call(3).nil?;puts r;class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end;puts N.new.filter_map{|x|raise 'first' if x==1;x};class Z;include Enumerable;def each;$late=->(){yield};end;end;r=Z.new.filter_map{|x|puts x.nil?;next 7};puts r.length;puts $late.call.nil?;puts r
""", "470e3f0be3c8406ba3797d38d0e1ffa425e67261ca1f3716e838d54a9d10b63f", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["truthy-return", """
class E;include Enumerable;def each;yield 1;yield 2;yield 3;yield 4;yield 5;end;end
r=E.new.filter_map{|x|if x==1;false;elsif x==2;nil;elsif x==3;0;elsif x==4;'returned';else;[91,92];end};puts r.length,r[0],r[1],r[2]
a=[1,2];class <<a;def each;yield 99;end;end;puts a.filter_map{|x|x+1};class W<Array;def filter_map;super;end;end
h={1=>2,3=>4};puts h.filter_map{|k,v|k+v};class <<h;def each;yield 8,9;end;end;puts h.filter_map{|k,v|k+v}
""", "971c0422ec20642ab5f207f8343cf5d2a3edf723d93b31c1ef7af7193f580f69", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["optional-binding", """
class V;def to_ary;puts 'private to_ary';$ary;end;private :to_ary;end
class E;include Enumerable;def each;yield $value;end;end;$value=V.new;$ary=[41,42];r=E.new.filter_map{|a,b|puts a,b;true};puts r[0]==true;puts E.new.filter_map{|a|puts a.equal?($value);true}.length;$ary=nil;puts E.new.filter_map{|a,b|puts a.equal?($value),b.nil?;true}.length;$ary=false;begin;E.new.filter_map{|a,b|puts 'bad';true};rescue TypeError=>e;puts e.message;end
class V;def respond_to?(n,p);puts n,p;false;end;end;puts E.new.filter_map{|a,b|puts a.equal?($value),b.nil?;true}.length
class M;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;[51,52];end;private :method_missing;end;$value=M.new;r=E.new.filter_map{|a,b|puts a,b;true};puts r[0]==true
class N;end;$value=N.new;puts E.new.filter_map{|a,b|puts a.equal?($value),b.nil?;true}.length
class A<Array;def to_ary;raise 'must not convert actual array';end;end;a=[61,62];class <<a;def to_ary;raise 'must not convert actual array';end;end;$value=a;puts E.new.filter_map{|a,b|puts a,b;true}.length
""", "f67560f660017baef35c58e31b742870e5a964ebc169aee551a05e1dbd14ca25", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["optional-errors", """
class E;include Enumerable;def each;begin;yield $value;ensure;puts 'each ensure';end;end;end
class V;def to_ary;puts 'convert';raise 'conversion failure';end;end;$value=V.new;begin;E.new.filter_map{|a,b|puts 'bad';true};rescue RuntimeError=>e;puts e.message;end
class V;def to_ary(x);puts 'bad';end;private :to_ary;end;begin;E.new.filter_map{|a,b|false};rescue ArgumentError=>e;puts e.message;end
class Deny;def respond_to_missing?(n,p);puts n,p;false;end;def method_missing(n,*args);raise 'must not call';end;end;$value=Deny.new;puts E.new.filter_map{|a,b|puts a.equal?($value),b.nil?;true}.length
class SuperMissing;def method_missing(n,*args);puts n,args.length;super;end;end;$value=SuperMissing.new;puts E.new.filter_map{|a,b|puts a.equal?($value),b.nil?;true}.length
class AssertMissing;def respond_to?(n,p);puts n,p;true;end;def method_missing(n,*args);puts n,args.length;super;end;end;$value=AssertMissing.new;begin;E.new.filter_map{|a,b|false};rescue NoMethodError=>e;puts e.class;end
""", "5a1c7bf0c38031d8c2e9a18aca10a4ddef36110b65518b79381f85248c7329a8", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["raw-no-pack", """
class E;include Enumerable;def each;yield;yield 1,2;yield $value;end;end
class V;def to_ary;raise 'must not convert';end;end;$value=V.new;r=E.new.filter_map{|x|puts x.nil?,x==1,x.equal?($value);x};puts r.length,r[0],r[1].equal?($value)
class M;include Enumerable;def each;yield $value,7;end;end;puts M.new.filter_map{|a,b|puts a.equal?($value),b;a}.length
""", "80d8e138d2ab4f1609bf13f575f0772a315d335be33a12c64d5b9eaa090a8f36", json, optimize, exits];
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
            Run($"$count={count};$result=E.new.filter_map{{|x|x}}");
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
        Run("class F;include Enumerable;def each;$late=->(){yield 7};end;end;$calls=0;$answer=false;$result=F.new.filter_map{|x|$calls=$calls+1;$answer}");
        var frozenResult = Reference(globals["$result"]!);
        frozenResult.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(frozenResult, true);
        Run("puts $late.call.nil?,$calls,$result.length;$answer=nil;puts $late.call.nil?,$calls,$result.length;$answer=0;begin;$late.call;rescue FrozenError=>e;puts e.class;end;puts $calls,$result.length;$answer=true;begin;$late.call;rescue FrozenError=>e;puts e.class;end;puts $calls,$result.length");
        Assert.Equal("true\n1\n0\ntrue\n2\n0\nFrozenError\n3\n0\nFrozenError\n4\n0\n", output.ToString());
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
        Run("$r=Wrapper.new.filter_map{|x|x};$base=Array;$result_class=$r.class;$r<<9");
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
