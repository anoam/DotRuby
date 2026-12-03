using System.Security.Cryptography;
using System.Collections;
using System.Reflection;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashValuesAtTests
{
 public static IEnumerable<object[]> Cases(){foreach(var json in new[]{false,true})foreach(var opt in new[]{false,true}){
yield return ["basic", basic, "fb1f23a3841c3fd0fd115f2647b7941790f471eb05b301f4d1c7ca8b1c182149",json,opt];
yield return ["callbacks", callbacks, "c53dcb978a1439935c51edddf742547d589135d6811511233dcd4346c0ce94c9",json,opt];
yield return ["bypass", bypass, "bab72708dd4dd644b4a013b58996695252288b8a83acf937598dc51e52ae49ae",json,opt];
yield return ["dispatch", dispatch, "2a09e3b4af4586db3d5df6d021c04cd3432702919632d463caf009feb9c2ec3b",json,opt];
yield return ["internal", internalReads, "a1c06a42ae24b05a5afe5aec3ec2a356f49dbb916b932afe3d5045497f7f2e16",json,opt];
}}
 [Theory][MemberData(nameof(Cases))]
 public void MatchesNative(string name,string source,string expected,bool json,bool opt){using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,opt?new IdentityOptimizer():null);Run(runtime,source,json);Assert.Equal(expected,Digest(output.ToString()));}
private const string basic = """
h={a:nil,b:false,c:7};puts h.values_at(:c,:a,:missing,:b,:c),h.values_at.length
v=[];h={a:v,b:v};r=h.values_at(:b,:a);r[0]<<9;puts v,r.length; r<<11;puts h.length,r.length
h={};h[:self]=h;r=h.values_at(:self);puts r[0]==h,r.class
puts({}.default,{}.default(:x));begin;{}.default(1,2);rescue ArgumentError=>e;puts e.message;end
puts({a:1}.values_at(a:1));puts({}.values_at(**{}).length)
""";
private const string callbacks = """
h={a:nil,b:false,c:7}
class << h
 def [](key);raise 'overridden []';end
 def default(key)
  puts 'default',key
  if key==:first;self[:later]=23;self[:c]=29;return self[:nested] if false;end
  if key==:clear;clear;self[:added]=31;end
  if key==:boom;self[:effect]=41;raise 'raised';end
  17
 end
 private :default
end
puts h.values_at(:a,:b,:first,:later,:c,:clear,:added,:c)
begin;h.values_at(:first,:boom,:never);rescue RuntimeError=>e;puts e.message;end
puts h.values,h.keys
h={}
class << h
 def default(key);if key==:outer;self[:inner]=13;values_at(:inner)[0];else;19;end;end
end
puts h[:outer],h.values_at(:outer,:inner)
""";
private const string bypass = """
h={a:nil,b:false};class << h
 def default(key);raise 'default';end
 def [](key);raise 'get';end
 def to_a;raise 'to_a';end
 def values;raise 'values';end
end
puts h.values_at(:a,:b){raise 'block'}
x=Object.new;class << x;def to_int;raise 'int';end;def to_ary;raise 'ary';end;end
range=1..2;h={x=>7,range=>9};puts h.values_at(x,range)
h={};class << h;def default(key);puts key.class;key;end;end
puts(h.values_at(1..2,x)[1]==x)
""";
private const string dispatch = """
module ValuesPrefix
 def values_at(*keys);puts 'prefix';super;end
 def default(key=nil);puts 'default prefix';super;end
end
class Hash;prepend ValuesPrefix;end
h={a:7};puts h.values_at(:a,:z),h[:z],h.default,h.default(:a)
class Hash;private :values_at;def hidden_values;values_at(:x);end;end
puts h.hidden_values;begin;h.values_at;rescue NoMethodError;puts 'private';end
class << h;def values_at(*keys);23;end;end;puts h.values_at
""";
private const string internalReads = """
h={a:nil,b:false};class << h;def default(key);raise 'default';end;end
puts h.key?(:missing),h.fetch(:missing,19),h.delete(:missing),h.values_at(:a,:b)
def kw(a:23,**rest);puts a,rest.keys;end
kw(**h);puts((h in {missing:}), (h in {a:nil,b:false}))
h.clear;puts h.shift;kw(**h)
""";
[Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
public void PreparedDefaultsAreLive(bool json,bool opt){using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,opt?new IdentityOptimizer():null);Run(runtime,"$h={a:1}",json);using var p=runtime.PrepareBytecode("puts $h.values_at(:a,:z),$h[:z]",useJson:json);p.Execute();Run(runtime,"class Hash;def default(key);17;end;private :default;end",json);p.Execute();Run(runtime,"class Hash;def default(key);23;end;end",json);p.Execute();Run(runtime,"class Hash;def values_at(*keys);29;end;end",json);p.Execute();Assert.Equal("233bd39b1704c9ef57ad31832343dcaa6a68b2c3da17af7f87808a854cc4ce47",Digest(output.ToString()));}
[Theory][InlineData(false)][InlineData(true)]
public void OriginalKeysCachePhasesAndShallowCycles(bool json)
{
 using var output=new StringWriter{NewLine="\n"};var r=new RubyInterpreter(output);
 Run(r,"$seed='abc';$h={a:1};class << $h;def default(key);$seen=key;if key==:clear;clear;end;key;end;private :default;end",json);
 var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(r)!;
 object Ref(object v)=>v.GetType().GetProperty("Reference")!.GetValue(v)!;
 var seed=Ref(globals["$seed"]!);var tag=seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
 var ctor=seed.GetType().GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(RubyClass),tag.GetType(),typeof(byte[])],null)!;
 var q=ctor.Invoke([((RubyObject)seed).Class,tag,new byte[]{195,169}]);
 var range=seed.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
 object Wrap(object v)=>typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!.GetMethod("op_Implicit",BindingFlags.Public|BindingFlags.Static)!.Invoke(null,[v])!;
 globals["$q"]=Wrap(q);
 Run(r,"$result=$h.values_at($q,$q)",json);Assert.Same(q,Ref(globals["$seen"]!));Assert.Equal("Valid",range.GetValue(q)!.ToString());
 range.SetValue(q,Enum.Parse(range.FieldType,"Unknown"));Run(r,"$h.values_at(:clear,$q)",json);Assert.Equal("Unknown",range.GetValue(q)!.ToString());
 Run(r,"$h[:cycle]=$h;$result=$h.values_at(:cycle,:cycle);$other=$h.values_at(:cycle);$empty=$h.values_at",json);
 var result=Ref(globals["$result"]!);var other=Ref(globals["$other"]!);Assert.NotSame(result,other);Assert.Equal("Array",((RubyObject)result).Class.Name);
 Run(r,"$result[0][:added]=17;puts $other[0][:added],$result[1][:added],$empty.length",json);Assert.Equal("17\n17\n0\n",output.ToString());
}
private static void Run(RubyInterpreter r,string source,bool json){using var p=r.PrepareBytecode(source,useJson:json);p.Execute();}
private static string Digest(string s)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
