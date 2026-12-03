using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class StringEachCharTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "fccfa234f2ca83b1b74dc2e27ebc195a2ca4c6b9986958a79e3dd3cc57f7e416", json, optimize, exits];
   yield return ["mutation", mutation, "098f96c91285331ffefceb94c2d55ddf1350e6a70446ffd4b2542906d14dc4b2", json, optimize, exits];
   yield return ["control", control, "71dfda753f5406d17a30c939be04b10bd5be6e627455505fe5ceda6652c1805c", json, optimize, exits];
   yield return ["enumerator", enumerator, "a85b19e553214c4b7692068d45510c76ad55ae31b27c756a3d42daf7bbb0b68a", json, optimize, exits];
   yield return ["arguments", arguments, "589fcbe94785e334764f9e908328a29d36165e396f2437d8b9d79e8bed645d0e", json, optimize, exits];
   yield return ["bypass_dispatch", bypass_dispatch, "091b345fab28bcec44cdb4c9cd755034fb0b95f5749406e71d72a9e7e41f39a1", json, optimize, exits];
   yield return ["surrogate", surrogate, "05fc1aec319251b8191bcb77f06f213be2319d1d6a71d5a2b10ce4162c8519de", json, optimize, exits];
   yield return ["generated", generated, "ef2fe029e14c5f83ba80e30844e1c0238995fa2d7d6a7af7564b5ae371a27217", json, optimize, exits];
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
['','a','é水😀',"a\x00\xFF".b,"\xC3\x28","\xE1\x80","\xF0\x90\x80","\xED\xA0\x80","\xFF".force_encoding('US-ASCII')].each do |s|
puts s.chars.class,s.each_char.class,s.each_char.size
a=s.chars;a.each{|v|puts v.bytes,v.encoding.name,v.valid_encoding?,v.class}
puts s.each_char{|v|puts v.bytes,v.encoding.name,v.valid_encoding?}.equal?(s)
puts s.chars{|v|puts v.bytes}.equal?(s)
end
a='ab'.chars;b='ab'.chars;a[0]<<'z';puts a,b,a[0].equal?(b[0])
puts 'é'.chars(**{}).length,'é'.each_char(**{}).size
""";
 private const string mutation="""
s='é水z';puts s.each_char{|v|puts v.bytes,v.encoding.name;s.clear;s.force_encoding('ASCII-8BIT');v<<'x'}.equal?(s);puts s.bytes,s.encoding.name
s='abc';puts s.chars{|v|puts v;s.replace('XYZQ');v.replace('q')}.equal?(s);puts s
s='ab';s.each_char{|v|puts v;s<<'c';s.chars{|w|puts w} if v=='a'};puts s
""";
 private const string control="""
