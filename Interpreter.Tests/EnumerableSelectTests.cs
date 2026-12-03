using System.Collections;
using System.Linq.Expressions;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableSelectTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-yield", """
def observe_selection(value=:missing, k: :missing)
  puts value.class, k
end

class SelectionYields
  include Enumerable

  def each
    raise 'stale each'
  end
end

def exercise_selection(enumerator)
  packed = nil
  copy = nil
  result = enumerator.each do |entry|
    puts :predicate, entry.class
    if entry.equal?($rejected)
      false
    else
      if entry.class == Array
        packed = entry
        entry << :mutation
      elsif entry.class == Hash
        observe_selection(entry)
        copy = entry unless entry.equal?($source) || entry.equal?($empty)
      end
      true
    end
  end

  puts result.length, result[0].nil?, result[1].nil?, result[2].equal?(copy)
  puts result[2].equal?($source), result[2][:nested].equal?($nested)
  puts result[3].equal?($source), result[4].equal?($empty), result[5].equal?(packed)
  puts result[5][0], result[5][2]
  observe_selection(result[5][1])

  puts $later.call($rejected, $empty).nil?, result.length
  single = [21, 22]
  puts $later.call(single, $empty).nil?, result.length
  puts result[6].equal?(single), result[6].equal?(packed), single[2]
  puts $later.call(31, $source).nil?, result.length
  puts result[7].equal?(packed), result[7][0], result[7][2]
  puts result[7][1].equal?($source), result[7][1][:nested].equal?($nested)
  observe_selection(result[7][1])
end

$empty = {}
$nested = [17]
$source = {k: 8, nested: $nested}
$rejected = :rejected
receiver = SelectionYields.new
selection = receiver.select
all = receiver.find_all
filter = receiver.filter

class SelectionYields
  def each
    $later = ->(first, keywords) { yield first, **keywords }
    puts((yield **$empty).nil?)
    puts((yield nil).nil?)
    puts((yield **$source).nil?)
    puts((yield $source).nil?)
    puts((yield $empty).nil?)
    puts((yield 11, **$source).nil?)
    puts((yield $rejected, **$empty).nil?)
    99
  end

  private :each
end

puts :select
exercise_selection(selection)
puts :find_all
exercise_selection(all)
puts :filter
exercise_selection(filter)

array = [41, 42]
class << array
  def each
    yield **$source
  end
