using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableCountTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
class E;include Enumerable;def each;puts(yield).nil?;puts(yield nil).nil?;puts(yield false).nil?;puts(yield 0).nil?;puts(yield 1,2).nil?;puts(yield [3,4]).nil?;91;end;def size;raise 'size called';end;end
e=E.new;puts e.count;puts e.count{|x|puts x.class;x};puts e.count(nil);puts e.count([1,2]);puts e.count{|x,y|puts x,y;9}
puts({1=>2,3=>4}.count);puts({1=>2,3=>4}.count{|k,v|v==4});puts({1=>2,3=>4}.count([1,2]));puts [1,2].each.count
class Empty;include Enumerable;def each;false;end;end;puts Empty.new.count,Empty.new.count(1),Empty.new.count{raise 'bad'}
""", "ff45ebf59c030b4981fa814ab54d22f60d6470ca03486a96247ec666e576dbb7", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership-arity", """
class E;include Enumerable;def each;puts 'private';yield 5;yield 6;end;private :each;end
class W<E;def count;puts 'wrapper';super;end;end;puts W.new.count
class M;include Enumerable;def method_missing(n,*args);puts n,args.length;puts(yield 7).nil?;end;private :method_missing;end;puts M.new.count{|x|x}
begin;E.new.count(1,2){raise 'bad'};rescue ArgumentError=>e;puts e.message;end
class A;include Enumerable;def each(x);raise 'body';end;end;begin;A.new.count;rescue ArgumentError=>e;puts e.message;end
class N;include Enumerable;end;begin;N.new.count;rescue NoMethodError=>e;puts e.class;end
a=[1,2];class <<a;def each;puts 'custom';yield 99;end;end;puts a.count;class Array;def count;puts 'array wrapper';super;end;end;puts a.count
""", "e9d471ec3518a78377902d32742694de8d0b0dec9df28a9bf81398501f55ed9c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["equality-packing", """
class V;def ==(other);puts 'left',other;9;end;end
class E;include Enumerable;def each;puts(yield V.new).nil?;puts(yield 1,2).nil?;puts(yield).nil?;end;end
puts E.new.count(8)
class Array;def ==(other);puts 'tuple',length,other;$tuple=self;true;end;end;puts E.new.count(8);puts $tuple.length
class Same;def ==(x);raise 'identity skips';end;end;$same=Same.new;class S;include Enumerable;def each;yield $same;end;end;puts S.new.count($same)
""", "958d2b255b698ae2a591970d4e0b98521bffd1c6104f47b2da5281d6d45e871e", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;puts(yield 1).nil?;puts(yield 2).nil?;ensure;puts 'each ensure';end;end;end
puts(E.new.count{|x|begin;break 7;ensure;puts 'block ensure';end});def ret;E.new.count{|x|return 11};17;end;puts ret
puts catch(:tag){E.new.count{|x|throw :tag,19};23};puts E.new.count{|x|next x==2};n=0;puts E.new.count{|x|n=n+1;redo if n==1;true};puts n
class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.count{|x|true}
class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end;puts N.new.count{|x|raise 'first' if x==1;true}
""", "a28421902068437af09fb3ecf610c04bb55c458ecdd2c317a4e54d01b201cd7c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained-reentry", """
class E;include Enumerable;def each;$late=->(x){yield x};puts(yield 1).nil?;puts(yield 2).nil?;99;end;end
puts E.new.count{|x|puts x;if x==1;puts $late.call(5).nil?;end;true};puts $late.call(3).nil?,$late.call(4).nil?
puts E.new.count;puts $late.call(9).nil?
class V;def ==(x);puts x;if x==1;puts $again.call(2).nil?;end;true;end;end
class R;include Enumerable;def each;$again=->(x){yield V.new};puts(yield V.new).nil?;end;end;puts R.new.count(2);puts $again.call(3).nil?
class Z;include Enumerable;def each;$zero=->(){yield};end;end;puts Z.new.count{puts 'late';true};puts $zero.call.nil?
""", "f423720165ca670be638838bcccb47ce48e1254e3e0208f9ef6f52237f296932", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["mutation-current", """
$a=[1,2];class E;include Enumerable;def each;$a.each{|x|yield x};end;end;e=E.new;puts e.count{|x|$a<<3 if x==1;true};$a=[1,2,3];puts e.count{|x|$a.clear;true}
class E;def each;yield 9;end;private :each;end;puts e.count(9)
class V;def ==(x);puts 'old';class <<self;def ==(x);puts 'new';true;end;end;false;end;end;$v=V.new;class P;include Enumerable;def each;yield $v;yield $v;end;end;puts P.new.count(9)
""", "18fd48aa450c6f8a95edfa98f362bf7fb015dcdff5d3030bef9c43fe9d5394d8", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["warning-order", """
class <<Warning;def warn(s);puts 'warning';end;end
class E;include Enumerable;def each;puts 'each';yield 1;end;end;puts E.new.count(1){raise 'unused'}
class Empty;include Enumerable;def each;puts 'empty';end;end;puts Empty.new.count(1){raise 'unused'}
begin;E.new.count(1,2){raise 'unused'};rescue ArgumentError=>e;puts e.message;end
class <<Warning;def warn(s);puts 'raising warning';raise 'warn failure';end;end;begin;E.new.count(1){true};rescue RuntimeError=>e;puts e.message;end
""", "ea1cf723298094a14336184cd13bb4a8825fbe280de33cec122236fbf77eaf15", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-binding", """
class E;include Enumerable;def each(*args,**kw);puts args.length,kw.length;yield({k:7});yield 1,2;yield;end;end
puts E.new.count(k:7);puts E.new.count(**{});puts E.new.count{|x,y|puts x.class,y.nil?;false}
class V;def to_ary;puts 'conversion';[11,12];end;end;class P;include Enumerable;def each;yield V.new;end;end;puts P.new.count{|x,y|puts x,y;true};puts P.new.count
""", "0ee72d4b7fa1ead4cba3e8f96c93323aafd79e0c5af9c1902aa61b0ba5a0e741", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["yielded-keyword-arguments", """
def bind_count_argument(a = :none, k: :none)
  puts a.class, k.equal?(:none)
end
class CountKeywordYields
  include Enumerable
  def each
    puts 'each'
    $late_count = -> { yield(**{}) }
    puts((yield $payload, **$keywords).nil?)
    puts((yield **$keywords).nil?)
    puts((yield $payload, **{}).nil?)
    puts((yield $plain).nil?)
    puts $late_count.call.nil?
  end
  private :each
end
class << Warning
  def warn(s); puts 'warning'; end
end
$payload = Object.new
$keywords = { k: $payload }
$plain = {}
e = CountKeywordYields.new
puts e.count { |a, b|
  bind_count_argument(a)
  puts b[:k].equal?($payload), $late_count.call.nil? if b
  puts a.equal?($plain), a.equal?($keywords), a[:k].equal?($payload) if a.class == Hash
  a.nil? || a.equal?($plain) || b
}
puts $late_count.call.nil?
puts e.count(nil) { raise 'unused block' }, e.count($payload), e.count
class CountItem
  def ==(other); raise 'reversed equality'; end
end
class Array
  def ==(other)
    puts 'array equality', length
    puts self[1].equal?($keywords), self[1][:k].equal?($payload) if length == 2
    length == 2
  end
end
puts e.count(CountItem.new)
""", "c9a78ad788b1105d5afd425dbd94630e1678e687fdf3a7934fd8395fe77e6479", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["noarg-no-pack", """
class Array;def ==(x);raise 'comparison';end;end
class V;def to_ary;raise 'packing conversion';end;def ==(x);raise 'comparison';end;end
class E;include Enumerable;def each;puts(yield V.new).nil?;puts(yield 1,2,3,4).nil?;puts(yield).nil?;end;def size;raise 'size';end;end
puts E.new.count;puts E.new.count{|x|true}
""", "ae385078735710f6af4334b9d4a3ab2179aecce4b79c1c836e76239d67875797", json, optimize, exits];
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void ExcessArityUsesNativeRequiredOneDiagnostic(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        using var code = runtime.PrepareBytecode("class E;include Enumerable;def each;raise 'must not run';end;end;begin;E.new.count(1,2);rescue ArgumentError=>e;puts e.message;end;begin;E.new.count(1,2){raise 'bad'};rescue ArgumentError=>e;puts e.message;end", useJson: json);
        code.Execute();
        Assert.Equal("wrong number of arguments (given 2, expected 1)\nwrong number of arguments (given 2, expected 1)\n", output.ToString());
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
    [Theory][InlineData(false)][InlineData(true)]
    public void WarningStateUsesRbWarnGateAndPackedItemHasNativeArgcCapacity(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$n=nil;$f=false;$t=true;class <<Warning;def warn(s);puts 'warning';end;end;class E;include Enumerable;def each;puts 'each';yield 1;end;end");
        var globals = Globals(runtime);
        foreach (var state in new[] { "$n", "$f", "$t" })
        {
            globals["$VERBOSE"] = globals[state];
            Run("puts E.new.count(1){raise 'unused'}");
        }
        Assert.Equal("each\n1\nwarning\neach\n1\nwarning\neach\n1\n", output.ToString());
        Run("class Array;def ==(other);$tuple=self;true;end;end;class P;include Enumerable;def each;yield 1,2,3,4;end;end;$count=P.new.count(9)");
        var tuple = globals["$tuple"]!.GetType().GetProperty("Reference")!.GetValue(globals["$tuple"])!;
        var type = tuple.GetType();
        Assert.Equal(8, type.GetField("nativeCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(tuple));
        Assert.Equal(8, type.GetField("nativeEmbedCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(tuple));
        Assert.Equal(4, type.GetProperty("Count")!.GetValue(tuple));
    }
    [Theory][InlineData(false, false)][InlineData(false, true)][InlineData(true, false)][InlineData(true, true)]
    public void PreparedCountResolvesCurrentPrivateEach(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("class E;include Enumerable;def each;yield 1;end;private :each;end;$e=E.new");
        using var prepared = runtime.PrepareBytecode("puts $e.count", useJson: json);
        prepared.Execute();
        Run("class E;def each;yield 2;yield 3;end;private :each;end");
        prepared.Execute();
        Assert.Equal("1\n2\n", output.ToString());
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }

}
