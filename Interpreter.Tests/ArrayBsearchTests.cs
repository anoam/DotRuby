using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using Xunit;
namespace DotRuby.Interpreter.Tests;
public sealed class ArrayBsearchTests
{
 public static IEnumerable<object[]> NativeCases()
 {
  foreach(var json in new[]{false,true})
  foreach(var optimize in new[]{false,true})
  foreach(var exits in new[]{false,true})
  foreach(var c in cases) yield return [c.Name,c.Source,c.Expected,json,optimize,exits];
 }
 [Theory][MemberData(nameof(NativeCases))]
 public void MatchesPinnedNative(string name,string source,string expected,bool json,bool optimize,bool exits)
 {
  Assert.NotEmpty(name);
  using var output=new StringWriter{NewLine="\n"};
  var runtime=new RubyInterpreter(output,optimize?new IdentityOptimizer():null,new RubyInterpreterOptions{OptimizeRootLambdaExits=exits});
  Run(runtime,source,json);
  Assert.Equal(expected,Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
 }
 private static void Run(RubyInterpreter runtime,string source,bool json)
 {using var script=runtime.PrepareBytecode(source,useJson:json);script.Execute();}
 private static readonly (string Name,string Source,string Expected)[] cases=[
("basic", """
a=[1,2,3,4,5,6,7];puts a.bsearch{|v|puts v;v>=4},a.bsearch{|v|v>9}.nil?,a.bsearch{|v|v>=1}
puts a.bsearch{|v|4-v},a.bsearch{|v|v==4 ? 0.0 : (v<4 ? 1.5 : -1.5)},a.bsearch{|v|99999999999999999999999},a.bsearch{|v|-99999999999999999999999},[].bsearch{raise 'empty'}.nil?
puts [[1,2]].bsearch{|x,y|puts x,y;true}
""", "f87e8b5f3f007e0b34817b300c9b869c37b7e3e46a902906260566bfcaefac85"),
("live", """
a=[1,2,3,4,5];puts a.bsearch{|v|puts v;a.clear;true}.nil?,a.length
a=[1,2,3,4,5];puts a.bsearch{|v|puts v;a.replace([8,9]);false}.nil?,a
 a=[1,2,3];puts a.bsearch{|v|puts v;a<<4;a<<5;false}.nil?,a.length
 a=[1,2,3];puts a.bsearch{|v|a[1]=19;0},a
 a=[1,2,3];puts a.bsearch{|v|a.clear;0}.nil?
 a=[1,2,3,4,5];n=0;puts a.bsearch{|v|n=n+1;puts v;n==1 ? true : 1},n
""", "ee6226572c53f047030fb6f2b7c798dee19af097e8706a39ff31bd62a23d044e"),
("controls", """
a=[1,2,3];puts(a.bsearch{|v|break 17});puts a
puts a.bsearch{|v|next v>=2}
n=0;puts a.bsearch{|v|n=n+1;redo if n==1;true},n
def outer;[1,2,3].bsearch{|v|return 23};99;end;puts outer
puts(-> {[1,2,3].bsearch{|v|return 31};99}.call)
begin;a.bsearch{|v|a.clear;raise 'failure'};rescue RuntimeError=>e;puts e.message;ensure;puts 'ensure';end;puts a.length,[7].bsearch{true}
""", "f333f75f71b3541fae604f1b103367a7dd4544431536c57d94672dad932ee66f"),
("errors", """
[Object.new,'str',[],{},:sym].each{|x|begin;[1].bsearch{x};rescue TypeError=>e;puts e.message;end}
begin;[1].bsearch{0.0/0.0};rescue ArgumentError=>e;puts e.message;end
[0,1,2].each{|n|begin;[1].bsearch(1);rescue ArgumentError=>e;puts e.message;end}
begin;[1].bsearch(x:1){raise 'block'};rescue ArgumentError=>e;puts e.message;end
puts [1].bsearch(**{}){true}
""", "20d54f72c5b241218a24d335dcf83387b9c20f0ada8bf11c28a9c3093789ba25"),
("custom", """
class Choice<Numeric
 def initialize(v);@v=v;end
 def <=>(zero);puts zero;@v;end
 private :<=>
end
puts [7].bsearch{Choice.new(0.0)},[7].bsearch{Choice.new(-1.5)},[7].bsearch{Choice.new(1.5)}
class Sign
 def >(n);puts 'gt';false;end
 def <(n);puts 'lt';false;end
 private :>
 private :<
end
puts [7].bsearch{Choice.new(Sign.new)}
class Float;def >(n);puts 'override gt';false;end;def <(n);puts 'override lt';false;end;private :>;private :<;end
puts [7].bsearch{Choice.new(9.5)}
class PlainNumeric<Numeric;end
begin;[1].bsearch{PlainNumeric.new};rescue ArgumentError=>e;puts e.message;end
""", "e264ceb3fffbee738300b9379e1fcc8de891181b4f2cfa92abd1dbc02acfebd8"),
("numeric-v2", """
puts 1<=>2,2<=>1,1<=>1,1<=>1.5,1.5<=>1,1<=>Object.new,1.5<=>Object.new
puts 9007199254740993<=>9007199254740992.0,9007199254740992.0<=>9007199254740993
puts 99999999999999999999999999999999999999<=>1.0,1.0<=>99999999999999999999999999999999999999
puts -1<=>-1.5,-1.5<=>-1,0<=>-0.0
nan=0.0/0.0;inf=1.0/0.0;puts (nan<=>1).nil?,(1<=>nan).nil?,inf<=>99999999999999999999999999999999999999,-inf<=>0
class N<Numeric;end;n=N.new;puts n<=>n,(n<=>N.new).nil?
class Numeric;def ==(o);raise 'eq';end;end;puts n<=>n,(n<=>N.new).nil?
""", "4f9281ba8b3264fccd319bfd2d8eec71cfa30c8eb48fdaf9a922b6a8ed19f122"),
("coerce-v2", """
class Answer
 def <=>(n);puts 'cmp';n;end
 def >(n);puts 'gt';n;end
 private :<=>
 private :>
end
class Coerce
 def coerce(n);puts n.class;[Answer.new,17];end
 private :coerce
end
puts 1<=>Coerce.new,1.5<=>Coerce.new
class Coerce;def coerce(n);nil;end;end;puts (1<=>Coerce.new).nil?,(1.5<=>Coerce.new).nil?
class Coerce;def coerce(n);[1];end;end
begin;1<=>Coerce.new;rescue TypeError=>e;puts e.message;end
class Coerce;def coerce(n);raise 'coerce failure';end;end
begin;1.5<=>Coerce.new;rescue RuntimeError=>e;puts e.message;end
class Infinity;def infinite?;puts 'infinite';1.5;end;private :infinite?;def coerce(n);raise 'coerce';end;end
puts (1.0/0.0)<=>Infinity.new,(-1.0/0.0)<=>Infinity.new
""", "b2372b04d8c9b600a4de75a820e98440d4b842287b3c6346f7094db6e99fcf2d"),
("enumerator", """
a=[1,2,3];e=a.bsearch;puts e.class,e.size.nil?,e.each{|v|v>=2};a.replace([7,8]);puts e.each{true}
e=a.bsearch;class << a;def bsearch;puts 'current';yield 19;end;private :bsearch;end;puts e.each{|v|v+1},e.size.nil?
class Array;def each;raise 'each';end;def length;raise 'len';end;def [](n);raise 'index';end;end
puts [1,2,3].bsearch{|v|v>=2}
""", "aa891fa2dd12759ff3a2f02ef07828141af52e8286d1bff25ceb170ca42c03b8"),
("float-lookup", """
class N<Numeric;def <=>(n);0.0;end;end
class Numeric;def >(n);raise 'ancestor gt';end;def <(n);raise 'ancestor lt';end;end
puts [7].bsearch{N.new}
module FloatSign;def >(n);puts 'prepended gt';false;end;def <(n);puts 'prepended lt';false;end;private :>;private :<;end
class Float;prepend FloatSign;end
puts [7].bsearch{N.new}
""", "4c3f937525a601466701e53ae36b4134f6322e3b8332487ac3ec7ce970f9c24b"),
("cmp-dispatch", """
module Cmp;def <=>(n);puts 'wrapper';super;end;end
class Integer;prepend Cmp;end;class Float;prepend Cmp;end
puts 1<=>2,1.5<=>1,[[1]]<=>[[2]]
class N<Numeric;def <=>(n);puts 'numeric';0;end;private :<=>;end
puts [7].bsearch{N.new}
class Float;def <=>(n);puts 'float override';0;end;private :<=>;end
puts [7].bsearch{1.5}
class Integer;def <=>(n);raise 'small integer bypass';end;end
puts [7].bsearch{0}
begin;1.5<=>1;rescue NoMethodError;puts 'private';end
""", "f80daf490ac0ec61746e4113402c20166550be71f79b3453d5124d98c530ae47"),
("refined-prepend-sign", """
class M5PrependSign < Numeric
 def <=>(x);0.0;end
end
module M5FloatSignWrapper
 def >(x);puts 'prepend-gt';super;end
 def <(x);puts 'prepend-lt';super;end
 private :>
 private :<
end
Float.prepend(M5FloatSignWrapper)
puts [19].bsearch{|x|M5PrependSign.new}
puts 'a'.<=>(M5PrependSign.new)
""", "f43577993be15410b177f31e1e1edde0713ab857e4eb948c33b1e40cedd880f5"),
("refined-float-operators-quiet", """
module M5OperatorWrapper
 def >(x);puts 'wrapper-gt' unless $quiet;super;end
 def <(x);puts 'wrapper-lt' unless $quiet;super;end
 private :>
 private :<
end
Float.prepend(M5OperatorWrapper)
class Float
 def m5_gt(x);self > x;end
 def m5_lt(x);self < x;end
end
[[0.0,0],[0.0,-0.0],[0.5,0],[-0.5,0],[9007199254740992.0,9007199254740993],[-9007199254740992.0,-9007199254740993],[1.0/0.0,184467440737095516160000000],[-1.0/0.0,-184467440737095516160000000],[0.0/0.0,0],[0.0,0.0/0.0]].each do |a,b|
 puts a.m5_gt(b),a.m5_lt(b)
end
class M5OperatorReturn
 def >(x);puts 'returned-private-gt';:greater;end
 def <(x);puts 'returned-private-lt';false;end
 private :>
 private :<
end
class M5OperatorCoerce
 def initialize(a,b);@a=a;@b=b;end
 def coerce(x);puts 'private-operator-coerce';[@a,@b];end
 private :coerce
end
puts 1.0.m5_gt(M5OperatorCoerce.new(M5OperatorReturn.new,7))
puts 1.0.m5_lt(M5OperatorCoerce.new(M5OperatorReturn.new,7))
puts 1.0.m5_gt(M5OperatorCoerce.new(9007199254740993,9007199254740992.0))
puts 1.0.m5_lt(M5OperatorCoerce.new(9007199254740992,9007199254740992.0))
class M5OperatorNilReturn
 def >(x);nil;end
 def <(x);nil;end
end
begin
 1.0.m5_gt(M5OperatorCoerce.new(M5OperatorNilReturn.new,7))
rescue ArgumentError
 puts 'nil-return-ArgumentError'
end
class M5OperatorNilCoerce
 def coerce(x);nil;end
end
begin
 1.0.m5_lt(M5OperatorNilCoerce.new)
rescue ArgumentError
 puts 'nil-coerce-ArgumentError'
end
class M5OperatorBadCoerce
 def coerce(x);[1];end
end
begin
 1.0.m5_gt(M5OperatorBadCoerce.new)
rescue TypeError
 puts 'bad-coerce-TypeError'
end
class M5OperatorRecurse
 def coerce(x);[x,self];end
end
begin
 $quiet=true
 1.0.m5_gt(M5OperatorRecurse.new)
rescue SystemStackError
 puts 'operator-recursion-SystemStackError'
ensure
 $quiet=false
end
puts 1.0.m5_lt(2)
class M5OperatorNumeric < Numeric
 def <=>(x);0.0;end
end
puts [29].bsearch{|x|M5OperatorNumeric.new}
puts 'a'.<=>(M5OperatorNumeric.new)
""", "7fa872455ebab4948bb0ceef95c0e6adacb9d6cf7f29d02e29162a107a935b02"),
("refined-coerce-parser-v2", """
class M5ParseNumeric < Numeric
 def to_f;puts 'receiver-to-f';2.5;end
 private :to_f
end
['1',' 1.25 ','1_2.5','0x1p2','0x1.8p+1','+.5','-0.0','1e999','-1e-999'].each do |s|
 p=M5ParseNumeric.new.coerce(s);puts p[0],p[1]
end
['-0.','',' ','1 tail','1__0','NaN','Infinity','0x','1e','0x1p','1_','_1',"1\x00"].each do |s|
 begin
  M5ParseNumeric.new.coerce(s)
 rescue ArgumentError=>e
  puts e.message
 end
end
class M5WrongFloat < Numeric
 def to_f;1;end
 private :to_f
end
begin
 M5WrongFloat.new.coerce(1)
rescue TypeError=>e
 puts e.message
end
class M5MissingFloat < Numeric;end
begin
 M5MissingFloat.new.coerce(1)
rescue TypeError=>e
 puts e.message
end
class Numeric
 def coerce(x);raise 'masked-numeric-coerce';end
end
module M5CoerceWrapper
 def coerce(x);puts 'coerce-wrapper';super;end
 private :coerce
end
Integer.prepend(M5CoerceWrapper)
Float.prepend(M5CoerceWrapper)
class Integer
 def m5_coerce(x);coerce(x);end
end
class Float
 def m5_coerce(x);coerce(x);end
end
p=1.m5_coerce(2);puts p[0],p[1]
p=1.m5_coerce(1.5);puts p[0],p[1]
p=1.5.m5_coerce(2);puts p[0],p[1]
""", "457cf2f7aca9427bd05e8dc50c2047b05c27b59df562bf375b8c49d714e96349"),
("refined-coerce-defaults", """
class SameNumeric < Numeric;def to_f;raise "same class conversion";end;end
a=SameNumeric.new;b=SameNumeric.new;r=a.coerce(b);puts r[0].equal?(b);puts r[1].equal?(a)
class ToFloatNumeric < Numeric;def to_f;$trace<<1;1.5;end;private :to_f;end
$trace=[];a=ToFloatNumeric.new;r=a.coerce(2);puts r[0];puts r[1];puts $trace
r=9223372036854775808.coerce(1);puts r[0];puts r[1];puts r[0].instance_of?(Integer);puts r[1].instance_of?(Integer)
r=1.coerce(9223372036854775808);puts r[0];puts r[1];puts r[0].instance_of?(Integer);puts r[1].instance_of?(Integer)
r=1.5.coerce(2);puts r[0];puts r[1];puts r[0].instance_of?(Float)
""", "0f129a0f98043ada74a0aee0f3fa9186e93444e21dd3895e7ef2d6e6d5235afd"),
("refined-coerce-owner", """
class Numeric;def coerce(x);raise "masked Numeric coerce";end;end;puts 1.coerce(2)[0];puts 1.5.coerce(2)[0]
""", "d1dfdb2b144688dbf3f1eb7ddf1ed8192343012ef8e25dab14d39497362de04a"),
("refined-comparable", """
class CompareNumeric < Numeric;def <=>(x);0.0;end;private :<=>;end
n=CompareNumeric.new;puts n>0;puts n<0;puts n.kind_of?(Comparable)
class CompareNumeric;def <=>(x);nil;end;end
begin;n>0;rescue ArgumentError=>e;puts e.message;end
class CompareNumeric;def <=>(x);1;end;end
puts n>0;puts n<0
class ComparableOnly;include Comparable;def <=>(x);-1;end;private :<=>;end
n=ComparableOnly.new;puts n>0;puts n<0
""", "7c3abcd05649ca384fd1909119dc55c45c2531b9eb6b5143ffd2dd8610ca175b"),
("refined-integer-relations", """
inf=1.0/0.0;nan=0.0/0.0
[-9223372036854775809,-9007199254740993,-1,0,1,9007199254740993,9223372036854775809].each do |a|
 [-inf,-9007199254740992.0,-0.0,0.0,1.5,9007199254740992.0,inf,nan,-9223372036854775809,9223372036854775809].each do |b|
  puts a>b;puts a<b
 end
end
class IntegerRelationTarget;def >(x);71;end;def <(x);72;end;private :>;private :<;end
class IntegerRelationOperand;def coerce(x);[IntegerRelationTarget.new,self];end;private :coerce;end
puts 1>IntegerRelationOperand.new;puts 9223372036854775808<IntegerRelationOperand.new
begin;1>Object.new;rescue ArgumentError=>e;puts e.message;end
begin;1.>;rescue ArgumentError=>e;puts e.message;end
begin;1.<(1,2);rescue ArgumentError=>e;puts e.message;end
""", "5a7b0f7c498e26d835c1d04ebac948a8d0c1f0384c215bb93385301de54b14d4"),
("refined-strict-strings", """
["1.5","  1.5  ","1_0.5","0x1.8p+2","0x10","-0.0","1e309","1.5x","NaN","Infinity","","  ","1__2","0x","1e"].each do |s|
 begin;r=1.0.coerce(s);puts r[0];rescue ArgumentError=>e;puts e.message;end
end
begin;1.coerce(nil);rescue TypeError=>e;puts e.message;end
begin;1.0.coerce(true);rescue TypeError=>e;puts e.message;end
""", "03b6a0680ec902f600e9964de6d336696390a8f564c46db5318d070dc5ac46bd"),
("refined-scope-oracles", """
class F<Numeric
 def to_f;puts 'to_f';1.5;end
 private :to_f
end
class Sign<Numeric
 def <=>(n);puts 'sign';0;end
 private :<=>
end
class N<Numeric
 def <=>(n);Sign.new;end
 private :<=>
end
puts [19].bsearch{N.new}
puts 1<=>F.new,1.5<=>F.new
begin;puts 1<=>Numeric.new;rescue TypeError=>e;puts e.message;end
class BadF<Numeric;def to_f;1;end;end
begin;1<=>BadF.new;rescue TypeError=>e;puts e.message;end
class F;def to_f;raise 'conversion';end;end
begin;1<=>F.new;rescue RuntimeError=>e;puts e.message;end
class Same<Numeric;end;a=Same.new;b=Same.new;p=a.coerce(b);puts p[0].equal?(b),p[1].equal?(a)
module C;def coerce(n);puts 'wrapper';super;end;end
class Numeric;prepend C;end
begin;1<=>Numeric.new;rescue TypeError=>e;puts e.message;end
class Float;prepend C;end
puts 1.5.coerce(2),1.5.coerce('2.5')
[true,false,nil,:x,Object.new].each{|v|begin;1.5.coerce(v);rescue TypeError=>e;puts e.message;end}
[' 2.5 ','1_000.5','0x1.fp+2','bad','1x','1__2','1\x00'].each{|v|begin;puts 1.5.coerce(v);rescue ArgumentError=>e;puts e.message;end}
class CoercedOp;def coerce(n);[9007199254740993,9007199254740992.0];end;private :coerce;end
puts 1.0>CoercedOp.new,1.0<CoercedOp.new
""", "b6e2327e06c8d9181afa0b43a69a1c3330a4fcb16c3b3246c37a8960bf890856"),
("refined-infinite", """
puts Numeric.new.infinite?.nil?,1.infinite?.nil?,999999999999999999999999.infinite?.nil?,1.5.infinite?.nil?
puts (1.0/0.0).infinite?,(-1.0/0.0).infinite?,(0.0/0.0).infinite?.nil?
puts (1.0/0.0).<=>(Numeric.new)
class InfN<Numeric;def to_f;raise 'to_f';end;end
puts (-1.0/0.0).<=>(InfN.new)
class InfSign<Numeric;def <=>(x);(1.0/0.0).<=>(Numeric.new);end;end
puts [61].bsearch{InfSign.new}.nil?
module IW;def infinite?;puts 'wrapped';super;end;private :infinite?;end
class Float;prepend IW;def check_infinity;infinite?;end;end
puts (1.0/0.0).check_infinity,1.5.check_infinity.nil?
class Numeric;def infinite?;raise 'ancestor';end;end
puts (1.0/0.0).check_infinity
begin;Numeric.new.infinite?(1);rescue ArgumentError=>e;puts e.message;rescue RuntimeError=>e;puts e.message;end
""", "cfb3780b3c0a984ac11793b8181b993cfcc9c18376e8ad3b1efbf183114145ba"),
("refined-kernel-comparable", """
class M5KernelSign
 include Comparable
 def ==(x);puts 'sign-eq';true;end
end
class M5KernelResult < Numeric
 def <=>(x);M5KernelSign.new;end
end
puts [67].bsearch{M5KernelResult.new}
puts 'a'.<=>(M5KernelResult.new)
class M5KernelSign
 def <=>(x);puts 'sign-super-cmp';super;end
 private :<=>
end
puts [71].bsearch{M5KernelResult.new}
puts 'a'.<=>(M5KernelResult.new)
""", "541b8edbd9ade981abc60f46cb815f8570639d5de5bb337acdf40e19d72429ff"),
("refined-coerce-classof", """
class M5ClassOf < Numeric
 def to_f;puts 'classof-private-float';2.5;end
 private :to_f
end
a=M5ClassOf.new;b=M5ClassOf.new
p=a.coerce(b);puts p[0].equal?(b),p[1].equal?(a)
class << a;end
p=a.coerce(b);puts p[0],p[1]
p=a.coerce(a);puts p[0].equal?(a),p[1].equal?(a)
""", "5bc9868f1fd26cf92e1dd4b86470d8160ae206a4f24a8f66705876b35576ff60"),
("refined-special-float", """
class NilClass;def to_f;raise 'nil callback';end;end
class TrueClass;def to_f;raise 'true callback';end;end
class FalseClass;def to_f;raise 'false callback';end;end
[nil,true,false].each{|v|begin;1.5.coerce(v);rescue TypeError=>e;puts e.message;end}
class Symbol;def to_f;puts 'symbol callback';2.5;end;end
puts 1.5.coerce(:x)
""", "695d330225c430caacfe623d2496924c58a9587c7ab90b5fe284ee8d1937e1f1"),
("coerce-defaults", """
class Pair
 def initialize(a,b);@a=a;@b=b;end
 def coerce(n);[@a,@b];end
 private :coerce
end
a=Object.new
puts 1<=>Pair.new(a,a),(1<=>Pair.new(a,Object.new)).nil?
puts 1.5<=>Pair.new(:a,:b),1<=>Pair.new(Array,Object)
class << a;def <=>(n);puts 'own';17;end;private :<=>;end
puts 1<=>Pair.new(a,a)
module C;def <=>(n);puts 'symbol';17;end;end
class Symbol;prepend C;end
puts 1.5<=>Pair.new(:a,:b)
""", "d7b9bf232e2db987a49f548592acd9856822e46ae1afced2beaadb2d27789b9d"),
];
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadOnlyNominalSubclassFrozenAndBorrowedLogicalStorage(bool json, bool optimize)
    {
        var runtime = new RubyInterpreter(TextWriter.Null, optimize ? new IdentityOptimizer() : null);
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", Flags)!.GetValue(runtime)!;
        Run(runtime, "$a=[7,9];$a<<99;$a.pop;class Child<Array;end;$child=Child", json);
        var original = Reference(globals["$a"]!); var type = original.GetType();
        var buffer = type.GetField("buffer", Flags)!;
        var backing = (Array)buffer.GetValue(original)!;
        var slots = backing.Cast<object>().ToArray();
        foreach (var subclass in new[] { false, true })
        foreach (var frozen in new[] { false, true })
        foreach (var borrowed in new[] { false, true })
        {
            var source = type.GetConstructors(Flags | BindingFlags.Public).Single().Invoke([
                subclass ? Reference(globals["$child"]!) : type.GetProperty("Class")!.GetValue(original), backing]);
            type.GetField("ownsBuffer", Flags)!.SetValue(source, !borrowed);
            type.GetProperty("Count")!.SetValue(source, 2);
            globals["$a"] = globals["$a"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [source]);
            Run(runtime, "class << $a;def tag;@tag;end;def seed;@tag=17;end;def marker;19;end;end;$a.seed", json);
            type.GetProperty("IsFrozen", Flags)!.SetValue(source, frozen);
            var state = type.GetFields(Flags).ToDictionary(f => f.Name, f => f.GetValue(source));
            Run(runtime, """
                raise 'logical' unless $a.bsearch{true}==7 && $a.bsearch{0}==9 && $a.length==2
                raise 'nil' unless $a.bsearch{false}.nil?
                raise 'source metadata' unless $a.tag==17 && $a.marker==19
                raise 'enumerator' unless $a.bsearch.size.nil?
                """, json);
            Assert.Same(backing, buffer.GetValue(source));
            Assert.Equal(slots, backing.Cast<object>().ToArray());
            foreach (var f in type.GetFields(Flags)) Assert.Equal(state[f.Name], f.GetValue(source));
        }
    }

 private const BindingFlags Flags=BindingFlags.Instance|BindingFlags.NonPublic;
 private static object Reference(object value)=>value.GetType().GetProperty("Reference")!.GetValue(value)!;
 private sealed class IdentityOptimizer:IPlanOptimizer
 {public int ContractVersion=>IPlanOptimizer.CurrentContractVersion;public ExecutionPlan Optimize(ExecutionPlan plan)=>plan;}
}