s='abc';puts s.each_char{|v|begin;break 37 if v=='b';ensure;puts 'ensure';end}
puts s.chars{|v|next 9 if v=='b';puts v}.equal?(s)
i=0;puts s.each_char{|v|i=i+1;redo if i==1;puts v}.equal?(s),i
class CharReturn;def run(s);s.chars{|v|return 43 if v=='b'};end;end;puts CharReturn.new.run('abc')
s='ab';begin;s.each_char{|v|s<<'x';raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts s
""";
 private const string enumerator="""
s='é';e=s.each_char;puts e.size;e.each{|v|puts v.bytes};s<<'水';puts e.size
puts e.each.equal?(e);c=e.each(7);puts c.equal?(e),c.size
begin;c.each{|v|puts v};rescue ArgumentError=>x;puts x.message;end
class << s;def each_char;puts 'late';yield 'q';11;end;private :each_char;end
puts e.each{|v|puts v},e.size
begin;s.each_char;rescue NoMethodError;puts 'private';end
""";
 private const string arguments="""
def char_arg;puts 'arg';1;end
begin;'a'.each_char(char_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;'a'.chars(char_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;'a'.each_char(x:1);rescue ArgumentError=>e;puts e.message;end
begin;'a'.chars(x:1);rescue ArgumentError=>e;puts e.message;end
""";
 private const string bypass_dispatch="""
class String;def length;raise 'length';end;def size;raise 'size';end;def bytesize;raise 'bytesize';end;def [];raise 'aref';end;def encoding;raise 'encoding';end;def valid_encoding?;raise 'valid';end;def ascii_only?;raise 'ascii';end;def bytes;raise 'bytes';end;end
s='é';puts s.each_char.size,s.chars;s.each_char{|v|puts v};s.chars{|v|puts v}
module CharPrefix;def each_char;puts 'prefix-each';super;end;def chars;puts 'prefix-chars';super;end;end
class String;prepend CharPrefix;end
s.each_char{|v|puts v};s.chars{|v|puts v}
class String;private :chars;end;begin;s.chars;rescue NoMethodError;puts 'private';end
""";
 private const string surrogate="""
s="bb".tr("a-e","\u{D7FF}-\u{E002}")
puts s.bytes,s.valid_encoding?
s.each_char{|v|puts v.bytes,v.valid_encoding?,v.ascii_only?}
s.chars{|v|puts v.bytes,v.valid_encoding?,v.ascii_only?}
s.chars.each{|v|puts v.bytes,v.valid_encoding?,v.ascii_only?}
t=s.b.force_encoding('UTF-8');t.each_char{|v|puts v.bytes,v.valid_encoding?}
""";
 private const string generated="""
[0,1].each do |kind|
if kind==0;s="a".tr("^x","é");else;s="a".tr("^x","Ã")+"a".tr("^x","©");end
puts s.bytes
s.each_char{|v|puts v.bytes,v.valid_encoding?,v.ascii_only?}
s.chars{|v|puts v.bytes,v.valid_encoding?,v.ascii_only?}
s.chars.each{|v|puts v.bytes,v.valid_encoding?,v.ascii_only?}
puts s.each_char.size
end
""";
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedCallsUseCurrentIndependentLookup(bool json,bool optimize)
 {
  foreach(var name in new[]{"chars","each_char"})
  {
   using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
   void Run(string source){using var p=runtime.PrepareBytecode(source,useJson:json);p.Execute();}
   Run("$s='ab'");using var call=runtime.PrepareBytecode("puts $s."+name+"{|v|puts v}.equal?($s)",useJson:json);call.Execute();
   Run("class String;def "+name+";puts 'class';yield 7;self;end;end");call.Execute();
   Run("class << $s;def "+name+";puts 'singleton';yield 9;self;end;end");call.Execute();
   Run("class << $s;private :"+name+";end");Assert.Throws<RubyRaisedException>(()=>call.Execute());
   Assert.Equal("a\nb\ntrue\nclass\n7\ntrue\nsingleton\n9\ntrue\n",output.ToString());
  }
 }
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void SnapshotBorrowedFrozenSubclassAndCacheOrder(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class CharSource < String;end;$sub=CharSource;$seed='';$utf='';$ascii=''.force_encoding('US-ASCII');$binary=''.b");
  var type=Reference(globals["$seed"]!).GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var encoding=type.GetProperty("Encoding")!;var ctor=type.GetConstructor(flags,null,[typeof(RubyClass),encoding.PropertyType,typeof(byte[])],null)!;
  var wrap=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
  var range=type.GetField("codeRange",flags)!;var frozen=type.GetProperty("IsFrozen",flags)!;var length=type.GetField("cachedUtf8Length",flags)!;
  var ivars=typeof(RubyObject).GetField("instanceVariables",flags)!;var singleton=typeof(RubyObject).GetField("singletonClass",flags)!;
  foreach(var method in new[]{"each_char","chars"})
  foreach(var tag in new[]{"$utf","$ascii","$binary"})
  foreach(var cache in Enum.GetValues(range.FieldType))
  foreach(var freeze in new[]{false,true})
  {
   byte[] bytes=[65,195,169,225,128];var value=ctor.Invoke([Reference(globals["$sub"]!),encoding.GetValue(Reference(globals[tag]!)),bytes]);globals["$s"]=wrap.Invoke(null,[value]);
   Run("class << $s;def seed;@tag=7;end;def marker;@tag;end;end;$s.seed");
   range.SetValue(value,cache);frozen.SetValue(value,freeze);var savedLength=length.GetValue(value);var savedIvars=ivars.GetValue(value);var savedSingleton=singleton.GetValue(value);
   Install(runtime,"host_mutate",()=>Array.Fill(bytes,(byte)255));
   Run("$parts=[];raise 'self' unless $s."+method+"{|v|$parts<<v;host_mutate}.equal?($s)");
   Assert.Equal(cache,range.GetValue(value));Assert.Equal(savedLength,length.GetValue(value));Assert.Equal(freeze,frozen.GetValue(value));Assert.Same(savedIvars,ivars.GetValue(value));Assert.Same(savedSingleton,singleton.GetValue(value));
   bool utf=tag=="$utf",clean=cache.ToString() is "SevenBit" or "Valid";
   string expected=utf?(clean?"[[65],[195,169],[225,128]]":"[[65],[195,169],[225],[128]]"):"[[65],[195],[169],[225],[128]]";
   Run("raise 'snapshot' unless $parts.map{|v|v.bytes}=="+expected+";$parts.each{|v|raise 'base' unless v.class==String}");
   var parts=Reference(globals["$parts"]!);var count=(int)parts.GetType().GetProperty("Count")!.GetValue(parts)!;var item=parts.GetType().GetProperty("Item")!;
   for(int i=0;i<count;i++)
   {
    var fragment=Reference(item.GetValue(parts,[i])!);Assert.False((bool)frozen.GetValue(fragment)!);Assert.Null(ivars.GetValue(fragment));Assert.Null(singleton.GetValue(fragment));
    var expectedRange=cache.ToString()=="SevenBit"?"SevenBit":cache.ToString()=="Valid"?(i==0?"SevenBit":"Valid"):"Unknown";
    Assert.Equal(expectedRange,range.GetValue(fragment)!.ToString());Assert.Equal(encoding.GetValue(value),encoding.GetValue(fragment));
   }
   Run("$parts.each{|v|v<<'x'};raise 'source' unless $s.marker==7 && $s.class==CharSource");
   Assert.All(bytes,b=>Assert.Equal((byte)255,b));
  }
  // No-block chars observes UNKNOWN length before taking its snapshot; blocks do not.
  foreach(var method in new[]{"each_char","chars"})
  {
   var value=ctor.Invoke([Reference(globals["$sub"]!),encoding.GetValue(Reference(globals["$utf"]!)),new byte[]{195,169,255}]);globals["$s"]=wrap.Invoke(null,[value]);
   Run("$e=$s.each_char;$c=$e.each(7);raise 'copy' unless $c.size==nil");Assert.Equal("Unknown",range.GetValue(value)!.ToString());Assert.Equal(0,length.GetValue(value));
   var e=Reference(globals["$e"]!);var c=Reference(globals["$c"]!);var policy=e.GetType().GetProperty("SizePolicy",flags)!;Assert.Equal("LiveStringCharacters",policy.GetValue(e)!.ToString());Assert.Equal(policy.GetValue(e),policy.GetValue(c));
   if(method=="chars")Run("$parts=$s.chars");else Run("raise 'size' unless $e.size==2");
   Assert.Equal("Broken",range.GetValue(value)!.ToString());Assert.NotEqual(0,length.GetValue(value));
   if(method=="chars")
   {
    var parts=Reference(globals["$parts"]!);var part=Reference(parts.GetType().GetProperty("Item")!.GetValue(parts,[0])!);Assert.Equal("Unknown",range.GetValue(part)!.ToString());
   }
  }
  Run("$s='a';$s << 'b';$copy=$s.b");var source=Reference(globals["$s"]!);var backing=type.GetField("backing",flags)!;var storage=backing.GetValue(source)!;
  var raw=(byte[])storage.GetType().GetProperty("Bytes")!.GetValue(storage)!;Assert.True(raw.Length>2);Array.Fill(raw,(byte)255,2,raw.Length-2);var slots=(byte[])raw.Clone();
  Run("raise 'logical' unless $s.chars==['a','b'] && $s.each_char.size==2;$s.each_char{|v|raise 'spare' unless v=='a' || v=='b'}");
  Assert.Same(storage,backing.GetValue(source));Assert.Equal(slots,raw);Run("$s << 'c';raise 'cow' unless $copy=='ab'");
 }
 [ThreadStatic]private static Action? hostAction;
 private static T Callback<T>(T receiver,ReadOnlySpan<T> arguments){hostAction!();return receiver;}
 private static void Install(RubyInterpreter runtime,string name,Action action)
 {
  hostAction=action;var objectClass=typeof(RubyInterpreter).GetField("objectClass",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
  var define=objectClass.GetType().GetMethod("DefineMethod",BindingFlags.Instance|BindingFlags.NonPublic)!;var assembly=typeof(RubyInterpreter).Assembly;
  var callback=Delegate.CreateDelegate(assembly.GetType("DotRuby.Interpreter.RubyMethodBody")!,typeof(StringEachCharTests).GetMethod(nameof(Callback),BindingFlags.Static|BindingFlags.NonPublic)!.MakeGenericMethod(assembly.GetType("DotRuby.Interpreter.RubyValue")!));
  define.Invoke(objectClass,[name,Activator.CreateInstance(assembly.GetType("DotRuby.Interpreter.RubyMethod")!,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,[false,callback],null)]);
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
