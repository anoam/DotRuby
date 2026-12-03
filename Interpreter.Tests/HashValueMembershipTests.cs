using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashValueMembershipTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic",basic,"43e0d56a04ef76c45828c2c8bd7c0039fef5add999e6dab0ad7c15dc44c2c9d2",json,optimize,exits];
   yield return ["equality",equality,"313c90fdad836c22433e1b8e89f51d2605d36382b7a38e34847b277e7755638e",json,optimize,exits];
   yield return ["arrays",arrays,"c198a00088c95d805e598930c0d574f08e67067cc764d2af07695761c0c0f8ec",json,optimize,exits];
   yield return ["bypass",bypass,"ab92134bdd59e7c5f76fef4ab115434616888e5d949f78dbd9634c5afe14096a",json,optimize,exits];
   yield return ["dispatch",dispatch,"0ff49c8c59cd6b4f00f0745cf7f5c45dcf2515cabcf96334f350922fce2770eb",json,optimize,exits];
   yield return ["callbacks",callbacks,"b4e3919d8bdd54087e16f475ff17d1b7021077242462894d8a84ae0420c5c407",json,optimize,exits];
   yield return ["large",large,"65a13d5dbc0b353e93073c60a9b4d3e06fb51ca20cf0d4d0ca1ba1a3255cbe5c",json,optimize,exits];
   yield return ["cleanup",cleanup,"fa1ca17215b924a31cdc0f1d14bfae09b19aaf0a77166d845be3bd582a8b2aeb",json,optimize,exits];
  }
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static void Run(RubyInterpreter runtime,string source,bool json){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedLookupObservesIndependentDefinitionsVisibilityAndValueEquality(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,"class Item;def ==(q);false;end;end;$h={a:Item.new}",json);
  using var prepared=runtime.PrepareBytecode("begin;puts $h.value?(7);rescue NoMethodError;puts 'private value';end;begin;puts $h.has_value?(7);rescue NoMethodError;puts 'private has';end",useJson:json);
  prepared.Execute();
  Run(runtime,"class Item;def ==(q);0;end;private :==;end",json);prepared.Execute();
  Run(runtime,"class Hash;def value?(q);17;end;end",json);prepared.Execute();
  Run(runtime,"class Hash;private :has_value?;end",json);prepared.Execute();
  Run(runtime,"class << $h;def value?(q);23;end;def has_value?(q);29;end;end",json);prepared.Execute();
  Assert.Equal("false\nfalse\ntrue\ntrue\n17\ntrue\n17\nprivate has\n23\n29\n",output.ToString());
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
  Run(runtime,"puts $h.value?($v),$h.has_value?($v),$h.value?(nil),$h.has_value?(19),$h.default,$h.marker,$h.singleton_marker",json);
  Assert.Equal("true\ntrue\nfalse\nfalse\n19\n17\n23\n",output.ToString());
  Assert.Same(nominal,((RubyObject)h).Class);
  Assert.Same(singleton,typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
  Assert.Same(ivars,typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(h));
  Assert.True((bool)h.GetType().GetProperty("IsKeywordArguments")!.GetValue(h)!);
  var after=((IEnumerable)h.GetType().GetProperty("Entries")!.GetValue(h)!).Cast<object>().Single();
  Assert.Same(key,Reference(after.GetType().GetField("Item1")!.GetValue(after)!));Assert.Same(v,Reference(after.GetType().GetField("Item2")!.GetValue(after)!));
  Run(runtime,"class Removing;def ==(q);$h.clear;0;end;end;$h.clear;$h[:a]=Removing.new;puts $h.value?(7)",json);
  Assert.Empty((IEnumerable)Field(h,"entries")!);
  Assert.Equal(0,Field(h,"traversalDepth"));Assert.Equal(0,Field(h,"checkedIterationDepth"));Assert.Null(Field(h,"checkedInsertionError"));
  Run(runtime,"class Failing;def ==(q);$h.clear;raise 'failure';end;end;$h[:a]=Failing.new",json);
  Assert.Throws<RubyRaisedException>(()=>Run(runtime,"$h.has_value?(7)",json));
  Assert.Empty((IEnumerable)Field(h,"entries")!);
  Assert.Equal(0,Field(h,"traversalDepth"));Assert.Equal(0,Field(h,"checkedIterationDepth"));Assert.Null(Field(h,"checkedInsertionError"));
  Run(runtime,"$h[:after]=31",json);Assert.Equal(1,h.GetType().GetProperty("Count")!.GetValue(h));
 }
 private const string basic="""
h={a:nil,b:false,c:7,d:7}
[nil,false,7,8,[],{},:a].each{|q|puts h.value?(q){raise 'block'},h.has_value?(q){break 99}}
puts({}.value?(nil),{}.has_value?(false))
v=[];h={a:v};puts h.value?(v),h.has_value?(v)
h={};h[:self]=h;puts h.value?(h),h.has_value?(h)
h=Hash.new(17);puts h.value?(17),h.has_value?(nil);h.default_proc=->(h,k){raise 'default'};puts h.value?(:missing)
begin;h.value?;rescue ArgumentError=>e;puts e.message;end
begin;h.value?(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.has_value?;rescue ArgumentError=>e;puts e.message;end
begin;h.has_value?(1,2);rescue ArgumentError=>e;puts e.message;end
begin;h.value?(**{});rescue ArgumentError=>e;puts e.message;end
puts h.value?(a:1),h.has_value?(a:1)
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
[nil,false,0,'',[],true].each{|r|s=Stored.new(r);h={a:s,b:s};puts h.value?(q),h.has_value?(q),h.value?(s)}
class Float;def ==(other);puts 'float';false;end;private :==;end
puts({a:1.25}.value?(1.25),{a:-0.0}.has_value?(-0.0))
class StopValue;def ==(other);raise 'past hit';end;end
puts({a:7,b:StopValue.new}.value?(7),{a:7,b:StopValue.new}.has_value?(7))
"""+"\n";
 private const string arrays="""
a=[];a<<a;b=[];b<<b
puts({a:a}.value?(b),{a:a}.has_value?(b))
puts({a:[1,[2,nil,false]]}.value?([1,[2,nil,false]]),{a:[1,2]}.has_value?([1,3]))
class Item
 def ==(other);puts 'item';0;end
 private :==
end
puts({a:[Item.new]}.value?([7]))
class TextLike
 def to_str;raise 'never convert';end
 def ==(other);puts 'reverse',other;0;end
 private :==
end
o=TextLike.new;puts({a:'x'}.value?(o),{a:'x'}.has_value?(o))
class PrivateTextLike
 def to_str;raise 'never convert';end
 private :to_str
 def ==(other);raise 'not capable';end
end
puts({a:'x'}.value?(PrivateTextLike.new))
"""+"\n";
 private const string bypass="""
h={a:nil,b:false,c:7};class << h
 def each;raise 'each';end
 def each_pair;raise 'each_pair';end
 def each_value;raise 'each_value';end
 def values;raise 'values';end
 def keys;raise 'keys';end
 def to_a;raise 'to_a';end
 def [](q);raise 'lookup';end
 def default(q=nil);raise 'default';end
 def default_proc;raise 'default_proc';end
 def size;raise 'size';end
 def empty?;raise 'empty';end
end
puts h.value?(nil){raise 'block'},h.has_value?(false){break 17},h.value?(9)
class Hash;def value?(q);23;end;end
puts h.value?(nil),h.has_value?(nil)
class << h;def has_value?(q);29;end;end
puts h.value?(nil),h.has_value?(nil)
"""+"\n";
 private const string dispatch="""
module Prefix
 def value?(q);puts 'prefix value';super;end
 def has_value?(q);puts 'prefix has';super;end
end
class Hash;prepend Prefix;end
h={a:1};puts h.value?(1),h.has_value?(2)
class Hash;private :value?;private :has_value?;def hidden;puts value?(1),has_value?(2);end;end
h.hidden
begin;h.value?(1);rescue NoMethodError;puts 'private value';end
begin;h.has_value?(1);rescue NoMethodError;puts 'private has';end
class Child < Hash
 def value?(q);puts 'child';super;end
end
h=Child.new;h[:a]=1;puts h.value?(1)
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
   elsif @action==:nested;puts $h.has_value?(2)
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
    if alias_name;puts $h.has_value?(7);else;puts $h.value?(7);end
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
    if alias_name;puts $h.has_value?(7);else;puts $h.value?(7);end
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
$h={a:GuardedValue.new};puts $h.value?(7);$h[:after]=9;puts $h[:after]
class ErrorValue
 def ==(q);raise 'equal failure';end
end
$h={a:ErrorValue.new}
begin;$h.has_value?(7);rescue RuntimeError=>e;puts e.message;end
$h[:after]=11;puts $h[:after]
class DefaultValue
 def ==(q);$h.default=17;false;end
end
$h={a:DefaultValue.new};puts $h.value?(17),$h.default
"""+"\n";
}
