using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashMergeTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "3cc325b99c28cc07ac6a5ec1cd993303383432fdc2885adc1dbe8e3063f96c5c", json, optimize, exits];
   yield return ["conversion", conversion, "8b1473bcc9d279505b5030c41f288160470ba6163756f2947ba4db190dc4872f", json, optimize, exits];
   yield return ["blocks", blocks, "905203a36e0dd53f053a05829f1ebda05902923c700b4f828ea08c030d6d632a", json, optimize, exits];
   yield return ["control", control, "3f86596c5cfcf38e53e2be6dc9013d5c8af27a6bf2faa7705d36efa43ea6a6d7", json, optimize, exits];
   yield return ["defaults_metadata", defaults_metadata, "9ab5504e46fdb6e0866e66f206ebbd39e1d19835dc5f0e4443930509272caca7", json, optimize, exits];
   yield return ["bypass_dispatch", bypass_dispatch, "f5a690e727dc9e26d713f21be2100cdb0ec2e1b4da4b33999a19585b738d5d6e", json, optimize, exits];
   yield return ["guards", guards, "e21bf201907dd8ad7933b9bf7f11557715b5dcc9a052a29e895ca9e2b90b6893", json, optimize, exits];
   yield return ["conversion_mutation", conversion_mutation, "718ad874310ae99b2b89e2b026b1f7a2a95530cbf726926b0f0d59a80341064b", json, optimize, exits];
   yield return ["strings", strings, "049b394e018dad271ab4ccf2183025f055cf093b6fc4b7492d34c8774f39f1fe", json, optimize, exits];
   yield return ["key_provenance", key_provenance, "d6856ad9c7c9952c53aee09a83500ea16aa17ddbe514d5164504924c2c04cfa0", json, optimize, exits];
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
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void StringCloneInsertionAndNinthSetPhases(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string code){using var script=runtime.PrepareBytecode(code,useJson:json);script.Execute();}
  Run("class S<String;def hash;raise 'override';end;end;$type=S;$seed='abc'");
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  object Ref(object v)=>v.GetType().GetProperty("Reference")!.GetValue(v)!;
  object Prop(object v,string n)=>v.GetType().GetProperty(n,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic)!.GetValue(v)!;
  object Field(object v,string n)=>v.GetType().GetField(n,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(v)!;
  var seed=Ref(globals["$seed"]!);var encoding=Prop(seed,"Encoding");
  var ctor=seed.GetType().GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(RubyClass),encoding.GetType(),typeof(byte[])],null)!;
  foreach(var large in new[]{false,true})
  {
   var key=ctor.Invoke([Ref(globals["$type"]!),encoding,Encoding.UTF8.GetBytes("abc")]);
   globals["$key"]=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!.GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[key]);
   Run("$h={$key=>17};$key << 'x'");if(large)Run("7.times{|i|$h[i]=i}");
   var originalHash=Prop(((IList)Field(Ref(globals["$h"]!),"entries"))[0]!,"StringHash");
   var range=key.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
   range.SetValue(key,Enum.Parse(range.FieldType,"Unknown"));
   Run("$r=$h.merge");Assert.Equal("Unknown",range.GetValue(key)!.ToString());
   Run("puts $r['abcx'],$h['abcx'];$r=$h.merge({z:19});puts $r['abcx'],$h['abcx'];$r={}.merge!($h);puts $r['abcx'];$h[:z]=23;puts $h['abcx']");
   var entry=((IList)Field(Ref(globals["$h"]!),"entries"))[0]!;
   Assert.Same(key,Ref(Prop(entry,"Key")));
   if(large)Assert.NotEqual(originalHash,Prop(entry,"StringHash"));else Assert.Equal(originalHash,Prop(entry,"StringHash"));
  }
  Assert.Equal("8d010f8bca1c3ae97004ee6354c0e80884718c0e27b3fb9cf9aa7cbfa79af019",Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void RemovedConflictEntryIsNotResurrected(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);using var script=runtime.PrepareBytecode("h={a:1};s={a:2};h.merge!(s){|k,o,n|h.clear;17};raise 'resurrected' unless h.empty?;h[:after]=19;s[:after]=23",useJson:json);script.Execute();
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void NinthInsertionRetriesCurrentHashAndYieldsConflict(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string code){using var script=runtime.PrepareBytecode(code,useJson:json);script.Execute();}
  Run("class S<String;end;$type=S;$seed='abc'");
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  object Ref(object v)=>v.GetType().GetProperty("Reference")!.GetValue(v)!;
  var seed=Ref(globals["$seed"]!);var encoding=seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
  var ctor=seed.GetType().GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(RubyClass),encoding.GetType(),typeof(byte[])],null)!;
  foreach(var withblock in new[]{false,true})
  {
   var key=ctor.Invoke([Ref(globals["$type"]!),encoding,Encoding.UTF8.GetBytes("abc")]);
   globals["$key"]=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!.GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[key]);
   Run("$h={$key=>17};$key<<'x';7.times{|i|$h[i]=i}");
   if(withblock){Run("$r=$h.merge({'abcx'=>29}){|k,o,n|$seen=k;puts o,n;o+n}");Assert.Same(key,Ref(globals["$seen"]!));}
   else Run("$r=$h.merge({'abcx'=>29})");
   Run("puts $r.length,$r['abcx'],$h['abcx'];$h['abcx']=31;puts $h.length,$h['abcx']");
  }
  Assert.Equal("0ed10ec75536560cca2dbc126811fe2b791f559d98826b2cafeebd041b946f69",Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void ConversionRetryRehashesOriginalMutatedQuery(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  void Run(string code){using var script=runtime.PrepareBytecode(code,useJson:json);script.Execute();}
  Run("class S<String;def eql?(other);@calls=0 if @calls==nil;@calls=@calls+1;if @calls==1;self << 'x';false;else;true;end;end;def calls;@calls;end;private :eql?;end;$type=S;$seed='abc'");
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  object Ref(object v)=>v.GetType().GetProperty("Reference")!.GetValue(v)!;
  var seed=Ref(globals["$seed"]!);var encoding=seed.GetType().GetProperty("Encoding")!.GetValue(seed)!;
  var ctor=seed.GetType().GetConstructor(BindingFlags.Instance|BindingFlags.NonPublic,null,[typeof(RubyClass),encoding.GetType(),typeof(byte[])],null)!;
  var key=ctor.Invoke([Ref(globals["$type"]!),encoding,Encoding.UTF8.GetBytes("abc")]);
  globals["$q"]=typeof(RubyInterpreter).Assembly.GetType("DotRuby.Interpreter.RubyValue")!.GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[key]);
  Run("$h={'abc'=>1};7.times{|i|$h[i]=i};$s={$q=>29};$h.merge!($s);puts $h.length,$h['abc'],$h['abcx'],$q.calls");
  Assert.Equal("9\n1\n29\n1\n",output.ToString());
 }
 private const string basic="""
h={a:1,b:nil};s={b:false,c:3};r=h.merge(s,{a:4,d:5});puts h.keys,h.values,r.keys,r.values,s.values;r[:x]=7;puts h.key?(:x);r=h.merge!;r[:z]=9;puts h[:z];r=h.update({a:11});r[:proof]=13;puts h.values
puts h.merge{}.length,h.merge!{}.length
""";
 private const string conversion="""
class C
 def initialize(v);@v=v;end
 def to_hash;puts 'convert';@v;end
 private :to_hash
end
for name in [:merge,:merge!,:update]
 h=Hash.new(17);h[:old]=1
 begin
  if name==:merge;h.merge(C.new({a:2}),C.new(false),C.new({b:3}));else
   if name==:merge!;h.merge!(C.new({a:2}),C.new(false),C.new({b:3}));else;h.update(C.new({a:2}),C.new(false),C.new({b:3}));end
  end
 rescue TypeError=>e;puts e.message;end
 puts h.keys,h.values,h.default
end
for x in [nil,false,true,1,'x',:x,[],Object.new]
 begin;{}.merge!(x);rescue TypeError=>e;puts e.message;end
end
class H<Hash;def to_hash;raise 'typed';end;end
h=H.new;h[:a]=19;puts({}.merge(h).values)
""";
 private const string blocks="""
h={a:1,b:2};r=h.merge({b:3,c:4},{a:5,b:6}){|k,o,n|puts k,o,n;o+n};puts r.keys,r.values,h.values
h={a:nil,b:false};puts h.merge!({a:false,b:nil}){|k,o,n|puts k,o,n;nil}.values
puts({a:1}.merge({a:2}){|k|k}.values)
puts({a:1}.merge({a:2}){|k,o,n,x|puts x;n}.values)
h={a:1};puts h.merge!(h){|k,o,n|puts k,o,n;o+n}.values
""";
 private const string control="""
h={a:1,b:2};puts h.merge!({a:3,b:4}){|k,o,n|next n+10}.values
h={a:1};i=0;puts h.merge!({a:3}){|k,o,n|i=i+1;redo if i<2;n+i}.values;puts i
h={a:1,b:2};r=h.merge!({a:3,b:4}){|k,o,n|begin;break 17;ensure;puts 'ensure-break';end};puts r,h.values
h={a:1};begin;h.merge!({z:2,a:3}){|k,o,n|begin;raise 'failure';ensure;puts 'ensure-raise';end};rescue RuntimeError=>e;puts e.message;end;puts h.keys,h.values;h[:after]=5;puts h.length
class C
 def run(h)
  h.merge!({z:7,a:9}){|k,o,n|begin;return 19;ensure;puts 'ensure-return';end}
 end
end
h={a:1};puts C.new.run(h),h.keys,h.values;h[:after]=11;puts h.length
""";
 private const string defaults_metadata="""
class H<Hash
 def initialize(v);@v=v;super(17);end
 def value;@v;end
end
h=H.new([1]);h[:a]=3
class << h;def marker;23;end;def initialize_copy(x);raise 'copy';end;def initialize_dup(x);raise 'dup';end;end
r=h.merge({b:5});puts r.class,r.value,r.default;h.value<<7;puts r.value;begin;r.marker;rescue NoMethodError;puts 'no singleton';end
puts h.merge!({b:11}).marker,h.value,h.default
s=Hash.new(29);s[:c]=31;puts h.merge(s).default,h.merge!(s).default
h=Hash.new{|owner,key|owner[key]=[key]};r=h.merge({a:nil});puts r.default_proc==h.default_proc,r[:x],h.length,r.length
h=Hash.new(false);puts h.merge.default,h.merge!.default
""";
 private const string bypass_dispatch="""
class Hash
 def each;raise 'each';end
 def each_pair;raise 'each_pair';end
 def to_a;raise 'to_a';end
 def to_hash;raise 'to_hash';end
end
class String;def hash;raise 'hash';end;end
h={'a'=>1};puts h.merge({'b'=>2}).values;puts h.merge!({'c'=>3}).values
module P
 def merge(*v);puts 'prefix';super;end
 def merge!(*v);puts 'bang-prefix';super;end
 def update(*v);puts 'update-prefix';super;end
end
class Hash;prepend P;end
h={a:1};puts h.merge({b:2}).values,h.merge!({c:3}).values,h.update({d:4}).values
class Hash;private :merge;def hidden;merge({e:5});end;end
puts h.hidden.values;begin;h.merge;rescue NoMethodError;puts 'private';end
""";
 private const string guards="""
h={a:1};s={a:2,b:3};begin;h.merge!(s){|k,o,n|s[:new]=4;n};rescue RuntimeError=>e;puts e.message;end;puts h.keys,s.keys;s[:after]=5;h[:after]=7;puts h.length,s.length
h={a:1};s={a:2,b:3};begin;h.merge!(s){|k,o,n|h[:new]=4;n};rescue RuntimeError=>e;puts e.message;end;puts h.keys,s.keys;h[:after]=7;puts h.length
h={a:1};s={a:2,b:3};begin;h.merge!(s){|k,o,n|h.replace({z:4});n};rescue RuntimeError=>e;puts e.message;end;h[:after]=7;puts h.keys
h={a:1,b:2};s={a:3,b:4,c:5};h.merge!(s){|k,o,n|s.delete(:b);h[:b]=7;n};puts h.keys,h.values,s.keys
h={a:1};s={a:2,b:3};h.merge!(s){|k,o,n|s.clear;n};puts h.keys,h.values,s.length;h[:after]=7;s[:after]=9;puts h.length,s.length
""";
 private const string conversion_mutation="""
class C
 def initialize(h,s);@h=h;@s=s;end
 def to_hash;@h[:side]=7;@s[:during]=9;@s;end
 private :to_hash
end
h={old:1};s={new:3};r=h.merge(C.new(h,s));puts h.keys,r.keys,r.values
h={old:1};s={new:3};h.merge!({first:5},C.new(h,s));puts h.keys,h.values
class SelfProxy;def initialize(h);@h=h;end;def to_hash;@h;end;end
h={a:1};puts h.merge!(SelfProxy.new(h)){|k,o,n|o+n}.values
""";
 private const string strings="""
s="a\xFFb";s.slice!(-2);h={s=>17};r=h.merge;puts r[s],r['ab'],h['ab'];r=h.merge({'ab'=>19});puts r.length,r.values,r[s],r['ab']
k='abc';h={};h[k]=23;k<<'x';r={}.merge!(h);puts r['abc'],r[k];r.keys[0].chomp!('c') rescue puts('frozen');puts h['abc'],r['abc']
a=[];h={a:a};r=h.merge; r[:a]<<29;puts h[:a];r[:a]=31;puts h[:a],r[:a]
""";
 private const string key_provenance="""
for st in [false,true]
 h={};9.times{|i|h[i]=i} if st;h.clear if st;k='abc';h[k]=1;s={'abc'=>2};h.merge!(s){|key,o,n|puts key==h.keys[0],key==s.keys[0];begin;key<<'x';rescue RuntimeError;puts 'frozen';end;n};puts h.keys,h.values
end
""";
}
