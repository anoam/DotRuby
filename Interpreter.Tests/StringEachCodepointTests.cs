using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class StringEachCodepointTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["control", control, "6fd3cab51a75c504617c471dd446af84c324d8747ceeb2395479df14bd94b7de", json, optimize, exits];
   yield return ["enumerator", enumerator, "5b1e4af7acd698adbef4e3a5f375b834aba7c7e7c6acb40df70b8e77dd79bccc", json, optimize, exits];
   yield return ["arguments", arguments, "589fcbe94785e334764f9e908328a29d36165e396f2437d8b9d79e8bed645d0e", json, optimize, exits];
   yield return ["bypass_dispatch", bypass_dispatch, "d64790317427932976eebf42414bf89c9ff2b52ff7a4a37fd3196ba34b08b0b4", json, optimize, exits];
   yield return ["basic", basic, "ae4edc8eaa658399a42e9676f9eac13175618b134c088860a876a00c3d33b317", json, optimize, exits];
   yield return ["invalid", invalid, "83998ca1d6da2be35ca56d1bac86c92c68377e3ab53b7f1d9e2bb4337b23680b", json, optimize, exits];
   yield return ["mutation", mutation, "f8022d505ea6f83bbf9975ade9484758e0f1fe4c0be69736917f552c53044b21", json, optimize, exits];
   yield return ["generated", generated, "1d7adf4ea1d952a5501aa12358cc367336cebdb2f3642ab9e24a51ec026cce1a", json, optimize, exits];
   yield return ["control_numbers", control_numbers, "4619cfd9ba2c6e6c81c19088064acfd094f00a1d4ddefbf22b77c33682a7186d", json, optimize, exits];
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
 private const string control="""
s='abc';puts s.each_codepoint{|v|begin;break 37 if v=='b';ensure;puts 'ensure';end}
puts s.codepoints{|v|next 9 if v=='b';puts v}.equal?(s)
i=0;puts s.each_codepoint{|v|i=i+1;redo if i==1;puts v}.equal?(s),i
class CharReturn;def run(s);s.codepoints{|v|return 43 if v=='b'};end;end;puts CharReturn.new.run('abc')
s='ab';begin;s.each_codepoint{|v|s<<'x';raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts s
""";
 private const string enumerator="""
s='é';e=s.each_codepoint;puts e.size;e.each{|v|puts v};s<<'水';puts e.size
puts e.each.equal?(e);c=e.each(7);puts c.equal?(e),c.size
begin;c.each{|v|puts v};rescue ArgumentError=>x;puts x.message;end
class << s;def each_codepoint;puts 'late';yield 'q';11;end;private :each_codepoint;end
puts e.each{|v|puts v},e.size
begin;s.each_codepoint;rescue NoMethodError;puts 'private';end
""";
 private const string arguments="""
def char_arg;puts 'arg';1;end
begin;'a'.each_codepoint(char_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;'a'.codepoints(char_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;'a'.each_codepoint(x:1);rescue ArgumentError=>e;puts e.message;end
begin;'a'.codepoints(x:1);rescue ArgumentError=>e;puts e.message;end
""";
 private const string bypass_dispatch="""
class String;def length;raise 'length';end;def size;raise 'size';end;def bytesize;raise 'bytesize';end;def [];raise 'aref';end;def encoding;raise 'encoding';end;def valid_encoding?;raise 'valid';end;def ascii_only?;raise 'ascii';end;def bytes;raise 'bytes';end;end
s='é';puts s.each_codepoint.size,s.codepoints;s.each_codepoint{|v|puts v};s.codepoints{|v|puts v}
module CharPrefix;def each_codepoint;puts 'prefix-each';super;end;def codepoints;puts 'prefix-codepoints';super;end;end
class String;prepend CharPrefix;end
s.each_codepoint{|v|puts v};s.codepoints{|v|puts v}
class String;private :codepoints;end;begin;s.codepoints;rescue NoMethodError;puts 'private';end
""";
 private const string basic="""
['','a','é水😀',"a\x00\xFF".b,"\xFF".force_encoding('US-ASCII')].each do |s|
puts s.codepoints.class,s.each_codepoint.class,s.each_codepoint.size,s.codepoints
puts s.each_codepoint{|v|puts v}.equal?(s),s.codepoints{|v|puts v}.equal?(s)
end
a='ab'.codepoints;b='ab'.codepoints;a<<999;puts a,b,a.equal?(b)
puts 'é'.codepoints(**{}).length,'é'.each_codepoint(**{}).size
""";
 private const string invalid="""
["aé\xFFz","a\xC3\x28","a\xE1\x80","a\xF0\x90\x80","a\xED\xA0\x80","a\xC0\x80","a\xF4\x90\x80\x80"].each do |s|
begin;s.each_codepoint{|v|puts v};rescue ArgumentError=>e;puts e.message;end
begin;s.codepoints{|v|puts v};rescue ArgumentError=>e;puts e.message;end
begin;puts s.codepoints;rescue ArgumentError=>e;puts e.message;end
end
s="a\xFF";puts s.each_codepoint{|v|break 23},s.codepoints{|v|break 29}
""";
 private const string mutation="""
['ab','é水z',"\xFFa".force_encoding('US-ASCII'),"\xFFa".b].each do |s|
puts s.each_codepoint{|v|puts v;s.replace('XYZQ') if v==97 || v==233 || v==255;s.force_encoding('UTF-8')}.equal?(s);puts s
end
s='ab';s.codepoints{|v|puts v;s<<'c' if v==97};puts s
s='é水';s.codepoints{|v|puts v;s.clear;s.force_encoding('ASCII-8BIT')};puts s
s="aé\xFF";begin;s.each_codepoint{|v|puts v;s.clear};rescue ArgumentError=>e;puts e.message;end
""";
 private const string generated="""
[0,1,2,3].each do |kind|
if kind==0;s="a".tr("^x","é");else;s="a".tr("^x","Ã")+"a".tr("^x","©");end
puts s.bytes
if kind==2;puts s.each_codepoint.size;end
if kind==3;puts s.length;end
s.each_codepoint{|v|puts v}
s.codepoints{|v|puts v}
puts s.codepoints
end
s="bb".tr("a-e","\u{D7FF}-\u{E002}");puts s.bytes,s.valid_encoding?
begin;s.each_codepoint{|v|puts v};rescue ArgumentError=>e;puts e.message;end
begin;s.codepoints{|v|puts v};rescue ArgumentError=>e;puts e.message;end
begin;puts s.codepoints;rescue ArgumentError=>e;puts e.message;end
s="abb".tr("a-e","\u{D7FF}-\u{E002}");begin;s.each_codepoint{|v|puts v};rescue ArgumentError=>e;puts e.message;end
""";
 private const string control_numbers="""
s='abc';puts s.each_codepoint{|v|begin;break 37 if v==98;ensure;puts 'ensure';end}
puts s.codepoints{|v|next 9 if v==98;puts v}.equal?(s)
i=0;puts s.each_codepoint{|v|i=i+1;redo if i==1;puts v}.equal?(s),i
class CharReturn;def run(s);s.codepoints{|v|return 43 if v==98};end;end;puts CharReturn.new.run('abc')
s='ab';begin;s.each_codepoint{|v|s<<'x';raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts s
""";
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedCallsUseCurrentIndependentLookup(bool json,bool optimize)
 {
  foreach(var name in new[]{"codepoints","each_codepoint"})
  {
   using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
   void Run(string source){using var p=runtime.PrepareBytecode(source,useJson:json);p.Execute();}
   Run("$s='ab'");using var call=runtime.PrepareBytecode("puts $s."+name+"{|v|puts v}.equal?($s)",useJson:json);call.Execute();
   Run("class String;def "+name+";puts 'class';yield 7;self;end;end");call.Execute();
   Run("class << $s;def "+name+";puts 'singleton';yield 9;self;end;end");call.Execute();
   Run("class << $s;private :"+name+";end");Assert.Throws<RubyRaisedException>(()=>call.Execute());
   Assert.Equal("97\n98\ntrue\nclass\n7\ntrue\nsingleton\n9\ntrue\n",output.ToString());
  }
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void BorrowedSnapshotLiveBranchesAndCacheOrder(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class CodepointSource < String;end;$sub=CodepointSource;$seed='';$utf='';$ascii=''.force_encoding('US-ASCII');$binary=''.b");
  var type=Reference(globals["$seed"]!).GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var encoding=type.GetProperty("Encoding")!;var ctor=type.GetConstructor(flags,null,[typeof(RubyClass),encoding.PropertyType,typeof(byte[])],null)!;
  var wrap=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
  var range=type.GetField("codeRange",flags)!;var frozen=type.GetProperty("IsFrozen",flags)!;var length=type.GetField("cachedUtf8Length",flags)!;
  var ivars=typeof(RubyObject).GetField("instanceVariables",flags)!;var singleton=typeof(RubyObject).GetField("singletonClass",flags)!;
  foreach(var method in new[]{"each_codepoint","codepoints"})
  foreach(var tag in new[]{"$utf","$ascii","$binary"})
  foreach(var cache in Enum.GetValues(range.FieldType))
  foreach(var freeze in new[]{false,true})
  {
   byte[] bytes=[65,195,169,225,128];var value=ctor.Invoke([Reference(globals["$sub"]!),encoding.GetValue(Reference(globals[tag]!)),bytes]);globals["$s"]=wrap.Invoke(null,[value]);
   Run("class << $s;def seed;@tag=7;end;def marker;@tag;end;end;$s.seed");
   range.SetValue(value,cache);frozen.SetValue(value,freeze);var savedLength=length.GetValue(value);var savedIvars=ivars.GetValue(value);var savedSingleton=singleton.GetValue(value);
   Install(runtime,"host_mutate",()=>Array.Fill(bytes,(byte)255));
   bool live=tag!="$utf" || cache.ToString()=="SevenBit";
   Run("$parts=[];$error=nil;begin;$return=$s."+method+"{|v|$parts<<v;host_mutate};rescue ArgumentError=>e;$error=e.message;end");
   Assert.Equal(cache,range.GetValue(value));Assert.Equal(savedLength,length.GetValue(value));Assert.Equal(freeze,frozen.GetValue(value));Assert.Same(savedIvars,ivars.GetValue(value));Assert.Same(savedSingleton,singleton.GetValue(value));
   Run(live?"raise 'live' unless $parts==[65,255,255,255,255] && $error==nil && $return.equal?($s)":"raise 'snapshot' unless $parts==[65,233] && $error=='invalid byte sequence in UTF-8'");
   Run("raise 'metadata' unless $s.marker==7 && $s.class==CodepointSource");Assert.All(bytes,b=>Assert.Equal((byte)255,b));
  }
  // No-block allocation and size observe UNKNOWN length; block traversal does not.
  foreach(var operation in new[]{"enum","array"})
  {
   var value=ctor.Invoke([Reference(globals["$sub"]!),encoding.GetValue(Reference(globals["$utf"]!)),new byte[]{195,169,255}]);globals["$s"]=wrap.Invoke(null,[value]);
   Run("$e=$s.each_codepoint;$c=$e.each(7);raise 'copy' unless $c.size==nil");Assert.Equal("Unknown",range.GetValue(value)!.ToString());Assert.Equal(0,length.GetValue(value));
   var e=Reference(globals["$e"]!);var c=Reference(globals["$c"]!);var policy=e.GetType().GetProperty("SizePolicy",flags)!;Assert.Equal("LiveStringCharacters",policy.GetValue(e)!.ToString());Assert.Equal(policy.GetValue(e),policy.GetValue(c));
   if(operation=="array")Run("begin;$s.codepoints;rescue ArgumentError;end");else Run("raise 'size' unless $e.size==2");
   Assert.Equal("Broken",range.GetValue(value)!.ToString());Assert.NotEqual(0,length.GetValue(value));
  }
  Run("$s='a';$s << 'b';$copy=$s.b");var source=Reference(globals["$s"]!);var backing=type.GetField("backing",flags)!;var storage=backing.GetValue(source)!;
  var raw=(byte[])storage.GetType().GetProperty("Bytes")!.GetValue(storage)!;Assert.True(raw.Length>2);Array.Fill(raw,(byte)255,2,raw.Length-2);var slots=(byte[])raw.Clone();
  Run("raise 'logical' unless $s.codepoints==[97,98] && $s.each_codepoint.size==2;$s.each_codepoint{|v|raise 'spare' unless v==97 || v==98}");
  Assert.Same(storage,backing.GetValue(source));Assert.Equal(slots,raw);Run("$s << 'c';raise 'cow' unless $copy=='ab'");
 }
 [ThreadStatic]private static Action? hostAction;
 private static T Callback<T>(T receiver,ReadOnlySpan<T> arguments){hostAction!();return receiver;}
 private static void Install(RubyInterpreter runtime,string name,Action action)
 {
  hostAction=action;var objectClass=typeof(RubyInterpreter).GetField("objectClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  var define=objectClass.GetType().GetMethod("DefineMethod",BindingFlags.Instance|BindingFlags.NonPublic)!;var assembly=typeof(RubyInterpreter).Assembly;
  var callback=Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!,typeof(StringEachCodepointTests).GetMethod(nameof(Callback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
  define.Invoke(objectClass,[name,Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
