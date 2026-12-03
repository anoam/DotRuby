using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashEachTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "62f4682ee5ed509e6f6d651a6d0f52d080f708a9beadbe380406e09e0a5938a7", json, optimize, exits];
   yield return ["bypass", bypass, "4ea4cb39b84e07568cb2fde5e62351a5990290044ec0a68426f6d1800912f102", json, optimize, exits];
   yield return ["control", control, "599645d0f6555cf7310bc6c4d70af0eba23780a95eb15464b432ba09c1b6cc9a", json, optimize, exits];
   yield return ["dispatch", dispatch, "d44148cf96af5212515a8ff2f8934103e40bf15b157c47e8d54bb1654d220679", json, optimize, exits];
   yield return ["enumerator", enumerator, "ad0fc4d163de75cbb3bc1939383a5239c69116c511e612f99f87d7a209b7d8f8", json, optimize, exits];
   yield return ["guards", guards, "36d34793604d6f85633c70311113ca007a92a72702ae2b84e97dcfbfa48bc4b4", json, optimize, exits];
   yield return ["next_redo_snapshot", next_redo_snapshot, "a0f2e1cc4199b5a090df803010d07261a8c6da50af46a6b71a3a661f948d79dc", json, optimize, exits];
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
  Run("$h={a:1};$e=$h.each;$f=$h.each_pair");
  using var prepared=runtime.PrepareBytecode("$h.each{|p|puts p};$f.each{|p|puts p};puts $e.size",useJson:json);
  Run("class Hash;def each;puts 'late';end;end");prepared.Execute();
  Run("class Hash;private :each;end");
  Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
  Run("$e.each{|p|puts p}");
  Assert.Equal("late\na\n1\n1\nlate\n",output.ToString());
 }
 private const string basic="""
h={a:[1],b:nil,c:false};pairs=[];r=h.each{|p|pairs<<p};puts r==h,pairs.length,pairs[0].class,pairs[0].length
pairs[0][0]=:x;pairs[0][1]<<7;puts h.keys,h[:a];other=[];h.each_pair{|p|other<<p};other[0][0]=:z;puts pairs[0][0],h.keys
h.each{|k,v|puts k,v};h.each_pair{|k,v,x|puts k,v,x};for p in h;puts p;end
r={}.each{raise 'unused'};puts r.length
for name in [:each,:each_pair]
 begin;if name==:each;h.each(1){raise 'unused'};else;h.each_pair(1,2);end;rescue ArgumentError=>e;puts e.message;end
end
""";
 private const string bypass="""
class Hash
 def keys;raise 'keys';end
 def values;raise 'values';end
 def to_a;raise 'to_a';end
 def default(x=nil);raise 'default';end
 def length;raise 'length';end
 def size;raise 'size';end
end
class String;def hash;raise 'hash';end;def eql?(x);raise 'eql';end;end
h={'a'=>nil,'b'=>false};h.each{|p|puts p};puts h.each_pair.size
""";
 private const string control="""
h={a:1,b:2};i=0;h.each{|k,v|i=i+1;next if k==:a;puts v};puts i
h={a:1};i=0;h.each_pair{|p|i=i+1;redo if i<2;puts p};puts i
h={a:1,b:2};r=h.each{|p|begin;break 17;ensure;puts 'break-ensure';end};puts r;h[:after]=3;puts h.length
h={a:1};begin;h.each{|p|begin;raise 'failure';ensure;puts 'raise-ensure';end};rescue RuntimeError=>e;puts e.message;end;h[:after]=5;puts h.length
class C;def run(h);h.each_pair{|p|begin;return 19;ensure;puts 'return-ensure';end};end;end
h={a:1};puts C.new.run(h);h[:after]=7;puts h.length
""";
 private const string dispatch="""
module P
 def each;puts 'prefix';super;end
 def each_pair;puts 'pair-prefix';super;end
end
class Hash;prepend P;end
h={a:1};h.each{|p|puts p};h.each_pair{|p|puts p}
class Hash;def each;puts 'override';23;end;end
puts h.each;h.each_pair{|p|puts p}
class Hash;private :each_pair;def hidden;each_pair{|p|puts p};end;end
h.hidden;begin;h.each_pair{};rescue NoMethodError;puts 'private';end
""";
 private const string enumerator="""
h={a:1,b:2};e=h.each;f=h.each_pair;puts e.class,f.class,e.size;h[:c]=3;puts e.size;puts e.each==e;e.each{|p|puts p};r=f.each{|k,v|puts k,v};r[:proof]=7;puts h[:proof]
g=e.each(9);puts g.class,g.size,e.size;begin;g.each{|p|puts p};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << h
 def each(x=17);puts 'live-each',x;yield :replacement,23;29;end
 def each_pair;puts 'live-pair';yield [:pair,31];37;end
 def length;raise 'length';end
 def size;raise 'size';end
 private :each
 private :each_pair
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|p|puts p};puts g.each{|a,b|puts a,b};puts g.size
""";
 private const string guards="""
h={a:1,b:2,c:3};h.each{|k,v|puts k,v;h[:b]=7 if k==:a;h.delete(:c) if k==:a};puts h.keys,h.values
h={a:1,b:2};h.each_pair{|p|puts p;h.clear};puts h.length;h[:after]=9;puts h.values
h={a:1};begin;h.each{|p|h[:new]=3};rescue RuntimeError=>e;puts e.message;end;h[:after]=5;puts h.keys
h={a:1};begin;h.each{|p|h.replace({z:3})};rescue RuntimeError=>e;puts e.message;end;h[:after]=7;puts h.keys
h={a:1};h.each{|p|h.replace(h);h[:a]=9};puts h.values
h={a:1,b:2};h.each{|k,v|h.each_pair{|p|puts k,p;break};begin;h[:new]=9;rescue RuntimeError=>e;puts e.message;end};h[:after]=11;puts h.length
""";
 private const string next_redo_snapshot="""
h={a:1,b:2};saved=[];i=0;h.each{|p|i=i+1;saved<<p;next if i==1};saved[0][0]=:changed;puts saved[1][0],h.keys
h={a:1};i=0;h.each{|p|i=i+1;p[1]=9 if i==1;redo if i==1;puts p};puts h.values
""";
}
