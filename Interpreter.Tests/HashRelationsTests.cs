using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class HashRelationsTests
{
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["basic",basic,"a40affa52a0abed2dc26c3518d6eaad606daccfed8883412bbf0d792673c5cfe",json,optimize,exits];
            yield return ["conversion",conversion,"3631cc252d646c8cddcc03ec0617f41cc8b4e3cb84611d906cdff0f1e469f66f",json,optimize,exits];
            yield return ["values",values,"9f251aa6df86110c538eb27778a5bcf77219d5db345b116cf3fb7e7abd044300",json,optimize,exits];
            yield return ["mutation",mutation,"5433cacccd8030fb9d5f3470177a5d4916a3a580f3653dd8a0b5f4232320b81b",json,optimize,exits];
            yield return ["direction",direction,"0cb185d791e849fcc3e8971b9c9e501c5ea514d443a2f0ed97d1d3c588a48de9",json,optimize,exits];
            yield return ["modes",modes,"0ead49b445782f724034e60d88ea90b1e1653a18d8e99fe4a60ab7eb9e21fc90",json,optimize,exits];
            yield return ["recursion",recursion,"090752089c0192de4e4652856da6de65474a7dfc805e47c8d631740958955d46",json,optimize,exits];
            yield return ["bypass",bypass,"60d73bc8fe93d17b5d34b1bee3045e87394dca542396e07bef8abf49b2287be1",json,optimize,exits];
            yield return ["dispatch",dispatch,"2040e4078e3bb86d3a267d8b95bfe0f6e75601126986dd6d73d34e4ca149c23c",json,optimize,exits];
            yield return ["control",control,"96beb072a00fa891f55667c242ab99c9242e97c8b3f63fcebe332c7709f21aef",json,optimize,exits];
        }
    }
    [Theory][MemberData(nameof(NativeCases))]
    public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
    {
        Assert.NotEmpty(name);
        using var output=new StringWriter{NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,
            new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
        using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();
        Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }
    private sealed class IdentityOptimizer:IPlanOptimizer
    {
        public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;
    }
    private const string basic="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
[{}, {a:1}, {a:1,b:nil}, {a:1,b:false}, {z:1}].each do |a|;[{}, {a:1}, {a:1,b:nil}, {a:1,b:false}, {z:1}].each do |b|;4.times{|n|puts rel(a,b,n)};end;end
h={a:1};puts h<=h,h<h,h>=h,h>h
h={};40.times{|i|h[i]=i};h.delete(0);puts h<={1=>1},h>={1=>1},h>{1=>1}
"""+"\n";
    private const string conversion="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
class Conv;def initialize(h);@h=h;end;def to_hash;puts 'convert';@h;end;private :to_hash;end
4.times do |n|;puts rel({},Conv.new({}),n);[nil,false,true,1,[],Object.new].each do |v|;begin;rel({},v,n);rescue TypeError=>e;puts e.message;end;end;[nil,false,1,[]].each do |v|;begin;rel({},Conv.new(v),n);rescue TypeError=>e;puts e.message;end;end;end
class Change;def to_hash;$h[:a]=1;{a:1};end;end
4.times{|n|$h={};puts rel($h,Change.new,n),$h.length}
class Fail;def to_hash;raise 'conversion';end;end
4.times{|n|begin;rel({},Fail.new,n);rescue RuntimeError=>e;puts e.message;end}
"""+"\n";
    private const string values="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
class Value;def initialize(r);@r=r;end;def ==(o);puts 'subset',o;@r;end;private :==;end
[true,false,nil,0].each do |r|;puts({a:Value.new(r)}<={a:17});puts({a:Value.new(r)}<{a:17,b:2});puts({a:17}>={a:Value.new(r)});puts({a:17,b:2}>{a:Value.new(r)});end
class Bomb;def ==(o);raise 'value';end;end
v=Bomb.new;puts({a:v}<={a:v});puts({a:v,b:2}>={a:v})
puts({a:[1,[2]]}<={a:[1,[2]]});puts({a:[1,[3]]}<={a:[1,[2]]})
class Left;def ==(o);puts 'L';true;end;end
class Right;def ==(o);puts 'R';false;end;end
puts({a:Left.new}<={a:Right.new});puts({a:Left.new}>={a:Right.new})
"""+"\n";
    private const string mutation="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
class Mutate;def initialize(action);@action=action;end;def ==(o);puts @action;if @action=='clear';$s.clear;elsif @action=='delete';$s.delete(:b);elsif @action=='update';$s[:b]=23;$t[:b]=23;elsif @action=='targetclear';$t.clear;elsif @action=='targetinsert';$t[:new]=29;elsif @action=='insert';$s[:new]=31;elsif @action=='rehash';$s.rehash;elsif @action=='replace';$s.replace({});elsif @action=='error';$s.clear;raise 'callback';end;true;end;end
4.times do |n|;['clear','delete','update','targetclear','targetinsert','insert','rehash','replace','error'].each do |action|;$s={a:Mutate.new(action),b:2};$t={a:0,b:2};if n==1||n==3;$t[:extra]=3;end;begin;if n<2;puts rel($s,$t,n);else;puts rel($t,$s,n);end;rescue RuntimeError=>e;puts e.message;end;puts $s.length,$t.length;$s[:after]=37;end;end
"""+"\n";
    private const string direction="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
class Eq;def ==(o);puts 'eq';$s[:a]=99;$t[:a]=88;true;end;end
4.times{|n|$s={a:Eq.new};$t={a:0};if n==1||n==3;$t[:extra]=1;end;if n<2;puts rel($s,$t,n);else;puts rel($t,$s,n);end;puts $s[:a],$t[:a]}
class Late;def ==(o);raise 'old';end;end
class First;def ==(o);class << $late;def ==(o);puts 'late';true;end;end;true;end;end
$late=Late.new;puts({a:First.new,b:$late}<={a:0,b:0})
class Gate;def ==(o);raise 'gate';end;end
puts({a:Gate.new,b:1}<={a:0});puts({a:Gate.new}<{a:0});puts({a:0}>={a:Gate.new,b:1});puts({a:0}>{a:Gate.new})
"""+"\n";
    private const string modes="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
s='same';t='same';a={s=>1};b={}.compare_by_identity;b[t]=1;puts a<=b,b<=a,a>=b,b>=a
k=a.keys[0];b.clear;b[k]=1;puts a<=b,b<=a,a>=b,b>=a,a<b,b<a
c={'same'=>1};c.compare_by_identity;puts a<=c,c<=a,a>=c,c>=a
x=Object.new;a={x=>false};b={}.compare_by_identity;b[x]=false;puts a<=b,b<=a,a>=b,b>=a
puts({}.compare_by_identity<={});puts({}>={}.compare_by_identity)
"""+"\n";
    private const string recursion="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
a={};b={};a[:self]=a;b[:self]=b;puts a<=b,a>=b;a[:x]=1;b[:x]=2;puts a<=b,a>=b;a.delete(:x);b.delete(:x);puts a<=b
x=[];y=[];a={x:x};b={x:y};x<<a;y<<b;puts a<=b,b>=a;x<<1;y<<2;puts a<=b,b>=a
class Boom;def ==(o);raise 'boom';end;end
a={a:Boom.new};b={a:0};begin;puts a<=b;rescue RuntimeError=>e;puts e.message;end;a[:a]=1;b[:a]=1;puts a<=b
"""+"\n";
    private const string bypass="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
a=Hash.new{|h,k|raise 'default'};b=Hash.new{|h,k|raise 'default'};a[:x]=nil;b[:x]=nil
[a,b].each do |h|;class << h;def each;raise 'each';end;def each_pair;raise 'pair';end;def [](k);raise 'get';end;def default(*a);raise 'default';end;def size;raise 'size';end;def length;raise 'length';end;def empty?;raise 'empty';end;def keys;raise 'keys';end;def to_hash;raise 'convert';end;def compare_by_identity?;raise 'mode';end;def ==(o);raise 'public equals';end;end;end
puts a<=b,a>=b,a<b,a>b
puts a.<=(b){raise 'block'},a.<(b){raise 'block'},a.>=(b){raise 'block'},a.>(b){raise 'block'}
b.clear;b[:z]=nil;puts a<=b,a>=b
"""+"\n";
    private const string dispatch="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
4.times{|n|begin;if n==0;{}.<=;elsif n==1;{}.<;elsif n==2;{}.>=;else;{}.>;end;rescue ArgumentError=>e;puts e.message;end;begin;if n==0;{}.<=(1,2);elsif n==1;{}.<(1,2);elsif n==2;{}.>=(1,2);else;{}.>(1,2);end;rescue ArgumentError=>e;puts e.message;end}
puts({a:1}.<=(a:1));puts({a:1}.<(a:1,b:2));puts({a:1}.>=(a:1));puts({a:1,b:2}.>(a:1))
h={a:1};class << h;def <=(o);puts 'le';super;end;def <(o);puts 'lt';super;end;def >=(o);puts 'ge';super;end;def >(o);puts 'gt';super;end;end
puts h<={a:1},h<{a:1,b:2},h>={a:1},h>{}
class << h;private :<=;end;begin;puts h<={a:1};rescue NoMethodError;puts 'private';end;puts h<{a:1,b:2},h>={a:1},h>{}
"""+"\n";
    private const string control="""
def rel(a,b,n);if n==0;a<=b;elsif n==1;a<b;elsif n==2;a>=b;else;a>b;end;end
class Stop;def ==(o);yield if false;raise 'stop';end;end
h={a:Stop.new};begin;h<={a:1};rescue RuntimeError=>e;puts e.message;end;h[:new]=3;puts h.length
class Returner;def ==(o);return true;end;end
puts({a:Returner.new}<{a:1,b:2})
h={};35.times{|i|h[i]=i};j={};35.times{|i|j[i]=i};puts h<=j,h>=j,h<j,h>j;h.delete(0);puts h<j,j>h
"""+"\n";
}
