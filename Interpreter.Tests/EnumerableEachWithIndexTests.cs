using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableEachWithIndexTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
class E;include Enumerable;def each(*args);puts args.length,args;puts(yield);puts(yield nil);puts(yield 1,2);puts(yield [3,4]);91;end;end
e=E.new;puts e.each_with_index(7,8){|x,i|puts x.class,x,i;i+10}.equal?(e)
puts [5,6].each_with_index{|x,i|puts x,i}.class;puts({1=>2}.each_with_index{|x,i|puts x,i}.class)
class Z;include Enumerable;def each;false;end;end;z=Z.new;puts z.each_with_index{raise 'bad'}.equal?(z)
""", "6ab62f57cf15511e8f2cc73e05503c6bb4e131ed3425fae4429340f3865ffe10", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership", """
class E;include Enumerable;def each(a);puts 'private',a;yield 5;end;private :each;end
class W<E;def each_with_index(a);puts 'wrapper';super;end;end;w=W.new;puts w.each_with_index(9){|x,i|puts x,i;17}.equal?(w)
class M;include Enumerable;def method_missing(n,*args);puts n,args.length,args;puts(yield 7);end;private :method_missing;end;m=M.new;puts m.each_with_index(11,12){|x,i|puts x,i;23}.equal?(m)
begin;E.new.each_with_index{1};rescue ArgumentError=>e;puts e.message;end
a=[1,2];class <<a;def each;yield 99;end;end;puts a.each_with_index{|x,i|puts x,i}.equal?(a)
""", "3b04dc99beb46709a9e4afc6d0b2e3ec4f0b3267cfc743ca6529ad00267ce07b", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;puts(yield 1);puts(yield 2);ensure;puts 'each ensure';end;end;end
puts(E.new.each_with_index{|x,i|begin;break 7;ensure;puts 'block ensure';end});def ret;E.new.each_with_index{|x,i|return 11};17;end;puts ret
puts catch(:tag){E.new.each_with_index{|x,i|throw :tag,19};23};puts E.new.each_with_index{|x,i|next x+i+10}.class
count=0;E.new.each_with_index{|x,i|puts i;count=count+1;redo if count==1;count};puts count
begin;E.new.each_with_index{|x,i|raise 'block'};rescue RuntimeError=>e;puts e.message;end
class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;r=R.new;puts r.each_with_index{|x,i|x}.equal?(r)
""", "b379e430fb2b8c1fa6c39ec5ec381786c53459fcb88cf42925ccb17138ce47e6", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained-reentry", """
class E;include Enumerable;def each;$late=->(x){yield x};puts(yield 1);99;end;end;e=E.new
r=e.each_with_index{|x,i|puts x,i;if x==1;puts $late.call(2);end;i+10};puts r.equal?(e);puts $late.call(3);puts $late.call(4)
class Z;include Enumerable;def each;$zero=->(){yield};end;end;z=Z.new;puts z.each_with_index{|x,i|puts x.nil?,i;i+30}.equal?(z);puts $zero.call,$zero.call
class B;include Enumerable;def each;$break=->(){yield 8};end;end;B.new.each_with_index{|x,i|break 17};begin;$break.call;rescue LocalJumpError=>e;puts e.message;end
""", "07c1576631bed99b10da7f8325f359aeec4b0e0a8b340411526d76e4f757d74c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["indexed-keyword-yield", """
def indexed_argument_shape(value = nil, k: nil)
  puts value.class, k.nil?
end

class IndexedKeywordYield
  include Enumerable

  def initialize
    @payload = Object.new
    @keywords = {k: @payload}
    @positional = {}
  end

  def payload; @payload; end
  def keywords; @keywords; end
  def positional; @positional; end

  def each(*args, **keys)
    puts :each, args.length, keys.empty?
    puts args[0][:input] if args.length == 1
    $indexed_late = -> { yield **{} }
    puts(yield **@keywords)
    puts(yield :prefix, **@keywords)
    puts(yield :prefix, **{})
    puts(yield @positional)
    :each_return
  end
  private :each
end

source = IndexedKeywordYield.new
result = source.each_with_index(input: 11) do |entry, index|
  puts entry.class, index
  case index
  when 0
    indexed_argument_shape(entry)
    puts entry.equal?(source.keywords), entry[:k].equal?(source.payload)
  when 1
    puts entry.length, entry[0], entry[1][:k].equal?(source.payload)
    indexed_argument_shape(entry[1])
  when 2
    puts entry == :prefix
  when 3
    puts entry.equal?(source.positional)
  else
    puts entry.nil?
  end
  index + 20
