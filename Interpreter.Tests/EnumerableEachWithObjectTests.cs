using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableEachWithObjectTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
class E;include Enumerable;def each(*args,**kw);puts args.length,kw.length;puts(yield);puts(yield nil);puts(yield 1,2);puts(yield [3,4]);91;end;end
memo=[];e=E.new;puts e.each_with_object(memo){|x,m|puts x.class,x,m.equal?(memo);m<<x;17}.equal?(memo);puts memo.length
puts [5,6].each_with_object(7){|x,m|puts x,m};puts({1=>2}.each_with_object(nil){|x,m|puts x,m.nil?}.nil?)
class Z;include Enumerable;def each;false;end;end;memo=Object.new;puts Z.new.each_with_object(memo){raise 'bad'}.equal?(memo)
""", "141f92b385708860385dd0ba6c2e23d021e8d41875316cfe435ac64112a446f3", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership-arity", """
class E;include Enumerable;def each;puts 'private';yield 5;end;private :each;end
class W<E;def each_with_object(a);puts 'wrapper';super;end;end;memo=[];puts W.new.each_with_object(memo){|x,m|puts x,m.equal?(memo);17}.equal?(memo)
class M;include Enumerable;def method_missing(n,*args,**kw);puts n,args.length,kw.length;puts(yield 7);end;private :method_missing;end;puts M.new.each_with_object(9){|x,m|puts x,m;23}
begin;E.new.each_with_object;rescue ArgumentError=>e;puts e.message;end
begin;E.new.each_with_object(1,2){raise 'block'};rescue ArgumentError=>e;puts e.message;end
class A;include Enumerable;def each(x);raise 'body';end;end;begin;A.new.each_with_object(9){raise 'block'};rescue ArgumentError=>e;puts e.message;end
a=[1,2];class <<a;def each;yield 99;end;end;puts a.each_with_object(11){|x,m|puts x,m}
""", "60aace1033161ae7fa3cc89773cf464226efe08ab24466518fc1463b3586d458", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;puts(yield 1);puts(yield 2);ensure;puts 'each ensure';end;end;end
puts(E.new.each_with_object(31){|x,m|begin;break 7;ensure;puts 'block ensure';end});def ret;E.new.each_with_object(31){|x,m|return 11};17;end;puts ret
puts catch(:tag){E.new.each_with_object(31){|x,m|throw :tag,19};23};puts E.new.each_with_object(31){|x,m|next x+m+10}
count=0;E.new.each_with_object(31){|x,m|puts m;count=count+1;redo if count==1;count};puts count
begin;E.new.each_with_object(31){raise 'block'};rescue RuntimeError=>e;puts e.message;end
class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.each_with_object(31){|x,m|x}
""", "3a3aeb4dd9f7a5ea2aa24f2230b8fb9020731dea1f6744f471bae55cf1724c1e", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained-reentry", """
class E;include Enumerable;def each;$late=->(x){yield x};puts(yield 1);99;end;end;memo=[]
r=E.new.each_with_object(memo){|x,m|puts x,m.equal?(memo);m<<x;if x==1;puts $late.call(2);end;x+10};puts r.equal?(memo);puts $late.call(3);puts $late.call(4);puts memo
class Z;include Enumerable;def each;$zero=->(){yield};end;end;puts Z.new.each_with_object(false){|x,m|puts x.nil?,m;30}==false;puts $zero.call,$zero.call
class B;include Enumerable;def each;$break=->(){yield 8};end;end;B.new.each_with_object(1){break 17};begin;$break.call;rescue LocalJumpError=>e;puts e.message;end
""", "29b5b56b66d82c92b508950717de48dc4f4e8cf87d73abea79e9449953c256f8", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["enumerators", """
class E;include Enumerable;def each(*args);puts 'each',args.length;yield 5;end;def size;puts 'size';$size;end;private :each;private :size;end;e=E.new;memo=[];$size=false;m=e.each_with_object(memo);puts 'created',m.class,m.each.equal?(m),m.size==false
copy=m.each(9);puts copy.size.nil?;puts m.each{|x,v|puts x,v.equal?(memo);v<<x;17}.equal?(memo);begin;copy.each{raise 'bad'};rescue ArgumentError=>ex;puts ex.message;end
class E;def each;puts 'current each';yield 9,10;end;private :each;def size;puts 'current size';$size;end;private :size;end;$size=Object.new;puts m.size.equal?($size);puts m.each{|x,v|puts x,v.equal?(memo)}.equal?(memo)
class E;def each_with_object(v);puts 'current method',v.equal?(memo=nil);yield 13,v;23;end;private :each_with_object;end;puts m.each{|x,v|puts x,v.length}
""", "806f499a7fadf343a2673850e873f566cef927cda0aacc5fab94e0d138d7ccad", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.each_with_object(17);$size=Object.new;puts m.size.equal?($size)
class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?
class M;include Enumerable;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.each_with_object(17).size
class N;include Enumerable;end;puts N.new.each_with_object(9).size.nil?
class R;include Enumerable;def size;raise 'size failure';end;private :size;end;begin;R.new.each_with_object(9).size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["fixed-keywords", """
def positional(a=:missing,k: :none);puts a.equal?($saved),k;end
class E;include Enumerable;def each(*args,**kw);puts args.length,kw.length;yield 5;end;end;e=E.new
puts e.each_with_object(k:7){|x,m|puts x,m[:k];$saved=m;m[:k]=8;positional(m);19}.equal?($saved)
begin;e.each_with_object(1,k:2);rescue ArgumentError=>ex;puts ex.message;end
begin;e.each_with_object(**{});rescue ArgumentError=>ex;puts ex.message;end
m=e.each_with_object(k:9);m.each{|x,v|$saved=v;v[:k]=v[:k]+1;puts v[:k]};m.each{|x,v|puts v.equal?($saved);v[:k]=v[:k]+1;puts v[:k]};positional($saved)
p=e.each_with_object({k:10});p.each{|x,v|puts v.equal?($saved),v[:k]}
class E;def each_with_object(k:);puts 'replacement',k;positional($saved);yield 11,k;end;private :each_with_object;end
m.each{|x,v|puts x,v};m.each{|x,v|puts x,v};begin;p.each{};rescue ArgumentError=>ex;puts ex.message;end
c=m.each(k:19);puts c.size.nil?;begin;c.each{};rescue ArgumentError=>ex;puts ex.message;end
""", "82c4fda351637c8dcee295a2ed401a180c3cfc1f27e7bc44e68a97838db1772f", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-positional-copy", """
class E;include Enumerable;def each;yield 1;end;end
$payload=[];e=E.new;m=e.each_with_object(k:7,payload:$payload);m.each{|x,v|$saved=v}
class E;def each_with_object(h);puts h.equal?($saved),h[:payload].equal?($payload);h[:k]=81;h[:payload]<<9;puts $saved[:k],$saved[:payload].length;yield 11,h;end;end
m.each{|x,v|puts x,v[:k]};m.each{|x,v|puts x,v[:k]}
class E;def each_with_object(*args);puts args.length,args[0].equal?($saved);args[0][:k]=91;puts $saved[:k];yield 13,args[0];end;end
m.each{|x,v|puts x,v[:k]};m.each{|x,v|puts x,v[:k]}
""", "f9348cb23f906268a981b99f41d369a5653c827458949632494e4d760a760f32", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ensure-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};begin;yield 1;ensure;yield 2;puts 'ensure';end;end;end
memo=[];puts E.new.each_with_object(memo){|x,m|m<<x;x+20}.equal?(memo);puts $late.call(3);puts memo
class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end
puts N.new.each_with_object(31){|x,m|puts m;raise 'first' if x==1;x}
""", "04fde96a1ea1021d72357832038779aa150e79e4107c879174b3a600e844b24c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-splat-empty", """
class E;include Enumerable;def each;puts 'each';yield 1;end;end
e=E.new;h={k:7};r=e.each_with_object(**h){|x,m|puts m.equal?(h),m[:k];m[:k]=8;$memo=m};puts r.equal?($memo),h[:k]
m=e.each_with_object(k:9);m.each{|x,v|$saved=v;v.delete(:k)};begin;m.each{raise 'body'};rescue ArgumentError=>ex;puts ex.message;end
puts e.each_with_object({}){|x,v|puts v.length}.length
""", "0c80c11caffac7dced9d693d0b279f7dda9eed66669736ed087181cd6d8869eb", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["yielded-keywords-and-memo-replay", """
def observe(value = :missing, k: :unset, **kw)
  puts value.class, k
end

class E
  include Enumerable

  def each(*args, **kw)
    puts args.length, kw.length
    $late = -> { yield **{} }
    puts (yield **$input).equal?($callback_result)
    puts (yield 4, **$input).equal?($callback_result)
    puts (yield 6, **{}).equal?($callback_result)
    puts (yield $positional).equal?($callback_result)
    91
  end
  private :each
end

$input = {k: 7, payload: []}
$positional = {}
$callback_result = Object.new
$size = Object.new
e = E.new
traversal = e.each_with_object(seed: 9)
puts 'created'
class E
  def size
    $size
  end
  private :size
end
puts traversal.size.equal?($size)

result = traversal.each do |entry, memo|
  $memo = memo unless $memo
  puts memo.equal?($memo), memo[:seed]
  memo[:seed] = memo[:seed] + 1
  if entry.is_a?(Array)
    puts entry.length, entry[0], entry[1][:payload].equal?($input[:payload])
    observe(entry[1])
  elsif entry.is_a?(Hash)
    puts entry.equal?($positional), entry.equal?($input), entry[:payload].equal?($input[:payload])
    observe(entry)
  else
    puts entry.nil?, entry.class, entry
  end
  $callback_result
end
puts result.equal?($memo), $late.call.equal?($callback_result)

class E
  def each_with_object(seed:)
    yield seed
  end
  private :each_with_object
end
puts traversal.each { |seed| seed + 100 }
""", "3aa335c676fe66908ab786ea87ae925fe8666a7d2ad0e6c6af3dc1426ffd1962", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["empty-input-splat-private-replay", """
class E
  include Enumerable
end

e = E.new
$memo = {seed: 9}
plain = e.each_with_object($memo)
empty = e.each_with_object($memo, **{})
keyword = e.each_with_object(seed: 9)

class E
  def each_with_object(value = :missing, seed: :unset)
    puts value.class, seed
    yield value.equal?($memo)
  end
  private :each_with_object
end

puts plain.each { |same| same }
puts empty.each { |same| same }
puts keyword.each { |same| same }
""", "dbd46037059d08ef438638972b2749b4b8b74f9713b693b1c2f931864a9f4b46", json, optimize, exits];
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
    [Theory][InlineData(false, false)][InlineData(false, true)][InlineData(true, false)][InlineData(true, true)]
    public void FrozenMemoAndPackedEntryPreserveIdentityAndStorage(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
        Run("$memo=[9];class E;include Enumerable;def each;$late=->(){yield 3,4};yield 1,2;77;end;end");
        var memo = Reference(globals["$memo"]!);
        var type = memo.GetType();
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(memo, true);
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => (f, f.GetValue(memo))).ToArray();
        Run("$result=E.new.each_with_object($memo){|x,m|$entry=x;$seen=m;x};$first=$entry;$callback=$late.call");
        Assert.Same(memo, Reference(globals["$result"]!));
        Assert.Same(memo, Reference(globals["$seen"]!));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(memo));
        var entry = Reference(globals["$entry"]!);
        Assert.NotSame(entry, Reference(globals["$first"]!));
        Assert.Same(entry, Reference(globals["$callback"]!));
        Assert.Equal(2, type.GetProperty("Count")!.GetValue(entry));
        Assert.Equal(3, type.GetField("nativeCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(entry));
        Assert.Equal(3, type.GetField("nativeEmbedCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(entry));
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
