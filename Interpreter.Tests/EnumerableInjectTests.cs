using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableInjectTests
{
    public static IEnumerable<object[]> Cases()
    {
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["basic", """
puts [].inject(:+).nil?,[].reduce(nil,:+).nil?,[].inject(9){raise 'bad'},[3].inject(:+),[1,2,3].reduce(:+),[1,2,3].inject(10,:+)
puts [1,2,3].inject{|m,x|m+x},[1,2].reduce(nil){|m,x|puts m.nil?,x;x},[1,2].inject(false){|m,x|puts m,x;x}
class E;include Enumerable;def each;puts(yield);puts(yield nil);puts(yield 1,2);puts(yield [3,4]);99;end;end
puts E.new.inject{|m,x|puts m.class,x.class;puts m,x;17};puts E.new.reduce(8){|m,x|puts m,x;23}
""", "3ec29cee437437aa83d7c1afc5bdaf0eb1eb78711123b471d7d86478a6140822", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["ownership-arity", """
class E;include Enumerable;def each;puts 'private';yield 5;yield 6;end;private :each;end
class W<E;def inject(a);puts 'wrapper';super;end;end;puts W.new.inject(9){|m,x|m+x}
class M;include Enumerable;def method_missing(n,*args);puts n,args.length;puts(yield 7);puts(yield 8);end;private :method_missing;end;puts M.new.reduce(9){|m,x|m+x}
begin;E.new.inject;rescue ArgumentError=>e;puts e.message;end
begin;E.new.inject(1,2,3){raise 'bad'};rescue ArgumentError=>e;puts e.message;end
begin;[].inject(1);rescue TypeError=>e;puts e.class;end
class A;include Enumerable;def each(x);raise 'body';end;end;begin;A.new.inject(:+);rescue ArgumentError=>e;puts e.message;end
a=[1,2];class <<a;def each;puts 'custom';yield 40;yield 2;end;end;puts a.inject(:+)
""", "044784791af9fcaf24885114b3bc24996040fc69e94993a60d6a3f9ca9b3712f", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["controls", """
class E;include Enumerable;def each;begin;puts(yield 1);puts(yield 2);ensure;puts 'each ensure';end;end;end
puts(E.new.inject(31){|m,x|begin;break 7;ensure;puts 'block ensure';end});def ret;E.new.reduce(31){|m,x|return 11};17;end;puts ret
puts catch(:tag){E.new.inject(31){|m,x|throw :tag,19};23};puts E.new.inject(31){|m,x|next m+x}
count=0;puts E.new.inject(31){|m,x|count=count+1;redo if count==1;m+x};puts count
class R;include Enumerable;def each;begin;yield 3;ensure;return 77;end;end;end;puts R.new.inject(31){|m,x|x}
class N;include Enumerable;def each;begin;yield 1;rescue RuntimeError;puts 'rescued';yield 2;ensure;puts 'ensured';end;end;end
puts N.new.inject(31){|m,x|puts m;raise 'first' if x==1;x}
""", "d16890171cb5d9bec4603a260d59855d111341b231e817265fd9dc200ad44c55", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["retained-reentry", """
class E;include Enumerable;def each;$late=->(x){yield x};puts(yield 1);puts(yield 2);99;end;end
puts E.new.inject(10){|m,x|puts m,x;if x==1;puts $late.call(5);end;m+x};puts $late.call(3);puts $late.call(4)
class Z;include Enumerable;def each;$zero=->(x){yield x};end;end;puts Z.new.inject{|m,x|puts m,x;x+1}.nil?;puts $zero.call(7),$zero.call(8),$zero.call(9)
class R;include Enumerable;def each;$again=->(x){yield x};yield 1;end;end;puts R.new.inject(9){|m,x|puts m;raise 'bad' if x==2;m+x};begin;$again.call(2);rescue RuntimeError=>e;puts e.message;end;puts $again.call(3)
""", "dafb7d4e7aa01cf796e71031e5e8779b5297c02e39e21bcae546e9a9c8bab614", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["operators", """
class E;include Enumerable;def each;yield 2;yield 3;yield 4;end;end;puts E.new.inject('+'),E.new.inject(9,'+')
class Name;def to_str;puts 'to_str';'+';end;private :to_str;end;puts [].inject(Name.new).nil?,E.new.inject(Name.new)
class V;def add(x);puts 'add',x;self;end;end;v=V.new;puts [1,2].inject(v,:add).equal?(v)
class P;def hidden(x);raise 'hidden body';end;private :hidden;def method_missing(n,*args);puts n,args.length,args[0];self;end;private :method_missing;end;p=P.new;puts [1,2].inject(p,:hidden).equal?(p)
class D;def method_missing(n,*args);puts n,args.length,args[0];self;end;private :method_missing;end;d=D.new;puts [1,2].inject(d,('unseen_'+'inject')).equal?(d)
class Bad;def to_str;nil;end;end;begin;[].inject(Bad.new);rescue TypeError=>e;puts e.class;end
class Wrong;def to_str;7;end;end;begin;[].inject(Wrong.new);rescue TypeError=>e;puts e.message;end
""", "f0acc007c293cc8b4e432c9243a231c4f8beda8e4e277b360a3b95df846efef4", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["live-array", """
class V;def add(x);puts x;$a<<3 if x==1;self;end;end;$a=[1,2];v=V.new;puts $a.inject(v,:add).equal?(v),$a.length
class C;def add(x);puts x;$b.clear;self;end;end;$b=[1,2,3];puts $b.reduce(C.new,:add).class
class S;def add(x);puts x;class <<self;def add(x);puts 'new',x;self;end;end;self;end;end;puts [1,2,3].inject(S.new,:add).class
puts [4611686018427387903,1,-1,2].inject(:+),[9223372036854775808,-9223372036854775808,3].inject(:+),[1,2,0.5,4].inject(:+)
class O;def coerce(v);puts 'coerce',v;[1.5,2.5];end;end;puts [1,2,O.new,4].inject(:+)
""", "00a30ae73b1929f13df1a6f5d5cf88eb262801c080ae02b3719a969e5b5391e7", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["integer-guards", """
class Integer;def respond_to?(n);puts 'respond',n;true;end;end;puts [1,2,3].inject(:+).to_s
class Integer;def respond_to?(n);puts 'deny',n;false;end;end;puts [1,2,3].inject(:+).to_s
class Integer;def +(x);puts 'override',x.to_s;self;end;end;puts [1,2,3].inject(:+).to_s
""", "f7dde4e3c570b5222a226b50adc688b20d75b736ae242a9b0502ea7e1a350d9c", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["warning-keywords", """
class <<Warning;def warn(s);puts 'warning hook';end;end
puts [1,2].inject(3,:+){raise 'unused'};puts [].inject(3,:+){raise 'unused'}
puts [1,2].inject(3,:+){raise 'unused'}
class E;include Enumerable;def each(*args,**kw);puts args.length,kw.length;yield 1;end;end
puts E.new.inject(k:7){|m,x|puts m[:k],x;19};begin;E.new.inject(**{});rescue ArgumentError=>e;puts e.message;end
""", "8c26a63629a631a284606cbade3288764c4ab979114bfd237bab3a6c8aa27e79", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["dynamic-name", """
$op='runtime_'+'late_op_815'
class DynamicOp;def +(x);puts 'private-dynamic';72;end;private :+;end
class E;include Enumerable;def each;yield DynamicOp.new;$op.replace('+');yield 1;end;end
puts E.new.inject($op)
class Known;def secret(x);raise 'private body';end;private :secret;end;begin;[1].inject(Known.new,:secret);rescue NoMethodError=>e;puts e.class;end
""", "37f0b9cf58f78444ffe3230073c686cec23ffd6ace46e95bab9fdbf8e85069cc", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["guard-hook-effects", """
$a=[1,2,3]
$change=->(){class Integer;def +(x);puts 'changed-plus';79;end;end}
class Integer
 def respond_to?(name,all=false)
  puts 'respond'
  $a << 4
  $change.call
  true
 end
end
puts $a.inject(:+).to_s
puts((1+2).to_s)
""", "fc3f9ebc52e06f0301664ebee5c45c0ad3549f3fb2a70a6d1e2e218c5db250da", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["warning-order", """
class <<Warning;def warn(s);puts 'warning';end;end
class Bad;def to_str;puts 'convert';7;end;end;begin;[].inject(9,Bad.new){raise 'bad'};rescue TypeError=>e;puts e.message;end
begin;[].inject(9,Bad.new){raise 'bad'};rescue TypeError=>e;puts e.message;end
""", "636537e353e3af22ef28b3d83689e65dcadef03e29fd0d71e824531ea595fb19", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["guard-hook-false", """
$a=[1,2,3]
$change=->(){class Integer;def +(x);puts 'changed-plus';79;end;end}
class Integer
 def respond_to?(name,all=false)
  puts 'respond'
  $a << 4
  $change.call
  false
 end
end
puts $a.inject(:+).to_s
""", "6a66ab41b14ddbf13d9255931c7e4c024d8e282b0b6a4445f7e1439136e705b6", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["big-identity", """
$v=9223372036854775808
puts([$v,0].inject(:+).equal?($v))
puts([0].inject($v,:+).equal?($v))
puts([1,-1].inject($v,:+).equal?($v))
puts([$v,1,-1].inject(:+).equal?($v))
$v=9223372036854775808
puts([$v].inject(0,:+).equal?($v))
puts([0,$v].inject(:+).equal?($v))
puts([$v].inject(-1,:+))
puts([$v,0].inject(:+).equal?($v))
puts([$v,4611686018427387903,1,-4611686018427387904].inject(:+).equal?($v))
""", "75b4e7b9cdf1f0a299285137b6cae5335760e6106af2cc149871b798c3a10041", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["encoding-operators", """
class InjEncoding
 def café(v);puts :utf8_method;self;end
 def method_missing(name,v);puts :missing;self;end
 private :method_missing
end
m=InjEncoding.new
puts [1].inject(m,'café').equal?(m)
puts [1].inject(m,"caf\xE9".force_encoding('ASCII-8BIT')).equal?(m)
puts [1].inject(m,"caf\xC3\xA9".force_encoding('ASCII-8BIT')).equal?(m)
class InjectEncodingRaw
 def café(v); puts 'matched'; self; end
 def method_missing(name,v)
  s=name.to_s
  puts s.encoding.name
  s.bytes { |b| puts b }
  name.inspect.bytes { |b| puts b }
  self
 end
 private :method_missing
end
x=InjectEncodingRaw.new
puts([1].inject(x,"caf\xE9".b).equal?(x))
puts([1].inject(x,"caf\xC3\xA9".b).equal?(x))
""", "e80e64823f7f4e267ddc0b4dffa216bbf374fe76f2a3511d7d96d6ddef6c71d3", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["encoded-mm", """
class InjEncodedMM
 def café(v);puts :utf8;self;end
 def method_missing(name,v)
  puts :missing
  s=name.to_s;puts s.encoding.name;puts s.bytesize;puts s.getbyte(3);puts s.getbyte(4)==nil
  puts name.equal?($encoded_saved) if $encoded_saved!=nil
  $encoded_saved=name
  self
 end
 private :method_missing
end
m=InjEncodedMM.new
$encoded_saved=nil
op="caf\xE9".force_encoding('ASCII-8BIT')
puts [1,2].inject(m,op).equal?(m)
puts [1].inject(m,$encoded_saved).equal?(m)
s=$encoded_saved.to_s;s.replace('changed');puts $encoded_saved.to_s.getbyte(3)
$encoded_saved=nil
op="caf\xC3\xA9".force_encoding('ASCII-8BIT')
puts [1,2].inject(m,op).equal?(m)
puts [1].inject(m,$encoded_saved).equal?(m)
class InjEncodedInspect
 def method_missing(name,v);puts name.inspect;puts name.inspect.encoding.name;puts name.to_s.equal?(name.to_s);self;end
 private :method_missing
end
puts [1].inject(InjEncodedInspect.new,"caf\xE9".force_encoding('ASCII-8BIT'))==nil
puts [1].inject(InjEncodedInspect.new,"caf\xC3\xA9".force_encoding('ASCII-8BIT'))==nil
""", "44d53c8caab4a1865fda6055e43645eee559d4638948e13877a91b9ae9c714ec", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["encoded-cross-api", """
class InjectEncodingCross
 def café(v); self; end
 def method_missing(name,v); $seen=name; self; end
 private :method_missing
end
x=InjectEncodingCross.new
[1].inject(x,"caf\xE9".b)
$a=$seen
[1].inject(x,"caf\xC3\xA9".b)
$b=$seen
puts($a <=> :café)
puts($b <=> :café)
puts($a <=> $b)
puts(x.respond_to?($a))
puts(x.respond_to?($b))
class R;def respond_to_missing?(name,all);puts name.equal?($a),all;:answer;end;private :respond_to_missing?;end
puts R.new.respond_to?($a,7)
""", "69f55cd74e1b6acc0eec063e9197fc663ed470357df5f0d8ef44585a7c2507df", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["encoded-private", """
class InjectEncodingPrivate
 def café(v); puts 'public-café'; self; end
 def method_missing(name,v); $seen=name; self; end
 private :method_missing
end
x=InjectEncodingPrivate.new
[1].inject(x,"caf\xE9".b)
begin
 class InjectEncodingPrivate
  private $seen
 end
rescue NameError
 puts 'unknown-binary'
end
x.café(1)
""", "dfd840ecdb72d8ccee43cc2275c4241cafcf9febe99e811a490b0f314726ef18", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["private-plus", """
class Integer;private :+;def respond_to_missing?(name,all);puts 'unexpected rtm';true;end;def method_missing(name,x);puts 'missing',name;9;end;private :respond_to_missing?;private :method_missing;end
puts([1,2,3].inject(:+)==9)
""", "d0e0f5235248b0fe8b59be65bc94d869f8712f822e15edcbcc820050c2221f66", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["encoded-effects", """
class Effects
 def café(v);puts 'still public';self;end
 def method_missing(n,v);$op=n;self;end
 private :method_missing
end
x=Effects.new;[1].inject(x,"caf\xE9".b)
begin;class Effects;private $op;end;rescue NameError;puts 'private unknown';end
begin;module EffectsModule;module_function $op;end;rescue NameError;puts 'module unknown';end
x.café(1)
h={$op=>9};def k(café:7);puts 'bad keyword';end
begin;k(**h);rescue ArgumentError;puts 'keyword unknown';end
puts [$op].join.encoding.name;[$op].join.bytes{|b|puts b}
puts h[$op],($op==:café)
""", "c24634d5d47e490d25fdf9f861bba5e2c6b522b7cd81886cb00bd8dde5defa1b", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["warning-silent", """
class <<Warning;def warn(s);puts 'warning';end;end
class Bad;def to_str;puts 'convert';7;end;end;begin;[].inject(9,Bad.new){raise 'bad'};rescue TypeError=>e;puts e.message;end
begin;[].inject(9,Bad.new){raise 'bad'};rescue TypeError=>e;puts e.message;end
""", "6a55ce5a12ca50b3648128f1fc847a57d62243123334a4ca2de083bb9f352b5a", json, optimize, exits];
        foreach (var json in new[] { false, true })
            foreach (var optimize in new[] { false, true })
                foreach (var exits in new[] { false, true })
                    yield return ["yielded-keyword-arguments", """
def inject_binding(value=:none,k: :none); puts value.class,k; end
class Object
  def inject_operand(entry=:absent)
    puts self.class
    inject_binding(entry)
    self
  end
end
class InjectYield
  include Enumerable
  def each
    $inject_later=->(entry){yield entry, **{}}
    puts((yield **{}).nil?)
    puts((yield **$inject_keywords).nil?)
    puts((yield :prefix, **$inject_keywords).nil?)
    puts((yield $inject_empty).nil?)
  end
  private :each
end
$inject_keywords={k:7}
$inject_empty={}
result=InjectYield.new.inject do |memo,entry|
  puts memo.class
  if entry.class == Hash
    inject_binding(entry)
    puts entry.equal?($inject_keywords),entry.equal?($inject_empty)
    puts $inject_later.call(:nested).nil? if entry[:k] == 7
  elsif entry.class == Array
    puts entry.length
    inject_binding(entry[1])
  else
    puts entry
  end
  entry
end
puts result.equal?($inject_empty),$inject_later.call(:late).nil?
puts InjectYield.new.reduce(:inject_operand).nil?
puts InjectYield.new.inject(:seed,:inject_operand)
puts [1,2,3].reduce(:+)
""", "d6bb1a05f0e3694ed4145e08f2a53915b021e16a0155c6bd5b1410e9f28e5955", json, optimize, exits];
    }
    [Theory][MemberData(nameof(Cases))]
    public void MatchesPinnedNative(string name, string source, string expected, bool json, bool optimize, bool exits)
    {
        Assert.NotEmpty(name);
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null,
            new RubyInterpreterOptions { OptimizeRootLambdaExits = exits });
        if (name.StartsWith("warning-", StringComparison.Ordinal) && name != "warning-silent")
        {
            var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
            var valueType = globals.GetType().GetGenericArguments()[1];
            var truth = typeof(RubyInterpreter).GetField("rubyTrue", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime);
            globals["$VERBOSE"] = valueType.GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [truth]);
        }
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal(expected, Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    [Theory][InlineData(false, false)][InlineData(false, true)][InlineData(true, false)][InlineData(true, true)]
    public void MemoAndPackedEntryPreserveIdentityAndCallbackReturnsNil(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
        Run("$memo=[9];$nil=nil;class E;include Enumerable;def each;$late=->(){yield 3,4};yield 1,2;77;end;end");
        var memo = Reference(globals["$memo"]!);
        var type = memo.GetType();
        type.GetProperty("IsFrozen", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(memo, true);
        var fields = type.GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Select(f => (f, f.GetValue(memo))).ToArray();
        Run("$result=E.new.inject($memo){|m,x|$entry=x;$seen=m;m};$first=$entry;$callback=$late.call");
        Assert.Same(memo, Reference(globals["$result"]!));
        Assert.Same(memo, Reference(globals["$seen"]!));
        Assert.Same(Reference(globals["$nil"]!), Reference(globals["$callback"]!));
        foreach (var (field, old) in fields) Assert.Equal(old, field.GetValue(memo));
        var entry = Reference(globals["$entry"]!);
        Assert.NotSame(entry, Reference(globals["$first"]!));
        Assert.Equal(2, type.GetProperty("Count")!.GetValue(entry));
        Assert.Equal(3, type.GetField("nativeCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(entry));
        Assert.Equal(3, type.GetField("nativeEmbedCapacity", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(entry));
    }

    [Theory][InlineData(false, false)][InlineData(false, true)][InlineData(true, false)][InlineData(true, true)]
    public void EncodedDiagnosticsNeverExposePrivateLookupKey(bool json, bool optimize)
    {
        using var output = new StringWriter();
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var code = runtime.PrepareBytecode("""
class E;def method_missing(n,v);$op=n;self;end;end
[1].inject(E.new,"caf\xE9".b)
begin;class E;private $op;end;rescue NameError=>e;$private=e;puts e.message;end
begin;module M;module_function $op;end;rescue NameError=>e;puts e.message;end
begin;[1].inject(Object.new,"caf\xE9".b);rescue NoMethodError=>e;puts e.message;end
h={$op=>9};def k(café:7);end;begin;k(**h);rescue ArgumentError=>e;puts e.message;end
begin;1+$op;rescue TypeError=>e;puts e.message;end
begin;throw $op;rescue UncaughtThrowError=>e;puts e.message;end
""", useJson: json);
        code.Execute();
        Assert.DoesNotContain("inject:", output.ToString());
        Assert.DoesNotContain("\uD800", output.ToString());
        Assert.All(output.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries),
            line => Assert.Contains("caf\\xE9", line));
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        var error = globals["$private"]!.GetType().GetProperty("Reference")!.GetValue(globals["$private"]!);
        Assert.Equal("caf\\xE9", ((RubyNameError)error!).Name);
    }

    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