end
puts result.equal?(source)
puts $indexed_late.call, $indexed_late.call
""", "500cbc1282960b5f1ddc0c46e21356645e710874f029cc220f001f74598b2134", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["enumerators", """
class E;include Enumerable;def each(*args);puts 'each',args;yield 5;end;def size;puts 'size';$size;end;private :each;private :size;end;e=E.new;$size=false;m=e.each_with_index(7,8);puts 'created',m.class,m.each.equal?(m),m.size==false
copy=m.each(9);puts copy.size.nil?;puts m.each{|x,i|puts x,i;17}.equal?(e);puts copy.each{|x,i|puts x,i;19}.equal?(e)
class E;def each(*args);puts 'current each',args;yield 9,10;end;private :each;def size;puts 'current size';$size;end;private :size;end;$size=Object.new;puts m.size.equal?($size);puts m.each{|x,i|puts x,i}.equal?(e)
class E;def each_with_index(*args);puts 'current method',args;yield 13,14;23;end;private :each_with_index;end;puts m.each{|x,i|puts x,i}
""", "e6dde0e326895b40973250b8919be3f2b339f9a665883ea9c674e0f6a5547c3e", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["size-hooks", """
class E;include Enumerable;def each;raise 'eager';end;def size;puts 'private size';$size;end;private :size;end;e=E.new;m=e.each_with_index(1,2);$size=Object.new;puts m.size.equal?($size)
class E;def respond_to?(n,p);puts n,p;false;end;end;puts m.size.nil?
class M;include Enumerable;def respond_to_missing?(n,p);puts n,p;true;end;private :respond_to_missing?;def method_missing(n,*args);puts n,args.length;42;end;private :method_missing;end;puts M.new.each_with_index(17).size
class N;include Enumerable;end;puts N.new.each_with_index(9).size.nil?
class R;include Enumerable;def size;raise 'size failure';end;private :size;end;begin;R.new.each_with_index(9).size;rescue RuntimeError=>e;puts e.message;end
""", "d62f4d38338ccc6bf562bdff36b94533790ffb3c084597e91356fd6b32714192", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keywords", """
class E;include Enumerable;def each(*args,**kw);puts args.length,args,kw.length;yield 5;end;end;e=E.new
e.each_with_index(k:7){|x,i|puts x,i};e.each_with_index({k:8}){|x,i|puts x,i}
m=e.each_with_index(k:9);m.each{|x,i|puts x,i};m.each{|x,i|puts x,i}
p=e.each_with_index({k:10});p.each{|x,i|puts x,i}
class E;def each_with_index(*args,**kw);puts 'replacement',args.length,args,kw.length,kw[:k];yield 11,12;end;private :each_with_index;end
m.each{|x,i|puts x,i};m.each{|x,i|puts x,i};p.each{|x,i|puts x,i}
c=m.each(17);c.each{|x,i|puts x,i};c.each{|x,i|puts x,i};d=m.each(k:19);d.each{|x,i|puts x,i};d.each{|x,i|puts x,i}
""", "69f1b5d3f957b6cb6af0f0a7e3c13be95ef3f4f83f8852474e222a928125726e", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ensure-retained", """
class E;include Enumerable;def each;$late=->(x){yield x};begin;yield 1;ensure;yield 2;puts 'ensure';end;end;end
e=E.new;puts e.each_with_index{|x,i|puts x,i;i+20}.equal?(e);puts $late.call(3)
class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end
n=N.new;puts n.each_with_index{|x,i|puts i;raise 'first' if x==1;i}.equal?(n)
""", "f4e74c1a89b6d68b27818093fdf378fd8629171bae2c5a741fe538ee2f763566", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-identity", """
class E
 include Enumerable
 def each(x)
  puts($seen.equal?(x))
  $seen=x
  x[:k]=x[:k]+1
  puts x[:k]
  yield 7
 end
end
e=E.new;m=e.each_with_index(k:1);m.each{|x,i|};m.each{|x,i|}
class E;def each_with_index(k:);puts k;yield;end;end
m.each{};m.each{}
""", "3c4b52570e3d0dff2492cfbec82ef8f0fe4c28846e4da73f69194fbd1bf6890a", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-alias", """
def positional(a=:empty,k: :none);puts a.class,k;end
class E;include Enumerable;def each(x);$saved=x;yield 1;end;end
e=E.new;m=e.each_with_index(k:7);m.each{|x,i|};positional($saved);m.each{|x,i|};positional($saved)
class E;def each_with_index(k:);puts k;yield;end;end;m.each{};m.each{}
""", "eab7d3b09ec97727486f8ab9dd288324dbeda3a818e837508d898895a3dfb45b", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-alias-body", """
class KeywordBody
 include Enumerable
 def each(h);$saved=h;yield 1;end
 def positional(a=:missing,k: :none);puts a.equal?($saved);puts k;end
