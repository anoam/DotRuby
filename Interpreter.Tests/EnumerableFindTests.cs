using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class EnumerableFindTests
{
public static IEnumerable<object[]> NativeCases() { foreach(var json in new[]{false,true}) foreach(var optimize in new[]{false,true}) foreach(var exits in new[]{false,true}) foreach(var c in cases) yield return [c.Name,c.Source,c.Expected,json,optimize,exits]; }
[Theory][MemberData(nameof(NativeCases))]
public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits) { Assert.NotEmpty(name); using var output=new StringWriter{NewLine="\n"}; var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits}); using var script=runtime.PrepareBytecode(source,useJson:json); script.Execute(); Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant()); }
private sealed class IdentityOptimizer:IPlanOptimizer { public int ContractVersion=>IPlanOptimizer.CurrentContractVersion; public ExecutionPlan Optimize(ExecutionPlan plan)=>plan; }
private static readonly (string Name,string Source,string Expected)[] cases=[
("basic", """
a=[nil,false,3,4];puts a.find{|x|x.nil?}.nil?;puts a.detect{|x|x==false}==false;puts a.find{|x|x==3};puts a.find{false}.nil?;puts [].find(nil){raise 'bad'}.nil?;p=->(){37};puts [].find(p){true};class C;def call;puts 'call';41;end;private :call;end;puts [].find(C.new){false};puts [1].find(false){true};begin;[].find(false){true};rescue NoMethodError=>e;puts e.class;end
""", "e8086eeede66d93f9a27938d6f08b1f9d14484aec53891245af03eb8736de5b0"),
("yield-shapes", """
class Y;include Enumerable;def each;yield;yield nil;yield false;yield 1,2;yield [3,4];end;end;puts Y.new.find{|item|puts item.class;false}.nil?;puts Y.new.find{|a,b|puts a,b;false}.nil?;result=Y.new.find{|item|if item.class==Array;item<<9;$packed=item;true;else;false;end};puts result.equal?($packed),result.length,result
""", "f7e28affabfb8885d33606a7ea81cd11f61c2e072e67168be6137fac3c75ae26"),
("keyword-yield-and-retained-callback", """
def classify(arg = :missing, k: :missing)
  puts arg.class, k
end

class FindSource
  include Enumerable

  def each
    $late_find = -> { yield **{} }
    yield **{}
    yield nil
    yield $positional
    yield **$keywords
    yield :pair, **$keywords
    puts :tail
  rescue Exception
    puts :rescued
  ensure
    puts :ensure
  end
  private :each
end

$positional = {}
leaf = [:leaf]
$keywords = {k: leaf}
source = FindSource.new
fallback = -> do
  puts :fallback
  :exhausted
end

puts(source.find(fallback) { false })
deferred = source.detect(fallback)
puts deferred.size.nil?
match_empty = false
matched = nil
result = deferred.each do |entry|
  if entry.class == Array
    matched = entry
    puts entry[0], entry[1].equal?($keywords), entry[1][:k].equal?(leaf)
    classify(entry[1])
    entry << :mutated
    true
  elsif entry.class == Hash
    puts entry.equal?($positional), entry.equal?($keywords)
    classify(entry)
    false
  else
    puts entry.nil?
    match_empty
  end
end
puts result.equal?(matched), result[2]
puts $late_find.call.nil?
match_empty = true
begin
  $late_find.call
rescue LocalJumpError => error
  puts error.message
end
""", "09036b9c756e9ec58d0994badeae0550ddf1268a572b3827617cd5abb2f4201f"),
("ownership-current-each", """
class E;include Enumerable;def each;yield 13;yield 14;end;private :each;end;class F<E;def find(x=nil);puts 'wrapper';super;end;end;puts F.new.find{|x|x==14};a=[1,2];class <<a;def each;yield 17;end;private :each;end;puts a.detect{|x|true};puts({1=>2,3=>4}.find{|k,v|v==4});puts [5,6].each.find{|x|x==6};puts Array.new if false
""", "b2fe0cd546e5fb90de1c9f8b8eb52a2a3bfdff6bcc9ec89cf71ffe634d004837"),
("missing-protocol", """
class E;include Enumerable;def method_missing(name,*args);puts name,args.length;if name==:each;yield 19;else;super;end;end;end;class C;def method_missing(name,*args);puts name,args.length;if name==:call;23;else;super;end;end;end;puts E.new.find{|x|true};puts [].detect(C.new){false};class S;include Enumerable;def method_missing(name,*args);puts name;super;end;end;begin;S.new.find{true};rescue NoMethodError=>e;puts e.class;end;class D;def method_missing(name,*args);super;end;end;begin;[].find(D.new){false};rescue NoMethodError=>e;puts e.class;end;begin;[false].dig(0,1);rescue TypeError=>e;puts e.message;end;class Dig;def method_missing(name,*args);puts name,args;7;end;end;puts [Dig.new].dig(0,1)
""", "b61c56a4881f18146983cc5312199f05e89f2a69b61aa38798ae57471ccd24db"),
("ensure-memo", """
class E;include Enumerable;def each;begin;yield 1;puts 'tail';rescue Exception;puts 'rescue';ensure;yield 2;puts 'ensure tail';end;puts 'after';end;end;puts E.new.find{|x|puts x;true};class R;include Enumerable;def each;begin;yield 3;ensure;return 17;end;end;end;puts R.new.detect{|x|true};class N;include Enumerable;def each;begin;yield nil;ensure;return 29;end;end;end;puts N.new.find{|x|true}.nil?;class F;include Enumerable;def each;begin;yield false;ensure;return 31;end;end;end;puts F.new.find{|x|true}==false
""", "8dd4698ee46beb63ea3605d3908678b2dba9453ecb71e88f0ae2a055820356e0"),
("controls", """
class E;include Enumerable;def each;begin;yield 1;yield 2;ensure;puts 'each ensure';end;end;end;puts(E.new.find{|x|begin;break 7;ensure;puts 'block ensure';end});def find_return;E.new.find{|x|return 11};17;end;puts find_return;puts catch(:tag){E.new.find{|x|throw :tag,19};23};puts E.new.find{|x|next x==2};count=0;puts E.new.find{|x|count=count+1;redo if count==1;true};puts count;begin;E.new.find{|x|raise 'predicate'};rescue RuntimeError=>e;puts e.message;end;class Bad;include Enumerable;def each;begin;yield 1;ensure;raise 'ensure';end;end;end;begin;Bad.new.find{true};rescue RuntimeError=>e;puts e.message;end;puts E.new.find{|x|true}
""", "760e8aefe3b62f4b6a0426fdd914a806fab9b37dcffc7a828dbe203d42c65df9"),
("reentry-mutation", """
a=[1,2];puts a.find{|x|a<<3 if x==1;x==3};a=[1,2,3];puts a.find{|x|a.clear;true};puts a.length;a=[1,2,3];puts a.find{|x|puts [4,5].find{|y|y==5};x==2};h={1=>2,3=>4};puts h.find{|pair|h.delete(pair[0]);true};h[9]=10;puts h.length;class E;include Enumerable;def each;yield 7;yield 8;end;end;e=E.new;puts e.find{|x|puts e.detect{|y|y==8};x==7}
""", "f2f688603c8475356c3160b03fe57de843b7af58c23ac5f115f330695157c393"),
("enumerators", """
class E;include Enumerable;def each;puts 'each';yield 5;end;end;e=E.new;en=e.find(false);d=e.detect;puts en.class,en.size.nil?,en.each.equal?(en);puts(en.each{|x|true});class E;def each;puts 'new each';yield 9;end;private :each;def detect(x=nil);puts 'detect replacement';yield 13;end;private :detect;end;puts d.size.nil?;puts(d.each{|x|true});puts(en.each{|x|true});copy=en.each(17);puts copy.size.nil?;begin;copy.each{true};rescue ArgumentError=>x;puts x.message;end;[1,2].each{|n|begin;[].find(1,2);rescue ArgumentError=>x;puts x.message;end;begin;[].detect(1,2){true};rescue ArgumentError=>x;puts x.message;end}
""", "08de41443bbb68ff9260332c45d0a927ccfdeff43732cf00507395fec91d95e5"),
("escaped", """
class E;include Enumerable;def each;$saved=->(x){yield x};yield 1;end;end;puts E.new.find{|x|puts x;x==2}.nil?;puts $saved.call(3).nil?;begin;$saved.call(2);rescue LocalJumpError=>e;puts e.message;end;puts E.new.find{|x|true};begin;$saved.call(9);rescue LocalJumpError=>e;puts e.message;end;class B;include Enumerable;def each;$saved=->(){yield 7};end;end;puts(B.new.find{break 13}.nil?);begin;$saved.call;rescue LocalJumpError=>e;puts e.message;end
""", "f7396b79287ae5275cdeed220b9c3d0e0aed1d614f8414b1f87bf8d497e8d2db"),
("dig-super", """
class S;def method_missing(name,*args);super;end;end;begin;[S.new].dig(0,1);rescue TypeError=>e;puts e.message;end;class R;def method_missing(name,*args);raise NoMethodError,'custom';end;end;begin;[R.new].dig(0,1);rescue TypeError=>e;puts e.message;end
""", "825559d92c8b221594a02daf4f54bf217185ea1bda5ea85ced63c36abd4d2418"),
];

[Theory][InlineData(false)][InlineData(true)]
public void FallbackRetainedCallbackHasUncatchableBreakAndManagedCleanup(bool json)
{
 using var output=new StringWriter{NewLine="\n"};var runtime=new RubyInterpreter(output);
 const string source="""
 class E;include Enumerable;def each;$late=->(){yield 9};yield 1;end;end
 class C;def call;begin;$late.call;rescue Exception;puts 'wrong rescue';ensure;puts 'fallback ensure';end;end;end
 begin;E.new.find(C.new){|x|x==9};rescue Exception;puts 'wrong outer rescue';ensure;puts 'outer ensure';end
 """;
 using(var script=runtime.PrepareBytecode(source,useJson:json))
  Assert.Equal("unexpected break",Assert.Throws<RubyExecutionException>(()=>script.Execute()).Message);
 Assert.Equal("fallback ensure\nouter ensure\n",output.ToString());
 using(var script=runtime.PrepareBytecode("begin;$late.call;rescue LocalJumpError=>e;puts e.message;end;puts [2].find{true}",useJson:json))script.Execute();
 Assert.Equal("fallback ensure\nouter ensure\nunexpected break\n2\n",output.ToString());
}
}
