using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayMapTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "679f374479b5aa5f7893f06af90c0c36bdf50f20f7081848e2d229661d838c22", json, optimize, exits];
   yield return ["mutations", mutations, "6335bdb981a7d7bf20d536e6efd68552a0bb901a3e49c273468fee66ca2b478e", json, optimize, exits];
   yield return ["control", control, "88a9765736c89ee71d49cb19514e54509fae2770655cd1f562966937e4c907c3", json, optimize, exits];
   yield return ["enumerator", enumerator, "24face6f606417781e235dec241b3279b0dc86375f8db35eb7e0d45a20c7d008", json, optimize, exits];
   yield return ["arguments", arguments, "d57dfe25f0572c48343bde6c7ccc34ca70f118315bfb590d27ddee406fe067e5", json, optimize, exits];
   yield return ["bypass", bypass, "2d8c70ddd32f7b248f7d9987d95538416bc949a031235e3c9122260b3f0a2da9", json, optimize, exits];
   yield return ["dispatch", dispatch, "b2b40e290108112c4d85d1cbfc13e0419a0b08483fb12a1e70c92b77de353c90", json, optimize, exits];
   yield return ["lifetime", lifetime, "516baa2986c01133934579b28e966437b7f30b563960006d2a26cfc52df1a047", json, optimize, exits];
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
 private const string basic="""
a=[1,nil,false,[2,3]];r=a.map{|x|x};puts r.class,r.equal?(a),r.length,r[0],r[1],r[2],r[3].equal?(a[3]);r<<9;puts a.length
puts [].collect{raise 'empty'}.class
puts [1,2].map{|v|v+3};puts [3,4].collect{|v|v+1}
r=[[1,2],[3],[nil,false]].map{|a,b,c|puts a,b,c;[a,b]};puts r
r=[1].map{|v|nil};puts r[0].nil?;r=[1].collect{|v|false};puts r[0]
a=[];a<<a;r=a.map{|v|v};puts r[0].equal?(a)
""";
 private const string mutations="""
a=[1,2];r=a.map{|v|a<<3 if v==1;puts v;v+10};puts r,a
a=[1,2,3,4];r=a.map{|v|a.shift if v==1;v};puts r,a
a=[1,2,3];r=a.collect{|v|a.clear;v};puts r.length,r[0],a.length
a=[1,2];r=a.map{|v|a.replace([7,8,9]) if v==1;v};puts r,a
a=[1,2,3];r=a.map{|v|a[1]=8 if v==1;a[0]=9 if v==1;v};puts r,a
x=[1];a=[x,x];r=a.map{|v|v<<2;v};puts r[0].equal?(x),r[1].equal?(x),x
""";
 private const string control="""
a=[1,2,3];r=a.map{|v|next 19 if v==2;v};puts r
a=[1,2];i=0;r=a.collect{|v|i=i+1;if i==1;a[0]=9;redo;end;puts v;v};puts r,i
r=[1,2].map{|v|begin;break 23;ensure;puts 'ensure-break';end};puts r
class ReturnMap;def run;[1,2].collect{|v|begin;return 29;ensure;puts 'ensure-return';end};end;end;puts ReturnMap.new.run
a=[1,2];begin;a.map{|v|a<<3;raise 'failure'};rescue RuntimeError=>e;puts e.message;end;puts a
""";
 private const string enumerator="""
a=[1,2];e=a.map;f=a.collect;puts e.class,f.class,e.size,f.size,e.each.equal?(e);a<<3;puts e.size,f.size
r=e.each{|v|v+2};puts r;g=e.each(9);k=g.each(10);puts g.class,g.size,k.size,e.size,g.equal?(e)
begin;g.each{|v|v};rescue ArgumentError=>x;puts x.message;end
begin;e.size(1);rescue ArgumentError=>x;puts x.message;end
class << a
 def map(x=17,y=19);puts 'live-map',x,y;yield [31,37];41;end
 def collect;puts 'live-collect';yield 43;47;end
 def size;raise 'size';end
 def length;raise 'length';end
 private :map
 private :collect
end
puts e.size;puts e.each{|a,b|puts a,b};puts f.each{|v|puts v};puts g.each{|v|puts v};puts k.each{|v|puts v};puts g.size
""";
 private const string arguments="""
def arg;puts 'arg';1;end
a=[1];begin;a.map(arg){raise 'block'};rescue ArgumentError=>x;puts x.message;end
begin;a.collect(1,2);rescue ArgumentError=>x;puts x.message;end
begin;a.map(k:1);rescue ArgumentError=>x;puts x.message;end
puts a.map(**{}){|v|v};puts a.collect(**{}).size
""";
 private const string bypass="""
class Array
 def each;raise 'each';end
 def [];raise 'aref';end
 def length;raise 'length';end
 def size;raise 'size';end
 def <<(v);raise 'push';end
end
class << Array;def new;raise 'new';end;end
puts [1,2].map{|v|v+2};puts [3].collect{|v|v+1};puts [1,2].map.size
""";
 private const string dispatch="""
module MapPrefix;def map;puts 'prefix-map';super;end;def collect;puts 'prefix-collect';super;end;end
class Array;prepend MapPrefix;end
puts [1].map{|v|v+1};puts [2].collect{|v|v+1}
a=[1];e=a.map;f=a.collect
class Array;def map;puts 'override-map';yield 7;11;end;private :map;end
puts e.each{|v|puts v};puts f.each{|v|v};begin;a.map{};rescue NoMethodError;puts 'private';end
class << a;def collect;puts 'single-collect';yield 17;19;end;end;puts f.each{|v|puts v}
""";
 private const string lifetime="""
a=[1];e=a.map
class << a;def map;$holder=Hash.new{|h,k|yield k};31;end;end
puts e.each{|v|break v};begin;$holder[:later];rescue LocalJumpError=>x;puts x.class,x.message;end
class ScopeMap;def self_run(e);e.each{|v|return v};end;end
class << a;def map;yield 43;end;end;puts ScopeMap.new.self_run(e)
""";
 [Theory][InlineData(false)][InlineData(true)]
 public void PreparedCallsRemainLive(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  void Run(string source){using var p=runtime.PrepareBytecode(source,useJson:json);p.Execute();}
  Run("$a=[1];$e=$a.map;$f=$a.collect");
  using var prepared=runtime.PrepareBytecode("puts $a.map{|v|v+1};puts $f.each{|v|v+2};puts $e.size",useJson:json);
  prepared.Execute();Run("class Array;def map;puts 'late';yield 7;11;end;end");prepared.Execute();
  Run("class Array;private :map;end");Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
  Run("puts $e.each{|v|puts v}");
  Assert.Equal("2\n3\n1\nlate\n11\n3\n1\nlate\n7\n11\n",output.ToString());
 }
}
