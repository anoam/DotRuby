using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashKeySearchTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"033d2f4afe6a8bd939c0b99891ffdf65df9b933d4e77bd191d84f0500058ce51",json,optimize,exits];
   yield return ["equality",equality,"153545f6002ea4f9790ab79fa123b2bd9d2d4dc5d03c70c56ebd15031dfc4c74",json,optimize,exits];
   yield return ["arrays",arrays,"63db9ba3ca54507b6218939e2b5e259fac941e4c713ea656ae8b34f10da165e8",json,optimize,exits];
   yield return ["callbacks",callbacks,"40bf617a649f5be9bba5a58ee900aba1e5549feaf56fb82a7f70036b938043d1",json,optimize,exits];
   yield return ["large",large,"9896f75140884b9dfc885419e33d0c704d378700d2533bd6d4453ea738fe9094",json,optimize,exits];
   yield return ["cleanup",cleanup,"569ed38d5fa64bef7465d0f615137e1e208c95701347b7fe62670c728eb318be",json,optimize,exits];
   yield return ["bypass",bypass,"7bebbe912f70e4e817f83e3cdeb5f11f9bc556334d9789484f665b63dd3b14dc",json,optimize,exits];
   yield return ["dispatch",dispatch,"f1448de262c05666fa492551f509dc977133e733645d3663bef5d386b2cc7ba7",json,optimize,exits];
   yield return ["identity",identity,"5e69be0fc8c70c699697f9dc7a80a5c9b66bd08388c970ae4a7d81c3a3cf53ff",json,optimize,exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  Assert.False(string.IsNullOrEmpty(name));
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static void Run(RubyInterpreter runtime,string source,bool json){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedLookupObservesCurrentDefinitionsVisibilityAndValueEquality(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,"class Item;def ==(q);false;end;end;$h={a:Item.new}",json);
  using var prepared=runtime.PrepareBytecode("begin;puts $h.key(7);rescue NoMethodError;puts 'private key';end",useJson:json);
  prepared.Execute();
  Run(runtime,"class Item;def ==(q);0;end;private :==;end",json);prepared.Execute();
  Run(runtime,"class Hash;def value?(q);17;end;def has_value?(q);19;end;end",json);prepared.Execute();
  Run(runtime,"class Hash;private :key;end",json);prepared.Execute();
  Run(runtime,"class << $h;def key(q);23;end;end",json);prepared.Execute();
  Assert.Equal("\na\na\nprivate key\n23\n",output.ToString());
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void ScansPreserveMetadataDefaultsReferencesAndReleaseGuards(bool json)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
  Run(runtime,"class Child < Hash;def mark;@mark=17;end;def marker;@mark;end;end;$v=[];$h=Child.new(19);$h.mark;$h['abc']=$v;class << $h;def singleton_marker;23;end;end",json);
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
  object? Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(value);
  var h=Reference(globals["$h"]!);var v=Reference(globals["$v"]!);
  var nominal=((RubyObject)h).Class;
  var singleton=typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h);
  var ivars=typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h);
  h.GetType().GetProperty("IsKeywordArguments")!.SetValue(h,true);
  var entries=((IEnumerable)h.GetType().GetProperty("Entries")!.GetValue(h)!).Cast<object>().ToArray();
  var pair=entries[0];var key=Reference(pair.GetType().GetField("Item1")!.GetValue(pair)!);
  Run(runtime,"puts $h.key($v),$h.key($v),$h.key(nil),$h.key(19),$h.default,$h.marker,$h.singleton_marker",json);
  Assert.Equal("abc\nabc\n\n\n19\n17\n23\n",output.ToString());
  Run(runtime,"$found=$h.key($v)",json);
  Assert.Same(key,Reference(globals["$found"]!));
  Assert.Same(nominal,((RubyObject)h).Class);
  Assert.Same(singleton,typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
  Assert.Same(ivars,typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
  Assert.True((bool)h.GetType().GetProperty("IsKeywordArguments")!.GetValue(h)!);
  var after=((IEnumerable)h.GetType().GetProperty("Entries")!.GetValue(h)!).Cast<object>().Single();
  Assert.Same(key,Reference(after.GetType().GetField("Item1")!.GetValue(after)!));Assert.Same(v,Reference(after.GetType().GetField("Item2")!.GetValue(after)!));
  Run(runtime,"class Removing;def ==(q);$h.clear;0;end;end;$h.clear;$h[:a]=Removing.new;puts $h.key(7)",json);
  Assert.Empty((IEnumerable)Field(h,"entries")!);
  Assert.Equal(0,Field(h,"traversalDepth"));Assert.Equal(0,Field(h,"checkedIterationDepth"));Assert.Null(Field(h,"checkedInsertionError"));
  Run(runtime,"class Failing;def ==(q);$h.clear;raise 'failure';end;end;$h[:a]=Failing.new",json);
  Assert.Throws<RubyRaisedException>(()=>Run(runtime,"$h.key(7)",json));
  Assert.Empty((IEnumerable)Field(h,"entries")!);
  Assert.Equal(0,Field(h,"traversalDepth"));Assert.Equal(0,Field(h,"checkedIterationDepth"));Assert.Null(Field(h,"checkedInsertionError"));
  Run(runtime,"$h[:after]=31",json);Assert.Equal(1,h.GetType().GetProperty("Count")!.GetValue(h));
 }
 private const string basic="""
h={a:nil,b:false,c:7,d:7}
[nil,false,7,8,[],{},:a].each{|q|puts h.key(q){raise 'block'},h.key(q){break 99}}
puts({}.key(nil),{}.key(false))
v=[];h={a:v};puts h.key(v),h.key(v)
h={};h[:self]=h;puts h.key(h),h.key(h)
h=Hash.new(17);puts h.key(17),h.key(nil);h.default_proc=->(h,k){raise 'default'};puts h.key(:missing)
begin;h.key;rescue ArgumentError=>e;puts e.message;end
begin;h.key(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.key;rescue ArgumentError=>e;puts e.message;end
begin;h.key(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.key(**{});rescue ArgumentError=>e;puts e.message;end
puts h.key(a:1),h.key(a:1)
h={nil:7};puts h.key(7),h.key(8)
h={nil=>7,false=>7};puts h.key(7);h.delete(nil);puts h.key(7)
h={a:7,b:7};puts h.key(7);h.delete(:a);h[:a]=7;puts h.key(7)
"""+"\n";
 private const string equality="""
class Stored
 def initialize(result);@result=result;end
 def ==(other);puts 'stored',other.class;@result;end
 private :==
 def eql?(other);raise 'eql';end
 def hash;raise 'hash';end
end
class Query
 def ==(other);raise 'wrong direction';end
 def to_str;raise 'to_str';end
 def to_ary;raise 'to_ary';end
 def to_hash;raise 'to_hash';end
end
q=Query.new
[nil,false,0,'',[],true].each{|r|s=Stored.new(r);h={a:s,b:s};puts h.key(q),h.key(q),h.key(s)}
class Float;def ==(other);puts 'float';false;end;private :==;end
puts({a:1.25}.key(1.25),{a:-0.0}.key(-0.0))
class StopValue;def ==(other);raise 'past hit';end;end
puts({a:7,b:StopValue.new}.key(7),{a:7,b:StopValue.new}.key(7))
"""+"\n";
 private const string arrays="""
a=[];a<<a;b=[];b<<b
puts({a:a}.key(b),{a:a}.key(b))
puts({a:[1,[2,nil,false]]}.key([1,[2,nil,false]]),{a:[1,2]}.key([1,3]))
class Item
 def ==(other);puts 'item';0;end
 private :==
end
puts({a:[Item.new]}.key([7]))
class TextLike
 def to_str;raise 'never convert';end
 def ==(other);puts 'reverse',other;0;end
 private :==
end
o=TextLike.new;puts({a:'x'}.key(o),{a:'x'}.key(o))
class PrivateTextLike
 def to_str;raise 'never convert';end
 private :to_str
 def ==(other);raise 'not capable';end
end
puts({a:'x'}.key(PrivateTextLike.new))
"""+"\n";
 private const string callbacks="""
class Stored
 def initialize(action,result);@action=action;@result=result;@armed=true;end
 def ==(q)
  if @armed
   @armed=false;puts @action
   if @action==:update;$h[:a]=29
   elsif @action==:future;$h[:b]=7
   elsif @action==:delete;$h.delete(:a)
   elsif @action==:deletefuture;$h.delete(:b)
   elsif @action==:clear;$h.clear
   elsif @action==:shift;$h.shift
   elsif @action==:new;$h[:new]=37
   elsif @action==:reinsert;$h.delete(:a);$h[:a]=41
   elsif @action==:replace;$h.replace({z:53})
   elsif @action==:selfreplace;$h.replace($h)
   elsif @action==:nested;puts $h.key(2)
   elsif @action==:error;$h.delete(:a);raise 'comparison'
   end
  end
  @result
 end
 private :==
end
[false,0].each do |result|
 [:update,:future,:delete,:deletefuture,:clear,:shift,:new,:reinsert,:replace,:selfreplace,:nested,:error].each do |action|
  [false,true].each do |alias_name|
   s=Stored.new(action,result);$h={a:s,b:2,c:3}
   begin
    if alias_name;puts $h.key(7);else;puts $h.key(7);end
   rescue RuntimeError=>e;puts e.message
   end
   puts $h.keys
   $h[:after]=43;puts $h.delete(:after)
  end
 end
end
"""+"\n";
 private const string large="""
class Stored
 def initialize(action,result);@action=action;@result=result;end
 def ==(q)
  puts @action
  if @action==:delete;$h.delete(:a)
  elsif @action==:clear;$h.clear
  elsif @action==:update;$h[:b]=7
  elsif @action==:new;$h[:new]=9
  end
  @result
 end
end
[false,0].each do |result|
 [:delete,:clear,:update,:new].each do |action|
  [false,true].each do |alias_name|
   $h={a:Stored.new(action,result),b:2};9.times{|i|$h[i]=50+i}
   begin
    if alias_name;puts $h.key(7);else;puts $h.key(7);end
   rescue RuntimeError=>e;puts e.message
   end
   puts $h.keys;$h[:after]=43;puts $h.delete(:after)
  end
 end
end
"""+"\n";
 private const string cleanup="""
class GuardedValue
 def ==(q)
  begin;$h.each_value{|v|$h[:new]=1};rescue RuntimeError=>e;puts e.message;end
  begin;$h[:new]=2;rescue RuntimeError=>e;puts e.message;end
  0
 end
end
$h={a:GuardedValue.new};puts $h.key(7);$h[:after]=9;puts $h[:after]
class ErrorValue
 def ==(q);raise 'equal failure';end
end
$h={a:ErrorValue.new}
begin;$h.key(7);rescue RuntimeError=>e;puts e.message;end
$h[:after]=11;puts $h[:after]
class DefaultValue
 def ==(q);$h.default=17;false;end
end
$h={a:DefaultValue.new};puts $h.key(17),$h.default
"""+"\n";
 private const string bypass="""
h={a:nil,b:false,c:7};class << h
 def each;raise 'each';end
 def each_pair;raise 'each_pair';end
 def each_key;raise 'each_key';end
 def each_value;raise 'each_value';end
 def values;raise 'values';end
 def keys;raise 'keys';end
 def to_a;raise 'to_a';end
 def [](q);raise 'lookup';end
 def default(q=nil);raise 'default';end
 def default_proc;raise 'default_proc';end
 def size;raise 'size';end
 def empty?;raise 'empty';end
 def value?(q);raise 'value';end
 def has_value?(q);raise 'has_value';end
 def rassoc(q);raise 'rassoc';end
end
puts h.key(nil){raise 'block'},h.key(false){break 17},h.key(9)
class Hash;def value?(q);23;end;def has_value?(q);29;end;end
puts h.key(7)
"""+"\n";
 private const string dispatch="""
module Prefix
 def key(q);puts 'prefix key';super;end
end
class Hash;prepend Prefix;end
h={a:1};puts h.key(1),h.key(2)
class Hash;private :key;def hidden;puts key(1),key(2);end;end
h.hidden
begin;h.key(1);rescue NoMethodError;puts 'private key';end
class Child < Hash
 def key(q);puts 'child';super;end
end
h=Child.new;h[:a]=1;puts h.key(1)
"""+"\n";
 private const string identity="""
a=[];h={a=>7};k=h.key(7);k<<9;puts a[0],h.keys[0][0]
s='abc';h={s=>7};s<<'z';k=h.key(7);puts k,s
class Remove
 def ==(q);$h.clear;0;end
end
a=[];$h={a=>Remove.new};k=$h.key(7);k<<11;puts a[0],$h.empty?
class Mutate
 def ==(q);$key<<17;$h.delete($key);0;end
end
$key=[];$h={$key=>Mutate.new};k=$h.key(7);puts k[0],$key[0]
class Last;def ==(q);raise 'past nil hit';end;end
h={nil=>7,false=>Last.new};puts h.key(7)
"""+"\n";
}