end
puts :array_select, array.select { true }
puts :array_filter, array.filter { true }
puts :array_find_all
observe_selection(array.find_all { true }[0])
""", "161fb8bfdfd4ee0a142ef839051a1170974db52fc07b4a66a82803d8ad8be262", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
class E;include Enumerable;def each;yield;yield nil;yield false;yield 0;yield 1,2;yield [3,4];91;end;end
e=E.new;puts e.select{|x|puts x.class;true};puts e.find_all{|x,y|puts x,y;9};puts e.filter{false}.length;puts e.select{nil}.length;puts e.filter{0}.length;begin;e.select(1){puts 'bad'};rescue ArgumentError=>x;puts x.message;end;begin;e.filter(1);rescue ArgumentError=>x;puts x.message;end
puts({1=>2,3=>4}.find_all{|k,v|v==4});puts({1=>2}.select{true}.class);puts [5,6].each.filter{|x|x==6};class Empty;include Enumerable;def each;false;end;end;r=Empty.new.select{raise 'bad'};puts r.class,r.length;r<<7;puts r
""", "aabb259506aa89b0633a98ae02b5986cbbd28855653f8e0231f194338492a1b5", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["packed-identity", """
class E;include Enumerable;def each;yield 1,2;yield [3,4];yield;end;end;i=0;r=E.new.select{|x|i=i+1;if i==1;x<<9;$first=x;elsif i==2;x.clear;$second=x;else;puts x.nil?;end;true};puts r.length,r[0].equal?($first),r[1].equal?($second),r[2].nil?;puts r[0];puts r[1].length;s='x';class P;include Enumerable;def each;yield $payload;end;end;$payload=s;r=P.new.filter{|x|x<<'y';true};puts r[0].equal?(s),r
""", "9a9395ef5f43380bc7d06f32e1dfae158f4902f6b8b1a585c3dea47c97717e08", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end;class W<E;def select;puts 'wrapper';super;end;end;puts W.new.select{|x|true};class Missing;include Enumerable;def method_missing(n,*args);puts n,args.length;yield 7;if false;super;end;end;private :method_missing;end;puts Missing.new.find_all{|x|true};a=[1,2];class <<a;def each;yield 99;end;end;puts a.select{|x|true};class Array;def select;puts 'array wrapper';super;end;end;puts a.select{|x|true};h={1=>2};class <<h;def select;puts 'hash wrapper';super;end;end;puts h.select{true}.class;class MissingEach;include Enumerable;end;begin;MissingEach.new.filter{true};rescue NoMethodError=>e;puts e.class;end
""", "422a4e0151c69da543d209fb5641302152e5d1a8a1cf6d98fe222202467aba80", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;yield 2;ensure;puts 'each ensure';end;end;end
puts(E.new.select{|x|begin;break 7;ensure;puts 'block ensure';end});def selected_return;E.new.find_all{|x|return 11};17;end;puts selected_return;puts catch(:tag){E.new.filter{|x|throw :tag,19};23};puts E.new.select{|x|next x==2};count=0;puts E.new.select{|x|count=count+1;redo if count==1;true};puts count;begin;E.new.find_all{|x|raise 'block'};rescue RuntimeError=>e;puts e.message;end;class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.select{|x|true};class Bad;include Enumerable;def each;begin;yield 1;ensure;raise 'ensure';end;end;end;begin;Bad.new.filter{true};rescue RuntimeError=>e;puts e.message;end
""", "18c674e7e1f1c7ed317450ed67b9ef7ca1f861dd6ea3135f61550c68347d832e", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained", """
class E;include Enumerable;def each;$late=->(x,y){yield x,y};puts(yield 1,2).nil?;99;end;end;e=E.new;r=e.select{|x|puts x;x<<9;true};puts r;puts $late.call(3,4).nil?;puts r;r<<100;puts $late.call(5,6).nil?;puts r;class B;include Enumerable;def each;$late=->(){yield 8};end;end;r=B.new.find_all{|x|break 17};puts r.length;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;class R;include Enumerable;def each;$late=->(){yield 9};end;end;def escaped_return;r=R.new.filter{|x|return x};r;end;r=escaped_return;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;puts r.length
""", "2d085927f493d33a572cd7cee9afd5d8502b87d5d5fbc05893188be3eaa7279a", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["mutation-reentry", """
class E;include Enumerable;def each;@a=[1,2];@a.each{|x|yield x};end;def append;@a<<3;end;end;e=E.new;puts e.find_all{|x|e.append if x==1;true};class E;def each;yield 1;yield 2;end;end;puts e.select{|x|puts e.filter{|y|y==2};true};a=[1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end;$a=a;puts Wrapper.new.select{|x|a.clear;true}
""", "9f76cb82f2476a227aa8f546f3bf5292f3cf06f67821666d7c048318a407f1a7", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["enumerators", """
class E;include Enumerable;def each;puts 'each';yield 5;end;def size;puts 'size';7;end;private :each;private :size;end;e=E.new;m=e.select;c=e.find_all;f=e.filter;puts 'created';puts m.class,m.each.equal?(m),m.size,c.size,f.size;copy=c.each(17);puts copy.size.nil?;class E;def each;puts 'current each';yield 9;end;private :each;def find_all;puts 'current find_all';yield 13;end;private :find_all;def filter;puts 'current filter';yield 17;end;private :filter;def size;puts 'current size';false;end;private :size;end;puts m.size==false;puts m.each{|x|true};puts c.each{|x|true};puts f.each{|x|true};begin;copy.each{true};rescue ArgumentError=>e;puts e.message;end
""", "2193f228a84ceed2ec3c7201444147ebf9ec7e9c60b0744e2d9ee0961de32867", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager each';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.select;$size=Object.new;puts m.size.equal?($size);class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?;class M;include Enumerable;def each;end;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.find_all.size;class N;include Enumerable;def each;end;end;puts N.new.filter.size.nil?;class R;include Enumerable;def each;end;def size;raise 'size failure';end;private :size;end;r=R.new.select;begin;r.size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ensure-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};begin;yield 1;ensure;yield 2;puts 'ensure';end;end;end;r=E.new.select{|x|true};puts r;puts $late.call(3).nil?;puts r;class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end;puts N.new.find_all{|x|raise 'first' if x==1;true};class Z;include Enumerable;def each;$late=->(){yield};end;end;r=Z.new.filter{|x|puts x.nil?;next true};puts r.length;puts $late.call.nil?;puts r.length,r[0].nil?
""", "99354e2ef20b67274d75084c8afc3efe99d9dbdf0aa3c7a8225bdbc25a51fd96", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["optional-binding", """
class V;def to_ary;puts 'private to_ary';$ary;end;private :to_ary;end
class E;include Enumerable;def each;yield $value;end;end;$value=V.new;$ary=[41,42];r=E.new.select{|a,b|puts a,b;true};puts r[0].equal?($value);puts E.new.select{|a|puts a.equal?($value);true}.length;$ary=nil;puts E.new.find_all{|a,b|puts a.equal?($value),b.nil?;true}.length;$ary=false;begin;E.new.filter{|a,b|puts 'bad';true};rescue TypeError=>e;puts e.message;end
class V;def respond_to?(n,p);puts n,p;false;end;end;puts E.new.select{|a,b|puts a.equal?($value),b.nil?;true}.length
class M;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;[51,52];end;private :method_missing;end;$value=M.new;r=E.new.filter{|a,b|puts a,b;true};puts r[0].equal?($value)
class N;end;$value=N.new;puts E.new.select{|a,b|puts a.equal?($value),b.nil?;true}.length
class A<Array;def to_ary;raise 'must not convert actual array';end;end;a=[61,62];class <<a;def to_ary;raise 'must not convert actual array';end;end;$value=a;puts E.new.select{|a,b|puts a,b;true}.length
""", "f67560f660017baef35c58e31b742870e5a964ebc169aee551a05e1dbd14ca25", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["optional-errors", """
class E;include Enumerable;def each;begin;yield $value;ensure;puts 'each ensure';end;end;end
class V;def to_ary;puts 'convert';raise 'conversion failure';end;end;$value=V.new;begin;E.new.filter{|a,b|puts 'bad';true};rescue RuntimeError=>e;puts e.message;end
class V;def to_ary(x);puts 'bad';end;private :to_ary;end;begin;E.new.select{|a,b|true};rescue ArgumentError=>e;puts e.message;end
class Deny;def respond_to_missing?(n,p);puts n,p;false;end;def method_missing(n,*args);raise 'must not call';end;end;$value=Deny.new;puts E.new.find_all{|a,b|puts a.equal?($value),b.nil?;true}.length
class SuperMissing;def method_missing(n,*args);puts n,args.length;super;end;end;$value=SuperMissing.new;puts E.new.select{|a,b|puts a.equal?($value),b.nil?;true}.length
class AssertMissing;def respond_to?(n,p);puts n,p;true;end;def method_missing(n,*args);puts n,args.length;super;end;end;$value=AssertMissing.new;begin;E.new.filter{|a,b|true};rescue NoMethodError=>e;puts e.class;end
""", "5a1c7bf0c38031d8c2e9a18aca10a4ddef36110b65518b79381f85248c7329a8", json, optimize, exits];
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyKeywordYieldAndPositionalNilHaveDistinctPredicateArity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source)
        {
            using var code = runtime.PrepareBytecode(source, useJson: json);
            code.Execute();
        }

        Run("""
class SelectRawYields
  include Enumerable

  def each
    $raw_late = ->() { puts((yield **$raw_empty).nil?) }
    puts((yield).nil?)
    puts((yield nil).nil?)
    puts((yield **$raw_empty).nil?)
    puts((yield nil, **$raw_empty).nil?)
  end
end
$raw_empty = {}
$raw_receiver = SelectRawYields.new
$raw_true = true
""");
        var globals = Globals(runtime);
        var recorder = new RawYieldRecorder(globals["$raw_true"]!, output);
        var value = globals["$raw_true"]!.GetType();
        var rubyBlock = typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyBlock")!;
        var capture = typeof(RawYieldRecorder).GetMethod(nameof(RawYieldRecorder.Capture))!
            .MakeGenericMethod(value).CreateDelegate(rubyBlock, recorder);
        var array = value.MakeArrayType();
        var noArguments = Expression.New(typeof(ReadOnlySpan<>).MakeGenericType(value).GetConstructor([array])!,
            Expression.Constant(Array.CreateInstance(value, 0), array));
        var receiver = Expression.Parameter(typeof(object));
        var dispatch = typeof(RubyInterpreter).GetMethod("InvokeEnumerableProtocol",
            BindingFlags.Instance | BindingFlags.NonPublic)!;
        var call = Expression.Call(Expression.Constant(runtime), dispatch, Expression.Convert(receiver, value),
            Expression.Constant("select"), noArguments, Expression.Constant(capture, rubyBlock));
        var select = Expression.Lambda<Func<object, object>>(Expression.Convert(call, typeof(object)), receiver).Compile();
        globals["$raw_result"] = select(globals["$raw_receiver"]!);

        Run("""
puts $raw_result.length
$raw_late.call
puts $raw_result.length, $raw_result[4].nil?
""");
        Assert.Equal("0\ntrue\n1\ntrue\n0\ntrue\n1\ntrue\n4\n0\ntrue\n5\ntrue\n", output.ToString());
    }

    private sealed class RawYieldRecorder(object truthy, TextWriter output)
    {
        public TValue Capture<TValue>(ReadOnlySpan<TValue> values)
        {
            output.WriteLine(values.Length);
            return (TValue)truthy;
        }
    }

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
            Run($"$count={count};$result=E.new.select{{|x|true}}");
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
        Run("class F;include Enumerable;def each;$late=->(){yield 7};end;end;$calls=0;$answer=false;$result=F.new.find_all{|x|$calls=$calls+1;$answer}");
        var frozenResult = Reference(globals["$result"]!);
        frozenResult.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(frozenResult, true);
        Run("puts $late.call.nil?,$calls,$result.length;$answer=nil;puts $late.call.nil?,$calls,$result.length;$answer=true;begin;$late.call;rescue FrozenError=>e;puts e.class;end;puts $calls,$result.length");
        Assert.Equal("true\n1\n0\ntrue\n2\n0\nFrozenError\n3\n0\n", output.ToString());
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void PackedTupleHasArgcCapacityAndCapturedIdentity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class E;include Enumerable;def each;yield 1,2,3,4;end;end;$result=E.new.filter{|x|$tuple=x;true}");
        var globals = Globals(runtime);
        var tuple = Reference(globals["$tuple"]!);
        var type = tuple.GetType();
        Assert.Equal(8, type.GetField("nativeCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(tuple));
        Assert.Equal(8, type.GetField("nativeEmbedCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(tuple));
        Run("puts $result[0].equal?($tuple);$tuple.clear;puts $result[0].length");
        Assert.Equal("true\n0\n", output.ToString());
        Assert.Equal(0, type.GetProperty("Count")!.GetValue(tuple));
        Assert.Same(tuple, Reference(globals["$tuple"]!));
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
        Run("$r=Wrapper.new.select{|x|true};$base=Array;$result_class=$r.class;$r<<9");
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