end
s=KeywordBody.new
e=s.each_with_index(k:7)
e.each{}
class KeywordBody
 def each_with_index(k:)
  puts k
  positional($saved)
 end
end
e.each{}
s.positional($saved)
""", "dd5259027bf6b036afb28d12706b50b6585dfcc8dff491edfa45e0165cc74cb3", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-reentry-errors", """
def positional(a=:empty,k: :none);puts a.equal?($saved),k;31;end
class E;include Enumerable;def each(x);$saved=x;yield 1;end;end
$m=E.new.each_with_index(k:7);$m.each{|x,i|};$level=0;$fail=false
class E
 def each_with_index(k:,fallback: positional($saved))
  puts k,fallback
  positional($saved)
  if $level==0
   $level=1
   $saved[:k]=k+1
   $m.each{|x,i|puts 'nested',x,i}
   $level=0
   positional($saved)
  end
  raise 'replacement' if $fail
  yield k,$level
 end
 private :each_with_index
end
$m.each{|x,i|puts 'outer',x,i};positional($saved)
$fail=true;begin;$m.each{|x,i|};rescue RuntimeError=>e;puts e.message;end;positional($saved)
$fail=false;$m.each{|x,i|puts 'after error',x,i};positional($saved)
class E;def each_with_index(x);puts x.equal?($saved);positional($saved);yield 17,18;end;private :each_with_index;end
$m.each{|x,i|puts 'positional replacement',x,i};positional($saved)
""", "296158c59c66868f482552f49236311a9c5c4c1d56c004a3c2c22cff535f55be", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-missing-each", """
def positional(a=:empty,k: :none);puts a.equal?($saved),k;end
class M
 include Enumerable
 def method_missing(n,*args,**kw)
  puts n,args.length,kw.length
  $saved=args[0]
  positional($saved)
  yield 5
 end
 private :method_missing
end
m=M.new;e=m.each_with_index(k:7);e.each{|x,i|puts x,i};e.each{|x,i|puts x,i};positional($saved)
class M;def each_with_index(k:);puts k;positional($saved);yield 11,12;end;private :each_with_index;end
e.each{|x,i|puts x,i};e.each{|x,i|puts x,i};positional($saved)
""", "78668d410965ab3cc259e601ee578e54b5331679172c82328c3012f4a4f852d2", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-positional-copy", """
class E;include Enumerable;def each(h);$saved=h;yield 1;end;end
$payload=[];e=E.new;m=e.each_with_index(k:7,payload:$payload);m.each{|x,i|}
class E;def each_with_index(h);puts h.equal?($saved),h[:payload].equal?($payload);h[:k]=81;h[:payload]<<9;puts $saved[:k],$saved[:payload].length;yield 11,12;end;end
m.each{|x,i|puts x,i};m.each{|x,i|puts x,i}
class E;def each_with_index(*args);puts args.length,args[0].equal?($saved);args[0][:k]=91;puts $saved[:k];yield 13,14;end;end
m.each{|x,i|puts x,i};m.each{|x,i|puts x,i}
class Empty;include Enumerable;def each;raise 'must defer';end;end;z=Empty.new.each_with_index(**{})
class Empty;def each_with_index;puts 'empty keywords';yield 15,16;end;end;z.each{|x,i|puts x,i}
""", "9ca1e80591b8b2c83f55da82574c1af594893852ad4bff0f881ef75c73d90f7c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["keyword-copy-metadata", """
class Hash
 def tag;@tag;end
 def tag=(value);@tag=value;end
end
class KeywordCopyMetadata
 include Enumerable
 def each(h)
  $saved=h
  h.tag=9;h.default=44;h.compare_by_identity
  h[:payload]=$payload
  yield 1
 end
end
$payload=[1,2];s=KeywordCopyMetadata.new;e=s.each_with_index(k:7);e.each{}
class << $saved
 def marker;88;end
end
class KeywordCopyMetadata
 def each_with_index(h)
  puts !h.equal?($saved)
  puts h.tag;puts h.default;puts h.compare_by_identity?
  puts h[:payload].equal?($payload)
  puts h.respond_to?(:marker)
  h[:k]=88;h.tag=55;h[:payload] << 3
  puts $saved[:k];puts $saved.tag;puts $payload==[1,2,3]
  :copied
 end
end
puts e.each{}
""", "434bb637a89a3b39c57d56a6aabc596478489596c203c590cb8dc47cef425d58", json, optimize, exits];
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
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
