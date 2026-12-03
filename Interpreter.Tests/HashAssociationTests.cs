using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashAssociationTests
{
 public static IEnumerable<object[]> Cases(){foreach(var json in new[]{false,true})foreach(var opt in new[]{false,true}){
 yield return ["large",large,"45267a63317eeb2d7e7232f264ebce8e371d5bab9321b37d51c8c0bb31a317c1",json,opt];
 yield return ["basic",basic,"0561ca31ff44f502a9ff0cf1eb7df9d0c0c74c0349744ddaf44a848b1eff66bb",json,opt];
 yield return ["equality",equality,"2879a30e229c69c34c9931ffa979edd0fb85462fdad98d39e8a079665a6de53c",json,opt];
 yield return ["callbacks",callbacks,"f286b805cd1eeb9a02c3a67c2f0da0f7e09d7d08eecd3bcdac9c8574b0f1c04f",json,opt];
 yield return ["bypass",bypass,"a4f3d768a64fcc78d0f085bb3f77bd3b31c9d2725d0533c3a519c6f639a3682a",json,opt];
 yield return ["stringProtocol",stringProtocol,"a372cdf91d01d61bd1423b9eb01f81f9fb785f18902df4ff7e2effdc4cbc5c0e",json,opt];
 }}
 [Theory][MemberData(nameof(Cases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool opt){using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,opt?new IdentityOptimizer():null);Run(runtime,source,json);Assert.Equal(expected,Digest(output.ToString()));}
 private const string large = """
def report_key(h,q)
 p=h.assoc(q);begin;p[0]<<'!';puts 'query';rescue FrozenError;puts 'stored';end;puts q,h.keys,p[1]
end
h={};8.times{|i|h[i.to_s]=i};report_key(h,'5')
h={};9.times{|i|h[i.to_s]=i};report_key(h,'5')
9.times{|i|h.delete(i.to_s) unless i==5};report_key(h,'5')
h.clear;h['5']=nil;report_key(h,'5')
h.shift;h['5']=false;report_key(h,'5')
h={};9.times{|i|h[i.to_s]=i};q='5';class << q;def ==(other);puts 'query fast',other;$h['5']=29;true;end;private :==;end;$h=h;puts h.assoc(q)
h={'5'=>7};$h=h;puts h.assoc(q)
h={};9.times{|i|h[i.to_s]=i};q='missing';class << q;def ==(other);puts 'query fallback',other;true;end;private :==;end;puts h.assoc(q)
h={};9.times{|i|h[i]=i};puts h.assoc(5),h.rassoc(5)
""";
 private const string basic = """
h={a:nil,b:false,c:7,d:7}
[:a,:b,:c,:z,nil,false].each{|q|r=h.assoc(q){raise 'block'};puts r==nil;if r!=nil;puts r.class,r;end}
[nil,false,7,8].each{|q|r=h.rassoc(q){raise 'block'};puts r==nil;if r!=nil;puts r.class,r;end}
puts({}.assoc(:a),{}.rassoc(:a))
[:assoc,:rassoc].each do |name|
 begin;if name==:assoc;{}.assoc;else;{}.rassoc;end;rescue ArgumentError=>e;puts e.message;end
 begin;if name==:assoc;{}.assoc(1,2);else;{}.rassoc(1,2);end;rescue ArgumentError=>e;puts e.message;end
end
v=[];h={a:v};a=h.assoc(:a);b=h.rassoc(v);a<<9;b[1]<<7;puts a.length,b.length,h.length,v
h={};h[:self]=h;r=h.rassoc(h);puts r[1]==h,r[0]
h={a:1,b:2,c:1};h.delete(:a);h[:a]=1;puts h.rassoc(1),h.assoc(:a)
""";
 private const string equality = """
class Needle
 def initialize(result);@result=result;end
 def ==(other);puts 'query',other.class;@result;end
 private :==
 def eql?(other);raise 'eql';end
end
class Stored
 def ==(other);raise 'wrong direction';end
end
[nil,false,0,'',[],true].each do |result|
 q=Needle.new(result);s=Stored.new;h={s=>s};puts h.assoc(q)==nil,h.rassoc(q)==nil
end
q=Needle.new(false);h={q=>q};puts h.assoc(q).length,h.rassoc(q).length
class Float
 def ==(other);puts 'float';false;end
 private :==
end
puts(({1.25=>1.25}.assoc(1.25).length),({a:1.25}.rassoc(1.25).length))
puts(({-0.0=>-0.0}.assoc(-0.0)==nil),({a:-0.0}.rassoc(-0.0)==nil))
""";
 private const string callbacks = """
class Needle
 def initialize(action,result);@action=action;@result=result;@armed=true;end
 def ==(other)
  if @armed
   @armed=false;puts @action
   if @action==:update;$h[:a]=29
   elsif @action==:delete;$h.delete(:a)
   elsif @action==:clear;$h.clear
   elsif @action==:shift;$h.shift
   elsif @action==:reinsert;$h.delete(:a);$h[:a]=31
   elsif @action==:new;$h[:new]=37
   elsif @action==:error;$h.delete(:a);raise 'comparison error'
   elsif @action==:reentry;puts $h.assoc(:b),$h.rassoc(2)
   end
  end
  @result
 end
 private :==
end
[false,0].each do |result|
 [:update,:delete,:clear,:shift,:reinsert,:new,:error,:reentry].each do |action|
  [false,true].each do |reverse|
   $h={a:1,b:2};q=Needle.new(action,result)
   begin
    if reverse;r=$h.rassoc(q);else;r=$h.assoc(q);end
    puts r==nil;if r!=nil;puts r;end
   rescue RuntimeError=>e;puts e.message
   end
   puts $h.keys,$h.values
   $h[:after]=41;puts $h.delete(:after)
  end
 end
end
""";
 private const string bypass = """
h={a:nil,b:false,c:7};class << h
 def [](key);raise 'get';end
 def default(key=nil);raise 'default';end
 def keys;raise 'keys';end
 def values;raise 'values';end
 def to_a;raise 'to_a';end
 def each;raise 'each';end
 def key?(key);raise 'key';end
 def fetch(key);raise 'fetch';end
end
puts h.assoc(:a){raise 'block'},h.rassoc(false){raise 'block'},h.assoc(:missing),h.rassoc(:missing)
x=Object.new;class << x;def to_int;raise 'int';end;def to_ary;raise 'ary';end;def to_str;raise 'str';end;end
puts h.assoc(x),h.rassoc(x)
module Prefix
 def assoc(key);puts 'prefix assoc';super;end
 def rassoc(key);puts 'prefix rassoc';super;end
end
class Hash;prepend Prefix;end
puts(({a:1}.assoc(:a)),({a:1}.rassoc(1)))
class Hash;private :assoc;private :rassoc;def hidden;puts assoc(:a),rassoc(1);end;end
h={a:1};h.hidden
begin;h.assoc(:a);rescue NoMethodError;puts 'private assoc';end
begin;h.rassoc(1);rescue NoMethodError;puts 'private rassoc';end
class << h;def assoc(q);23;end;def rassoc(q);29;end;end;puts h.assoc(:a),h.rassoc(1)
""";
 private const string stringProtocol = """
class TextLike
 def initialize(result);@result=result;end
 def to_str;raise 'never convert';end
 def ==(other);puts 'reverse',other.class;@result;end
 private :==
end
[nil,false,0,'',[],true].each do |result|
 o=TextLike.new(result)
 puts(('x'==o),('x'===o),('x'.eql?(o)))
 puts(({o=>o}.assoc('x')==nil),({a:o}.rassoc('x')==nil))
 puts((['x']==[o]),([['x',7]].assoc(o)==nil))
end
class PrivateTextLike
 def to_str;raise 'private conversion';end
 private :to_str
 def ==(other);raise 'private capability';end
end
o=PrivateTextLike.new;puts 'x'==o,'x'===o,'x'.eql?(o),({o=>o}.assoc('x')==nil),({a:o}.rassoc('x')==nil)
class ErrorTextLike
 def to_str;raise 'never convert';end
 def ==(other);raise 'reverse error';end
 private :==
end
o=ErrorTextLike.new
begin;'x'==o;rescue RuntimeError=>e;puts e.message;end
begin;{a:o}.rassoc('x');rescue RuntimeError=>e;puts e.message;end
""";
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedAssociationAndStringCapabilitiesStayLive(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,"$h={a:1}",json);
  using var assoc=runtime.PrepareBytecode("puts $h.assoc(:a)",useJson:json);
  using var rassoc=runtime.PrepareBytecode("begin;puts $h.rassoc(1);rescue NoMethodError;puts 'private';end",useJson:json);
  assoc.Execute();rassoc.Execute();
  Run(runtime,"class Hash;def assoc(q);17;end;private :rassoc;end",json);assoc.Execute();rassoc.Execute();
  Run(runtime,"class Hash;def assoc(q);23;end;def rassoc(q);29;end;end",json);assoc.Execute();rassoc.Execute();
  Run(runtime,"class TextLike;def to_str;raise 'convert';end;def ==(other);puts 'reverse';0;end;end;$o=TextLike.new",json);
  using var equals=runtime.PrepareBytecode("puts 'x'==$o",useJson:json);equals.Execute();
  Run(runtime,"class TextLike;private :to_str;end",json);equals.Execute();
  Run(runtime,"class TextLike;def to_str;raise 'convert';end;end",json);equals.Execute();
  Assert.Equal("2182032cede52e98ebec02f61fda0fc4c3c56de4ecfe58a989d76a391ac6a8f9",Digest(output.ToString()));
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void CapturedReferencesMetadataAndTraversalProtection(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$key='abc';$value=[];$h={$key=>$value};$h[:self]=$h;class << $h;def mark;@mark=17;end;end;$h.mark",json);
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  var hash=Reference(globals["$h"]!);var key=Reference(globals["$key"]!);var value=Reference(globals["$value"]!);
  var nominal=((RubyObject)hash).Class;var singleton=typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(hash);var metadata=typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(hash);
  hash.GetType().GetProperty("IsKeywordArguments")!.SetValue(hash,true);
  Run(runtime,"$a=$h.assoc('abc');$b=$h.rassoc($value)",json);
  Assert.Same(nominal,((RubyObject)hash).Class);Assert.Same(singleton,typeof(RubyObject).GetField("singletonClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(hash));Assert.Same(metadata,typeof(RubyObject).GetField("instanceVariables",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(hash));Assert.True((bool)hash.GetType().GetProperty("IsKeywordArguments")!.GetValue(hash)!);
  // Passing the Hash itself as an ordinary argument clears its keyword flag
  // before dispatch; verify the cycle separately from reader preservation.
  Run(runtime,"$c=$h.rassoc($h)",json);
  var cyclic=(Array)Field(Reference(globals["$c"]!),"buffer");Assert.Same(hash,Reference(cyclic.GetValue(1)!));
  var rows=new[]{Reference(globals["$a"]!),Reference(globals["$b"]!)};
  var stored=hash.GetType().GetProperty("Entries")!.GetValue(hash)!;
  var iter=((IEnumerable)stored).GetEnumerator();Assert.True(iter.MoveNext());var pair=iter.Current!;
  var storedKey=Reference(pair.GetType().GetField("Item1")!.GetValue(pair)!);
  Assert.NotSame(key,storedKey);Assert.True((bool)storedKey.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(storedKey)!);
  foreach(var row in rows){var items=(Array)row.GetType().GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(row)!;Assert.Same(storedKey,Reference(items.GetValue(0)!));Assert.Same(value,Reference(items.GetValue(1)!));Assert.Equal("Array",((RubyClass)row.GetType().GetProperty("Class")!.GetValue(row)!).Name);}
  Assert.NotSame(rows[0],rows[1]);
  Run(runtime,"$a<<9;$b[1]<<7;$h.delete('abc');$h.clear",json);
  var slots=(IList)Field(hash,"entries");Assert.NotEmpty(slots);
  foreach(var slot in slots){Assert.False((bool)Field(slot!,"<IsLive>k__BackingField"));Assert.True((bool)Field(slot!,"<Key>k__BackingField").GetType().GetProperty("IsUnset")!.GetValue(Field(slot!,"<Key>k__BackingField"))!);}
  ((IDisposable)iter).Dispose();Assert.Empty(slots);Assert.Equal(0,Field(hash,"traversalDepth"));Assert.Equal(0,Field(hash,"checkedIterationDepth"));Assert.Null(hash.GetType().GetField("checkedInsertionError",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(hash));
  Run(runtime,"$h[:after]=1",json);Assert.Equal(1,hash.GetType().GetProperty("Count")!.GetValue(hash));
 }
 private static object Field(object value,string name)=>value.GetType().GetField(name,BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(value)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void SharedReverseEqualityRecursionRaisesAndReleasesGuard(bool json,bool optimize)
 {
  using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
  Run(runtime,"""
class Array;def to_str;raise 'no conversion';end;end
class String;def to_ary;raise 'no conversion';end;end
begin;puts('x'==[]);rescue SystemStackError;puts 'stack';end
puts(('x'=='x'),('x'.eql?('x')))
class PlainLike
 def to_str;raise 'no conversion';end
 def ==(other);0;end
end
puts('x'==PlainLike.new)
""",json);
  Assert.Equal("stack\ntrue\ntrue\ntrue\n",output.ToString());Assert.Equal(0,Field(runtime,"coercionDepth"));
 }
 [Theory][InlineData(false)][InlineData(true)]
 public void AssociationCachePhasesAndFastDeletedEntrySafety(bool json)
 {
  var runtime=new RubyInterpreter(TextWriter.Null);
  Run(runtime,"$q='é';$h={'abc'=>7}",json);
  var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  var query=Reference(globals["$q"]!);var range=query.GetType().GetField("codeRange",BindingFlags.Instance|BindingFlags.NonPublic)!;
  range.SetValue(query,Enum.Parse(range.FieldType,"Unknown"));
  Run(runtime,"$q==$q;$q===$q;$h.assoc($q);$h.rassoc($q)",json);Assert.Equal("Unknown",range.GetValue(query)!.ToString());
  Run(runtime,"9.times{|i|$h[i]=i};$h.assoc($q)",json);Assert.Equal("Valid",range.GetValue(query)!.ToString());
  range.SetValue(query,Enum.Parse(range.FieldType,"Unknown"));Run(runtime,"$h.clear;$h.assoc($q)",json);Assert.Equal("Unknown",range.GetValue(query)!.ToString());
  // Native stale-slot/postcheck details on destructive ST callbacks remain
  // bounded: this managed assertion verifies no removed Entry resurrection.
  Run(runtime,"$h={};9.times{|i|$h[i.to_s]=i};$needle='5';class << $needle;def ==(other);$h.clear;true;end;end;$result=$h.assoc($needle)",json);
  Assert.Equal(0,Reference(globals["$h"]!).GetType().GetProperty("Count")!.GetValue(Reference(globals["$h"]!)));
  Assert.Equal("NilClass",((RubyObject)Reference(globals["$result"]!)).Class.Name);
  Assert.Equal(0,Field(Reference(globals["$h"]!),"traversalDepth"));Assert.Equal(0,Field(Reference(globals["$h"]!),"checkedIterationDepth"));
  Run(runtime,"$h[:after]=7",json);
 }
 private static void Run(RubyInterpreter runtime,string source,bool json){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private static string Digest(string value)=>Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value))).ToLowerInvariant();
 private sealed class IdentityOptimizer:IPlanOptimizer{public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
