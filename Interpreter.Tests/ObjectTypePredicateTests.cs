using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ObjectTypePredicateTests
{
    [Theory][InlineData(false,false)][InlineData(false,true)][InlineData(true,false)][InlineData(true,true)]
    public void PreparedCallsObserveLaterEmbeddingsAndIndependentNames(bool json,bool optimize)
    {
        using var output=new StringWriter{NewLine="\n"};
        var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null);
        void Run(string source){using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
        Run("module Extra;end;module Outer;end;class Later;include Outer;end;$a=Later.new");
        using var prepared=runtime.PrepareBytecode("puts $a.instance_of?(Later),$a.kind_of?(Extra),$a.is_a?(Extra)",useJson:json);
        prepared.Execute();
        Run("module Outer;include Extra;end");prepared.Execute();
        Run("module Kernel;def kind_of?(c);23;end;end");prepared.Execute();
        Run("class Later;def kind_of?(c);super;end;end");prepared.Execute();
        Run("class<<$a;private :kind_of?;end");
        Assert.Throws<RubyRaisedException>(()=>prepared.Execute());
        Assert.Equal("true\nfalse\nfalse\ntrue\ntrue\ntrue\ntrue\n23\ntrue\ntrue\n23\ntrue\n",output.ToString());
    }
    [Theory][InlineData(false)][InlineData(true)]
    public void CanonicalBooleansAndOrdinaryObjectsStayWithoutEigenclass(bool json)
    {
        var runtime=new RubyInterpreter(TextWriter.Null);
        using var script=runtime.PrepareBytecode("$a=Object.new;$t=true;$f=false;$i=$a.instance_of?(Object);$k=$a.kind_of?(Kernel);$a1=$a.is_a?(Object);$i0=$a.instance_of?(Kernel);$k0=$a.kind_of?(String);$a0=$a.is_a?(Integer)",useJson:json);
        script.Execute();
        var globals=(System.Collections.IDictionary)typeof(RubyInterpreter).GetField("globals",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(runtime)!;
        object Reference(string key){var value=globals[key]!;return value.GetType().GetProperty("Reference")!.GetValue(value)!;}
        foreach(var name in new[]{"$i","$k","$a1"})Assert.Same(Reference("$t"),Reference(name));
        foreach(var name in new[]{"$i0","$k0","$a0"})Assert.Same(Reference("$f"),Reference(name));
        Assert.Null(typeof(RubyObject).GetField("singletonClass",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.GetValue(Reference("$a")));
    }
    public static IEnumerable<object[]> NativeCases()
    {
        foreach(var json in new[]{false,true})
        foreach(var optimize in new[]{false,true})
        foreach(var exits in new[]{false,true})
        {
            yield return ["values",values,"76210c63d7f4ace04bd95726730a80aa60393c3676a4a0ca95e081176a0e44d7",json,optimize,exits];
            yield return ["singleton",singleton,"79f6e5a0809de9c94904a246e6647f7af8ccfaa0687e7c8b01e7d019323d30d5",json,optimize,exits];
            yield return ["late",late,"9ea701bfd188161ff861b7f2517ccd2fe1c111f570a86352540350b7b046f9d9",json,optimize,exits];
            yield return ["bare",bare,"db500bc5aa409d29f07ec673cf4aac4d178e7694b4a38d5707a44bdf4b2b99ac",json,optimize,exits];
            yield return ["arguments",arguments,"2c3fbc996d94154f22479fb3a83bdd0422edb7d1ec95254aaf44ead1542300c2",json,optimize,exits];
            yield return ["bypass",bypass,"5e2521bfc7d325a3ab2036467226ef9d9e8f4c3f299afc4f8331cbff7a6170ca",json,optimize,exits];
            yield return ["dispatch",dispatch,"2d61bf69e30e7945b32aa8e9aa6b406d228d23314445b831595eb1f709969330",json,optimize,exits];
            yield return ["effects",effects,"4769f5f4ea046a807be54df598b969f978198fa419284aa98dc97ac3db4254c8",json,optimize,exits];
            yield return ["internal",@internal,"2040eb70a1c4eba77c2c8b11b9785ae39ba76aa028be03db1028a78410be4085",json,optimize,exits];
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
    private const string values="""
module Marker;end
class Parent;include Marker;end
class Child<Parent;end
a=Child.new
puts a.instance_of?(Child),a.instance_of?(Parent),a.instance_of?(Marker)
puts a.kind_of?(Child),a.kind_of?(Parent),a.kind_of?(Marker),a.is_a?(Object),a.is_a?(Kernel)
puts 1.instance_of?(Integer),999999999999999999999999.instance_of?(Integer),1.kind_of?(Numeric)
puts nil.instance_of?(NilClass),false.instance_of?(FalseClass),true.instance_of?(TrueClass)
puts 1.5.instance_of?(Float),:a.instance_of?(Symbol),'a'.instance_of?(String),[].instance_of?(Array),{}.instance_of?(Hash)
puts Child.instance_of?(Class),Marker.instance_of?(Module),Child.kind_of?(Module),Marker.is_a?(Object)
"""+"\n";
    private const string singleton="""
module Extra;end
class Parent;end
class Child<Parent;end
a=Child.new
s=class<<a;include Extra;self;end
puts a.instance_of?(Child),a.instance_of?(s),a.kind_of?(s),a.is_a?(s),a.kind_of?(Extra)
puts Child.instance_of?(Class),Child.kind_of?(class<<Parent;self;end),Child.instance_of?(class<<Child;self;end)
puts s.instance_of?(Class),s.kind_of?(Module)
"""+"\n";
    private const string late="""
module Inner;end
module Outer;end
class Parent;include Outer;end
class Child<Parent;end
a=Child.new
puts a.kind_of?(Inner),a.is_a?(Inner),a.instance_of?(Inner)
module Outer;include Inner;end
puts a.kind_of?(Inner),a.is_a?(Inner),a.instance_of?(Inner)
module Prep;end
module Inner;prepend Prep;end
puts a.kind_of?(Prep),a.is_a?(Prep),a.instance_of?(Prep)
"""+"\n";
    private const string bare="""
class Bare<BasicObject;end
a=Bare.new
begin;a.instance_of?(Bare);rescue NoMethodError;puts 'bare instance';end
begin;a.kind_of?(Bare);rescue NoMethodError;puts 'bare kind';end
begin;a.is_a?(Bare);rescue NoMethodError;puts 'bare is_a';end
class Bare;include ::Kernel;end
puts a.instance_of?(Bare),a.kind_of?(BasicObject),a.is_a?(Kernel),a.is_a?(Object)
class Hidden;private :instance_of?;private :kind_of?;private :is_a?
def check;puts instance_of?(Hidden),kind_of?(Object),is_a?(Kernel);end;end
h=Hidden.new;h.check
begin;h.kind_of?(Hidden);rescue NoMethodError;puts 'private';end
"""+"\n";
    private const string arguments="""
a=Object.new
puts a.instance_of?(Object) {raise 'ignored'},a.kind_of?(Object) {break 8},a.is_a?(Object) {raise 'ignored'}
puts a.instance_of?(Object,**{}),a.kind_of?(Object,**{}),a.is_a?(Object,**{})
begin;a.instance_of?;rescue ArgumentError=>e;puts e.message;end
begin;a.kind_of?(Object,Object);rescue ArgumentError=>e;puts e.message;end
begin;a.is_a?(Object,x:1);rescue ArgumentError=>e;puts e.message;end
begin;a.instance_of?(x:1);rescue TypeError=>e;puts e.message;end
begin;a.kind_of?(nil);rescue TypeError=>e;puts e.message;end
begin;a.is_a?(1);rescue TypeError=>e;puts e.message;end
begin;a.instance_of?(false);rescue TypeError=>e;puts e.message;end
"""+"\n";
    private const string bypass="""
class Poison
def to_class;raise 'conversion';end
def to_module;raise 'conversion';end
def ===(a);raise 'case';end
def class;raise 'class';end
def ancestors;raise 'ancestors';end
end
p=Poison.new
puts p.instance_of?(Poison),p.kind_of?(Object),p.is_a?(Kernel)
begin;p.instance_of?(p);rescue TypeError=>e;puts e.message;end
begin;p.kind_of?(p);rescue TypeError=>e;puts e.message;end
begin;p.is_a?(p);rescue TypeError=>e;puts e.message;end
class<<Poison;def ===(a);raise 'case class';end;def ancestors;raise 'ancestors class';end;end
puts p.instance_of?(Poison),p.kind_of?(Poison),p.is_a?(Poison)
"""+"\n";
    private const string dispatch="""
class Custom
def instance_of?(c);puts 'instance';super;end
def kind_of?(c);puts 'kind';super;end
def is_a?(c);puts 'is_a';super;end
end
a=Custom.new
class<<a;def kind_of?(c);puts 'singleton';super;end;end
puts a.instance_of?(Custom),a.kind_of?(Object),a.is_a?(Object) {raise 'ignored'}
module Kernel;def kind_of?(c);23;end;end
puts Object.new.kind_of?(Object),Object.new.is_a?(Object),Object.new.instance_of?(Object)
module Kernel;def is_a?(c);24;end;end
puts Object.new.kind_of?(Object),Object.new.is_a?(Object),Object.new.instance_of?(Object)
"""+"\n";
    private const string effects="""
def arg;puts 'arg';Object;end
a=Object.new
puts a.instance_of?(arg) {puts 'block'},a.kind_of?(arg) {puts 'block'},a.is_a?(arg) {puts 'block'}
begin;a.kind_of?(arg,arg) {raise 'block'};rescue ArgumentError=>e;puts e.message;end
class Forward;def instance_of?(*args);super;end;def kind_of?(*args);super;end;def is_a?(*args);super;end;end
puts Forward.new.instance_of?(Forward) {raise 'ignored'},Forward.new.kind_of?(Object) {raise 'ignored'},Forward.new.is_a?(Kernel) {raise 'ignored'}
"""+"\n";
    private const string @internal="""
module Kernel
def instance_of?(c);raise 'instance override';end
def kind_of?(c);raise 'kind override';end
def is_a?(c);raise 'is_a override';end
end
puts 1+2,[1,nil].compact.length,{a:1}=={a:1},'x'.class==String
begin;raise TypeError,'caught';rescue StandardError=>e;puts e.message;end
case 1;when Integer;puts 'integer case';end
"""+"\n";
}
