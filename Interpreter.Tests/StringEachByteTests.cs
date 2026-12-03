using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class StringEachByteTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  {
   yield return ["basic", basic, "88ce0be4f3aca8d8aa61202c5a3aea1d51c58fe40ff9343d243f6621e6a3035f", json, optimize, exits];
   yield return ["mutation", mutation, "320251e9769c7dac6b676f6ef839b48f3b92d0c0e014bc94edaddb93b1e36973", json, optimize, exits];
   yield return ["control", control, "a6ce5cb00abb2d8f46f7cd9d83dbbf8e98ac6d136c7741babf308467e2e6cf83", json, optimize, exits];
   yield return ["enumerator", enumerator, "23fcc594ebf2c26a9d66994530d0a9505dc9a88e26f29376b7fbba4814646fdf", json, optimize, exits];
   yield return ["arguments", arguments, "589fcbe94785e334764f9e908328a29d36165e396f2437d8b9d79e8bed645d0e", json, optimize, exits];
   yield return ["bypass_dispatch", bypass_dispatch, "39723aea8a10914b21572146e7f240fdc61e3754a8b4965ba335fb15c9028482", json, optimize, exits];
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
['', 'a', 'é', "a\x00\xFF".b, "\xC3\x28"].each do |s|
puts s.bytes.class,s.bytes,s.each_byte.class,s.each_byte.size
puts s.each_byte{|v|puts v}.equal?(s),s.bytes{|v|puts v}.equal?(s)
end
s='ab';a=s.bytes;b=s.bytes;a<<9;puts a,b,a.equal?(b),s
puts 'a'.bytes(**{}),'a'.each_byte(**{}).size
""";
 private const string mutation="""
s='ab';puts s.each_byte{|v|puts v;s<<'c' if v==97}.equal?(s),s
s='abc';puts s.bytes{|v|puts v;s.clear}.equal?(s),s
s='abc';s.each_byte{|v|puts v;s.replace('XYZQ') if v==97};puts s
s='abc';s.bytes{|v|puts v;s.slice!(0) if v==97};puts s
s="éz";s.each_byte{|v|puts v;s.force_encoding('ASCII-8BIT') if v==195};puts s.encoding.name
s='ab';s.bytes{|v|puts v;s[1]='Z' if v==97};puts s
s='ab';s.each_byte{|v|puts v;s.bytes{|w|puts w} if v==97}
""";
 private const string control="""
['each_byte','bytes'].each do |name|
if name=='each_byte'
s='abc';puts s.each_byte{|v|begin;break 37 if v==98;ensure;puts 'ensure';end}
puts s.each_byte{|v|next 9 if v==98;puts v}.equal?(s)
i=0;puts s.each_byte{|v|i=i+1;redo if i==1;puts v}.equal?(s),i
else
s='abc';puts s.bytes{|v|begin;break 37 if v==98;ensure;puts 'ensure';end}
puts s.bytes{|v|next 9 if v==98;puts v}.equal?(s)
i=0;puts s.bytes{|v|i=i+1;redo if i==1;puts v}.equal?(s),i
end
end
class ByteReturn;def run(s);s.each_byte{|v|return 43 if v==98};end;end;puts ByteReturn.new.run('abc')
s='ab';begin;s.bytes{|v|s<<'x';raise 'callback'};rescue RuntimeError=>e;puts e.message;end;puts s
""";
 private const string enumerator="""
s='é';e=s.each_byte;puts e.size;e.each{|v|puts v};s<<'x';puts e.size
puts e.each.equal?(e);c=e.each(7);puts c.equal?(e),c.size
begin;c.each{|v|puts v};rescue ArgumentError=>x;puts x.message;end
class << s;def each_byte;puts 'late';yield 7;11;end;private :each_byte;end
puts e.each{|v|puts v},e.size
begin;s.each_byte;rescue NoMethodError;puts 'private';end
class << s;def bytes;puts 'bytes-late';yield 9;13;end;end
puts s.bytes{|v|puts v}
""";
 private const string arguments="""
def byte_arg;puts 'arg';1;end
begin;'a'.each_byte(byte_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;'a'.bytes(byte_arg){raise 'block'};rescue ArgumentError=>e;puts e.message;end
begin;'a'.each_byte(x:1);rescue ArgumentError=>e;puts e.message;end
begin;'a'.bytes(x:1);rescue ArgumentError=>e;puts e.message;end
""";
 private const string bypass_dispatch="""
class String;def length;raise 'length';end;def size;raise 'size';end;def bytesize;raise 'bytesize';end;def [];raise 'aref';end;def encoding;raise 'encoding';end;def valid_encoding?;raise 'valid';end;def ascii_only?;raise 'ascii';end;end
s='é';puts s.each_byte.size,s.bytes;s.each_byte{|v|puts v};s.bytes{|v|puts v}
module BytePrefix;def each_byte;puts 'prefix-each';super;end;def bytes;puts 'prefix-bytes';super;end;end
class String;prepend BytePrefix;end
s.each_byte{|v|puts v};s.bytes{|v|puts v}
class String;private :bytes;end;begin;s.bytes;rescue NoMethodError;puts 'private';end
""";
 [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
 public void PreparedCallsUseCurrentIndependentLookup(bool json,bool optimize)
 {
  foreach(var name in new[]{"bytes","each_byte"})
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
 public void ReadonlyBorrowedFrozenSubclassCachesAndSpareCapacity(bool json,bool optimize)
 {
  var runtime=new RubyInterpreter(TextWriter.Null,optimize?new IdentityOptimizer():null);var globals=Globals(runtime);
  void Run(string code){using var p=runtime.PrepareBytecode(code,useJson:json);p.Execute();}
  Run("class ByteSource < String;end;$sub=ByteSource;$seed='';$utf='';$ascii=''.force_encoding('US-ASCII');$binary=''.b");
  var type=Reference(globals["$seed"]!).GetType();var flags=BindingFlags.Instance|BindingFlags.NonPublic;
  var encoding=type.GetProperty("Encoding")!;var ctor=type.GetConstructor(flags,null,[typeof(RubyClass),encoding.PropertyType,typeof(byte[])],null)!;
  var wrap=globals["$seed"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!;
  var range=type.GetField("codeRange",flags)!;var frozen=type.GetProperty("IsFrozen",flags)!;
  var fields=type.GetFields(flags);var baseFields=typeof(RubyObject).GetFields(flags);
  foreach(var tag in new[]{"$utf","$ascii","$binary"})
  foreach(var cache in Enum.GetValues(range.FieldType))
  foreach(var freeze in new[]{false,true})
  {
   byte[] bytes=[0,65,195,169,255];var savedBytes=(byte[])bytes.Clone();
   var value=ctor.Invoke([Reference(globals["$sub"]!),encoding.GetValue(Reference(globals[tag]!)),bytes]);globals["$s"]=wrap.Invoke(null,[value]);
   Run("class << $s;def seed;@tag=7;end;def marker;@tag;end;end;$s.seed");
   range.SetValue(value,cache);frozen.SetValue(value,freeze);var saved=fields.Select(f=>f.GetValue(value)).ToArray();var metadata=baseFields.Select(f=>f.GetValue(value)).ToArray();
   Run("$e=$s.each_byte;$c=$e.each(7);raise 'size' unless $e.size==5 && $c.size==nil;raise 'array' unless $s.bytes==[0,65,195,169,255] && $s.bytes.class==Array;$a=[];raise 'self' unless $s.each_byte{|v|$a<<v}.equal?($s);raise 'each' unless $a==[0,65,195,169,255];$a=[];raise 'self' unless $s.bytes{|v|$a<<v}.equal?($s);raise 'bytes' unless $a==[0,65,195,169,255];raise 'meta' unless $s.marker==7 && $s.class==ByteSource");
   Assert.Equal(savedBytes,bytes);Assert.Equal(saved,fields.Select(f=>f.GetValue(value)).ToArray());Assert.Equal(metadata,baseFields.Select(f=>f.GetValue(value)).ToArray());
   var e=Reference(globals["$e"]!);var c=Reference(globals["$c"]!);var policy=e.GetType().GetProperty("SizePolicy",flags)!;Assert.Equal("LiveStringBytes",policy.GetValue(e)!.ToString());Assert.Equal(policy.GetValue(e),policy.GetValue(c));
  }
  Run("$s='a';$s << 'b';$copy=$s.b");var source=Reference(globals["$s"]!);var backing=type.GetField("backing",flags)!;var storage=backing.GetValue(source)!;
  var raw=(byte[])storage.GetType().GetProperty("Bytes")!.GetValue(storage)!;Assert.True(raw.Length>2);Array.Fill(raw,(byte)255,2,raw.Length-2);var slots=(byte[])raw.Clone();
  Run("raise 'logical' unless $s.bytes==[97,98] && $s.each_byte.size==2;$s.each_byte{|v|raise 'spare' if v==255};$s.bytes{|v|raise 'spare' if v==255}");
  Assert.Same(storage,backing.GetValue(source));Assert.Equal(slots,raw);Run("$s << 'c';raise 'cow' unless $copy=='ab'");
  Run("$cold='é'");var cold=Reference(globals["$cold"]!);var coldRange=range.GetValue(cold);var length=type.GetField("cachedUtf8Length",flags)!;var coldLength=length.GetValue(cold);
  Run("$cold.bytes;$cold.each_byte.size;$cold.each_byte{|v|v};$cold.bytes{|v|v}");Assert.Equal(coldRange,range.GetValue(cold));Assert.Equal(coldLength,length.GetValue(cold));
 }
 private static IDictionary Globals(RubyInterpreter runtime)=>(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
}
