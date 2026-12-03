using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashKeyValueEachTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "c6ff91d9ed5fbd562ca37a0728575893ba2690067eedbf2ae855fce7d0c7ba39", json, optimize, exits];
   yield return ["bypass", bypass, "9757a27236a75075494ce9be2f10e3eed2bec02d7d2ce4926c71dfc1840c1fab", json, optimize, exits];
   yield return ["enumerator", enumerator, "fa2a5634ab25d92ae182a99eb5c9cea5618ca82a298bdeef1807bdb12b1a133d", json, optimize, exits];
   yield return ["guards", guards, "d81a0c20b1fd3f38b068b17698ce2f394612a67ba64d0aed362ba98c1c586129", json, optimize, exits];
   yield return ["control", control, "b62d7c02357f37caf584dc193f2aea310f8075d5d47c998d952e70849e6d1fad", json, optimize, exits];
   yield return ["dispatch", dispatch, "fef3320dcdc51f8eb4f7a3bb931417d0dbb91b30fcf8a0ad4edbe7279a28690b", json, optimize, exits];
   yield return ["nonlocal", nonlocal, "7ba0302be489f93d3f3a2e87b12b4273725ea7b242fb977e97daaac091538fec", json, optimize, exits];
   yield return ["large", large, "6a14dd71f4337b100f09b7f6071ce0ed26cd25f5114d49006e5a928b268015f2", json, optimize, exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedMethodsRemainLive(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  void Run(string s){using var p=runtime.PrepareBytecode(s,useJson:json);p.Execute();}
  Run("$h={a:1};$e=$h.each_key;$f=$h.each_value");
  using var prepared=runtime.PrepareBytecode("$h.each_key{|k|puts k};$f.each{|v|puts v};puts $e.size",useJson:json);
  Run("class Hash;def each_key;puts 'late';end;end");prepared.Execute();
  Run("class Hash;private :each_key;end");
  Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
  Run("$e.each{|k|puts k}");
  Assert.Equal("late\n1\n1\nlate\n",output.ToString());
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void EnumeratorEachWithoutArgumentsOrBlockReturnsSameObject(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  RubyObject Run(string source){using var script=runtime.PrepareBytecode(source,useJson:json);return script.Execute();}
  var key=Run("$e={a:1}.each_key");var value=Run("$f={a:1}.each_value");
  Assert.Same(key,Run("$e.each"));
  Assert.Same(value,Run("$f.each"));
  Assert.NotSame(key,value);
 }
 private const string basic="""
k=[1,2];v=[3,4];h={k=>v,:b=>nil,:c=>false};ks=[];vs=[]
r=h.each_key{|x|ks<<x};r[:returned]=7;puts h[:returned];h.delete(:returned)
r=h.each_value{|x|vs<<x};r[:returned]=9;puts h[:returned];h.delete(:returned)
ks[0]<<5;vs[0]<<6;puts k,v,ks[1],ks[2],vs[1],vs[2]
h.each_key{|a,b,c|puts a,b,c};h.each_value{|a,b,c|puts a,b,c}
puts({}.each_key{raise 'unused'}.length);puts({}.each_value{raise 'unused'}.length)
begin;h.each_key(1){raise 'unused'};rescue ArgumentError=>e;puts e.message;end
begin;h.each_value(1,2);rescue ArgumentError=>e;puts e.message;end
""";
 private const string bypass="""
class Hash
 def each;raise 'each';end
 def each_pair;raise 'each_pair';end
 def keys;raise 'keys';end
 def values;raise 'values';end
 def to_a;raise 'to_a';end
 def [](x);raise 'lookup';end
 def default(x=nil);raise 'default';end
 def length;raise 'length';end
 def size;raise 'size';end
end
class String;def hash;raise 'hash';end;def eql?(x);raise 'eql';end;end
h={'a'=>[1,2],'b'=>nil,'c'=>false};h.each_key{|x|puts x};h.each_value{|x,y,z|puts x,y,z};puts h.each_key.size,h.each_value.size
""";
 private const string enumerator="""
h={a:1,b:2};e=h.each_key;f=h.each_value;puts e.class,f.class,e.size,f.size
h[:c]=3;puts e.size,f.size;h.delete(:a);puts e.size,f.size
e.each{|x|puts x};r=f.each{|x|puts x};r[:returned]=7;puts h[:returned]
g=e.each(9);j=f.each(11);puts g.class,g.size,j.class,j.size,e.size
begin;g.each{|x|puts x};rescue ArgumentError=>x;puts x.message;end
begin;j.each{|x|puts x};rescue ArgumentError=>x;puts x.message;end
class << h
 def each_key(x=17);puts 'live-key',x;yield [23,29];31;end
 def each_value(x=19);puts 'live-value',x;yield [37,41];43;end
 def length;raise 'length';end
 def size;raise 'size';end
 private :each_key
 private :each_value
end
puts e.size,f.size;puts e.each{|a,b|puts a,b};puts f.each{|a,b|puts a,b};puts g.each{|a,b|puts a,b};puts j.each{|a,b|puts a,b}
""";
 private const string guards="""
h={a:1,b:2,c:3};h.each_key{|k|puts k;h[:b]=7 if k==:a;h.delete(:c) if k==:a};puts h.values
h={a:1,b:2,c:3};h.each_value{|v|puts v;h[:b]=7 if v==1;h.delete(:c) if v==1};puts h.values
h={a:1,b:2};h.each_value{|v|puts v;h.clear};puts h.length;h[:after]=9;puts h.values
h={a:1};begin;h.each_key{|k|h[:new]=3};rescue RuntimeError=>e;puts e.message;end;h[:after]=5;puts h.keys
h={a:1};begin;h.each_value{|v|h.replace({z:3})};rescue RuntimeError=>e;puts e.message;end;h[:after]=7;puts h.keys
h={a:1};h.each_key{|k|h.replace(h);h[:a]=9};puts h.values
h={a:1,b:2};h.each_key{|k|h.each_value{|v|puts k,v;break};begin;h[:new]=9;rescue RuntimeError=>e;puts e.message;end};h[:after]=11;puts h.length
""";
 private const string control="""
h={a:1,b:2};i=0;h.each_key{|k|i=i+1;next if k==:a;puts k};puts i
h={a:1};i=0;h.each_value{|v|i=i+1;redo if i<2;puts v};puts i
h={a:1};r=h.each_key{|k|begin;break 17;ensure;puts 'break-ensure';end};puts r;h[:after]=3;puts h.length
h={a:1};begin;h.each_value{|v|begin;raise 'failure';ensure;puts 'raise-ensure';end};rescue RuntimeError=>e;puts e.message;end;h[:after]=5;puts h.length
class C
 def run(h);h.each_value{|v|begin;return 19;ensure;puts 'return-ensure';end};end
end
h={a:1};puts C.new.run(h);h[:after]=7;puts h.length
""";
 private const string dispatch="""
module P
 def each_key;puts 'prefix-key';super;end
 def each_value;puts 'prefix-value';super;end
end
class Hash;prepend P;end
h={a:1};h.each_key{|k|puts k};h.each_value{|v|puts v}
class Hash;def each_key;puts 'override-key';23;end;end
puts h.each_key;h.each_value{|v|puts v}
class Hash;private :each_value;def hidden;each_value{|v|puts v};end;end
h.hidden;begin;h.each_value{};rescue NoMethodError;puts 'private';end
""";
 private const string nonlocal="""
def capture;h=Hash.new{|x,k|break 23};h.default_proc;end
p=capture
h={a:1};begin;h.each_key{|k|p.call(nil,nil)};rescue LocalJumpError=>e;puts e.message;end;h[:after]=3;puts h.length
h={a:1};begin;h.each_value{|v|p.call(nil,nil)};rescue LocalJumpError=>e;puts e.message;end;h[:after]=5;puts h.length
h={a:[1],b:[2]};h.each_value{|v|h[:b]=[7] if v[0]==1;puts v};puts h.values
""";
 private const string large="""
h={a:1,b:2,c:3,d:4,e:5,f:6,g:7,h:8,i:9};h.each_key{|k|puts k;h.delete(:i) if k==:a};h.each_value{|v|puts v;h[:h]=17 if v==1};puts h.each_key.size,h.each_value.size
h.clear;puts h.each_key.size,h.each_value.size;h.each_key{raise 'unused'};h.each_value{raise 'unused'};h[:after]=19;puts h.values
""";
}
