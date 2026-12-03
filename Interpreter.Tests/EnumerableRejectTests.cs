using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableRejectTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-yield", """
def forward_reject_entry(value=:missing, k: :missing)
  puts value.class, k.class
end

class RejectKeywordYields
  include Enumerable

  def each
    $late_rejection = ->() { yield **$empty_keywords }
    puts((yield **$source).nil?)
    yield $source
    yield $empty_keywords
    yield **$empty_keywords
    puts((yield :skip, **$empty_keywords).nil?)
    yield 9, **$source
  end

  private :each
end

$empty_keywords = {}
$nested = [7]
$source = {k: $nested}
seen = []
result = RejectKeywordYields.new.reject.each do |entry|
  puts entry.class
  if entry.class == Hash
    forward_reject_entry(entry)
  elsif entry.class == Array
    entry << :changed
    forward_reject_entry(entry[1])
  end
  seen << entry
  entry.equal?(:skip) ? 0 : nil
end

puts result.length, result[0].equal?(seen[0]), result[0].equal?($source)
puts result[0][:k].equal?($nested), result[1].equal?($source), result[2].equal?($empty_keywords)
puts result[3].nil?, result[4].equal?(seen[5]), result[4][0], result[4][2]
forward_reject_entry(result[4][1])
puts $late_rejection.call.nil?, result.length, result[5].nil?
puts $late_rejection.call.nil?, result.length, result[6].nil?
""", "8fa4110f7eb6f2e6ad1dba64cb00f3dbdc67ae1e389f2300b66918326cb4f444", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
class E;include Enumerable;def each;yield;yield nil;yield false;yield 0;yield 1,2;yield [3,4];91;end;end
e=E.new;puts e.reject{|x|puts x.class;true};puts e.reject{|x,y|puts x,y;9};puts e.reject{false}.length;puts e.reject{nil}.length;puts e.reject{0}.length;begin;e.reject(1){puts 'bad'};rescue ArgumentError=>x;puts x.message;end;begin;e.reject(1);rescue ArgumentError=>x;puts x.message;end
puts({1=>2,3=>4}.reject{|k,v|v==4});puts({1=>2}.reject{true}.class);puts [5,6].each.reject{|x|x==6};class Empty;include Enumerable;def each;false;end;end;r=Empty.new.reject{raise 'bad'};puts r.class,r.length;r<<7;puts r
""", "c229095fc94036f8e6057019224582de0d544c662499448774992bc2690a2b43", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["packed-identity", """
class E;include Enumerable;def each;yield 1,2;yield [3,4];yield;end;end;i=0;r=E.new.reject{|x|i=i+1;if i==1;x<<9;$first=x;elsif i==2;x.clear;$second=x;else;puts x.nil?;end;false};puts r.length,r[0].equal?($first),r[1].equal?($second),r[2].nil?;puts r[0];puts r[1].length;s='x';class P;include Enumerable;def each;yield $payload;end;end;$payload=s;r=P.new.reject{|x|x<<'y';false};puts r[0].equal?(s),r
""", "9a9395ef5f43380bc7d06f32e1dfae158f4902f6b8b1a585c3dea47c97717e08", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end;class W<E;def reject;puts 'wrapper';super;end;end;puts W.new.reject{|x|false};class Missing;include Enumerable;def method_missing(n,*args);puts n,args.length;yield 7;if false;super;end;end;private :method_missing;end;puts Missing.new.reject{|x|false};a=[1,2];class <<a;def each;yield 99;end;end;puts a.reject{|x|false};class Array;def reject;puts 'array wrapper';super;end;end;puts a.reject{|x|false};h={1=>2};class <<h;def reject;puts 'hash wrapper';super;end;end;puts h.reject{false}.class;class MissingEach;include Enumerable;end;begin;MissingEach.new.reject{false};rescue NoMethodError=>e;puts e.class;end
class Hash;def reject;puts 'generic hash';super;end;end;r={1=>2,3=>4}.reject{|k,v|v==2};puts r.class,r.length,r[0];class Array;def reject;super;end;end;puts a.reject{|x|false}
""", "738e1634990bff0b914ab0e785379da97d41c9387ff2c62d33db184a7c887298", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;yield 1;yield 2;ensure;puts 'each ensure';end;end;end
puts(E.new.reject{|x|begin;break 7;ensure;puts 'block ensure';end});def selected_return;E.new.reject{|x|return 11};17;end;puts selected_return;puts catch(:tag){E.new.reject{|x|throw :tag,19};23};puts E.new.reject{|x|next x==2};count=0;puts E.new.reject{|x|count=count+1;redo if count==1;true};puts count;begin;E.new.reject{|x|raise 'block'};rescue RuntimeError=>e;puts e.message;end;class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.reject{|x|true};class Bad;include Enumerable;def each;begin;yield 1;ensure;raise 'ensure';end;end;end;begin;Bad.new.reject{true};rescue RuntimeError=>e;puts e.message;end
""", "6a5139709e45cf620f632abd2eecb0b760f6aaba51e937d38ce0ce381319a78c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained", """
class E;include Enumerable;def each;$late=->(x,y){yield x,y};puts(yield 1,2).nil?;99;end;end;e=E.new;r=e.reject{|x|puts x;x<<9;false};puts r;puts $late.call(3,4).nil?;puts r;r<<100;puts $late.call(5,6).nil?;puts r;class B;include Enumerable;def each;$late=->(){yield 8};end;end;r=B.new.reject{|x|break 17};puts r.length;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;class R;include Enumerable;def each;$late=->(){yield 9};end;end;def escaped_return;r=R.new.reject{|x|return x};r;end;r=escaped_return;begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;puts r.length
""", "2d085927f493d33a572cd7cee9afd5d8502b87d5d5fbc05893188be3eaa7279a", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["mutation-reentry", """
class E;include Enumerable;def each;@a=[1,2];@a.each{|x|yield x};end;def append;@a<<3;end;end;e=E.new;puts e.reject{|x|e.append if x==1;false};class E;def each;yield 1;yield 2;end;end;puts e.reject{|x|puts e.reject{|y|y!=2};false};a=[1,2];class Wrapper;include Enumerable;def each;$a.each{|x|yield x};end;end;$a=a;puts Wrapper.new.reject{|x|a.clear;false}
""", "9f76cb82f2476a227aa8f546f3bf5292f3cf06f67821666d7c048318a407f1a7", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager each';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.reject;$size=Object.new;puts m.size.equal?($size);class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?;class M;include Enumerable;def each;end;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.reject.size;class N;include Enumerable;def each;end;end;puts N.new.reject.size.nil?;class R;include Enumerable;def each;end;def size;raise 'size failure';end;private :size;end;r=R.new.reject;begin;r.size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ensure-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};begin;yield 1;ensure;yield 2;puts 'ensure';end;end;end;r=E.new.reject{|x|false};puts r;puts $late.call(3).nil?;puts r;class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end;puts N.new.reject{|x|raise 'first' if x==1;false};class Z;include Enumerable;def each;$late=->(){yield};end;end;r=Z.new.reject{|x|puts x.nil?;next false};puts r.length;puts $late.call.nil?;puts r.length,r[0].nil?
""", "99354e2ef20b67274d75084c8afc3efe99d9dbdf0aa3c7a8225bdbc25a51fd96", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["optional-binding", """
class V;def to_ary;puts 'private to_ary';$ary;end;private :to_ary;end
class E;include Enumerable;def each;yield $value;end;end;$value=V.new;$ary=[41,42];r=E.new.reject{|a,b|puts a,b;false};puts r[0].equal?($value);puts E.new.reject{|a|puts a.equal?($value);false}.length;$ary=nil;puts E.new.reject{|a,b|puts a.equal?($value),b.nil?;false}.length;$ary=false;begin;E.new.reject{|a,b|puts 'bad';false};rescue TypeError=>e;puts e.message;end
class V;def respond_to?(n,p);puts n,p;false;end;end;puts E.new.reject{|a,b|puts a.equal?($value),b.nil?;false}.length
class M;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;[51,52];end;private :method_missing;end;$value=M.new;r=E.new.reject{|a,b|puts a,b;false};puts r[0].equal?($value)
class N;end;$value=N.new;puts E.new.reject{|a,b|puts a.equal?($value),b.nil?;false}.length
class A<Array;def to_ary;raise 'must not convert actual array';end;end;a=[61,62];class <<a;def to_ary;raise 'must not convert actual array';end;end;$value=a;puts E.new.reject{|a,b|puts a,b;false}.length
""", "f67560f660017baef35c58e31b742870e5a964ebc169aee551a05e1dbd14ca25", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["optional-errors", """
class E;include Enumerable;def each;begin;yield $value;ensure;puts 'each ensure';end;end;end
class V;def to_ary;puts 'convert';raise 'conversion failure';end;end;$value=V.new;begin;E.new.reject{|a,b|puts 'bad';false};rescue RuntimeError=>e;puts e.message;end
class V;def to_ary(x);puts 'bad';end;private :to_ary;end;begin;E.new.reject{|a,b|false};rescue ArgumentError=>e;puts e.message;end
class Deny;def respond_to_missing?(n,p);puts n,p;false;end;def method_missing(n,*args);raise 'must not call';end;end;$value=Deny.new;puts E.new.reject{|a,b|puts a.equal?($value),b.nil?;false}.length
class SuperMissing;def method_missing(n,*args);puts n,args.length;super;end;end;$value=SuperMissing.new;puts E.new.reject{|a,b|puts a.equal?($value),b.nil?;false}.length
class AssertMissing;def respond_to?(n,p);puts n,p;true;end;def method_missing(n,*args);puts n,args.length;super;end;end;$value=AssertMissing.new;begin;E.new.reject{|a,b|false};rescue NoMethodError=>e;puts e.class;end
""", "5a1c7bf0c38031d8c2e9a18aca10a4ddef36110b65518b79381f85248c7329a8", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["enumerators", """
class E;include Enumerable;def each;puts 'each';yield 5;end;private :each;def size;puts 'size';7;end;private :size;end;e=E.new;m=e.reject;puts 'created';puts m.class,m.each.equal?(m),m.size;copy=m.each(17);puts copy.size.nil?;class E;def each;puts 'current each';yield 9;end;private :each;def size;puts 'current size';false;end;private :size;end;puts m.size==false;puts m.each{|x|false};class E;def reject;puts 'current reject';yield 13;end;private :reject;end;puts m.each{|x|false};begin;copy.each{false};rescue ArgumentError=>e;puts e.message;end
""", "9cd61ae7a6a2dd78d3c079389b011108278cda29102ecd611c6ec1bacd9e4225", json, optimize, exits];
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
            Run($"$count={count};$result=E.new.reject{{|x|false}}");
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
        Run("class F;include Enumerable;def each;$late=->(){yield **{}};end;end;$calls=0;$answer=true;$result=F.new.reject{|x|raise 'expected nil' unless x.nil?;$calls=$calls+1;$answer}");
        var frozenResult = Reference(globals["$result"]!);
        frozenResult.GetType().GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(frozenResult, true);
        Run("puts $late.call.nil?,$calls,$result.length;$answer=0;puts $late.call.nil?,$calls,$result.length;$answer=false;begin;$late.call;rescue FrozenError=>e;puts e.class;end;puts $calls,$result.length;$answer=nil;begin;$late.call;rescue FrozenError=>e;puts e.class;end;puts $calls,$result.length");
        Assert.Equal("true\n1\n0\ntrue\n2\n0\nFrozenError\n3\n0\nFrozenError\n4\n0\n", output.ToString());
    }

    [Theory][InlineData(false)][InlineData(true)]
    public void PackedTupleHasArgcCapacityAndCapturedIdentity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class E;include Enumerable;def each;yield 1,2,3,4;end;end;$result=E.new.reject{|x|$tuple=x;false}");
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
        Run("$r=Wrapper.new.reject{|x|false};$base=Array;$result_class=$r.class;$r<<9");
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
