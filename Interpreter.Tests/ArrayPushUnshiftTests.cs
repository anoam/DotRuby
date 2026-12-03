using System.Collections;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArrayPushUnshiftTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Matrix(bool json, bool optimize)
    {
        const string source = """
            def report(a)
             puts a.length
             a.each {|x| if x.class==Array; puts 'array',x.length;elsif x==nil;puts 'nil';else;puts x.class,x;end}
            end
            [[],[nil],[1,2,3]].each do |seed|
             a=[];seed.each {|v|a << v};b=a
             report(a.push);report(a.unshift)
             report(a.push(4,nil,false,[5,6]));report(a.unshift('a','b',[7]))
             puts b==a
             a.push {raise 'block called'};a.unshift {raise 'block called'}
             a.push('x').unshift('y');report(a)
            end
            class NoConvert
             def to_ary;raise 'to_ary called';end
             def to_a;raise 'to_a called';end
             def to_int;raise 'to_int called';end
            end
            x=NoConvert.new;a=[];a.push(x);a.unshift(x);puts a.length,a[0].class,a[1].class
            s='q';a=[s];a.push(s);a.unshift(s);a[0] << '!';puts a[1],a[2]
            a=[];a.push(a);a.unshift(a);puts a.length,a[0].length,a[1].length
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal("5f5a90030d11b7e547924b86db8dc95674d7b65a45baec31fe1e28dc7fb9fb8d", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Dispatch(bool json, bool optimize)
    {
        const string source = """
            a=[3]
            class << a
             def length;raise 'length called';end
             def size;raise 'size called';end
             def each;raise 'each called';end
             def to_ary;raise 'to_ary called';end
             def <<(x);raise 'append called';end
             def first;raise 'first called';end
             def last;raise 'last called';end
            end
            puts a.push(4,5)==[3,4,5],a.unshift(1,2)==[1,2,3,4,5]
            class << a;def push(*args);71;end;end
            puts a.push,a.unshift(0)==[0,1,2,3,4,5]
            class Array;def push(*args);72;end;end
            puts [].push,[].unshift(8)==[8]
            class Array;private :push;end
            begin;[].push;rescue NoMethodError;puts 'private push';end
            puts [].unshift(9)==[9]
            class Array;def unshift(*args);73;end;end
            puts [].unshift
            class Array;private :unshift;end
            begin;[].unshift;rescue NoMethodError;puts 'private unshift';end
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal("e044ab952d702ff4672203e4b46f4da850fcdaa1a1fee339f0e27e83417cbf62", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void Evaluation(bool json, bool optimize)
    {
        const string source = """
            def value(n);puts n;$a << n;n;end
            $a=[0];puts $a.push(value(1),value(2))==[0,1,2,1,2]
            $a=[0];puts $a.unshift(value(1),value(2))==[1,2,0,1,2]
            a=[];i=0;a.push(1,2);a.each {|v|puts v;if i==0;a.unshift(0);a.push(3);end;i=i+1};puts a==[0,1,2,3]
            """;
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        using var code = runtime.PrepareBytecode(source, useJson: json);
        code.Execute();
        Assert.Equal("2b1f72d90099dc7c1174a0fcb81dba0d874137c1e3b486e98497b30e7e6e24a2", Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(output.ToString()))).ToLowerInvariant());
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveLateIndependentLookupAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[];$b=[]");
        using var query = runtime.PrepareBytecode("puts $a.push(1)==[1],$b.unshift(2)==[2]", useJson: json);
        query.Execute(); Assert.Equal("true\ntrue\n", output.ToString()); output.GetStringBuilder().Clear();
        Run("class Array;def push(*args);11;end;def unshift(*args);12;end;end");
        query.Execute(); Assert.Equal("false\nfalse\n", output.ToString()); output.GetStringBuilder().Clear();
        using var visibility = runtime.PrepareBytecode("begin;$b.push;rescue NoMethodError;puts 'private push';end;begin;$b.unshift;rescue NoMethodError;puts 'private unshift';end", useJson: json);
        Run("class << $a;def push(*args);21;end;def unshift(*args);22;end;end;class Array;private :push;private :unshift;end");
        visibility.Execute(); Run("puts $a.push,$a.unshift");
        Assert.Equal("private push\nprivate unshift\n21\n22\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BorrowedStorageDetachesAndRetainsShallowValuesMetadataAndSpareSlots(bool json)
    {
        var runtime = new RubyInterpreter(TextWriter.Null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class PushSub < Array;end;$subclass=PushSub;$element='x';$seed=[$element,nil,false]");
        var type = Reference(globals["$seed"]!).GetType();
        var bufferField = type.GetField("buffer", BindingFlags.Instance|BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(Reference(globals["$seed"]!))!;
        var originalSlots = borrowed.Cast<object>().ToArray();
        foreach (var action in new[]{"$a.push($element,nil,false)", "$a.unshift($element,nil,false)", "$a << $element", "$a.delete(nil)"})
        {
            var array = (RubyObject)type.GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$subclass"]!), borrowed]);
            globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[array]);
            Run("class << $a;def marker;@marker;end;def seed;@marker=7;end;end;$a.seed");
            var fields = typeof(RubyObject).GetFields(BindingFlags.Instance|BindingFlags.NonPublic);
            var metadata = fields.Select(f=>f.GetValue(array)).ToArray();
            Run("$result=$a.push;$result2=$a.unshift;raise 'identity' if $result.class!=PushSub || $result2.class!=PushSub");
            Assert.Same(array, Reference(globals["$result"]!)); Assert.Same(array, Reference(globals["$result2"]!)); Assert.Same(borrowed, bufferField.GetValue(array));
            Run(action);
            Assert.NotSame(borrowed, bufferField.GetValue(array)); Assert.Equal(originalSlots, borrowed.Cast<object>().ToArray());
            Assert.Equal(metadata, fields.Select(f=>f.GetValue(array)).ToArray());
            Run("raise 'metadata' if $a.class!=PushSub || $a.marker!=7");
        }
        Run("$a=[];$a.push($a,$element,nil);$a.delete(nil);$a.unshift(false,nil);$a.push($element);raise 'logical' if $a.length!=5 || $a[0]!=false || $a[1]!=nil || $a[3]!='x' || $a[4]!='x';$a[4] << '!';raise 'shallow' if $element!='x!';$a.delete(nil)");
        var spare = (Array)bufferField.GetValue(Reference(globals["$a"]!))!;
        var count = (int)type.GetProperty("Count")!.GetValue(Reference(globals["$a"]!))!;
        for (var i=count;i<spare.Length;i++) Assert.True((bool)spare.GetValue(i)!.GetType().GetProperty("IsUnset")!.GetValue(spare.GetValue(i))!);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void FrozenChecksIncludeNoArgumentsAndPreserveStorage(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source,useJson:json);code.Execute(); }
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("$a=[1,nil,false,'x'];$empty=[];$cycle=[];$cycle << $cycle");
        foreach(var name in new[]{"$a","$empty","$cycle"})
        {
            var array=Reference(globals[name]!);array.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(array,true);
            var buffer=array.GetType().GetField("buffer",BindingFlags.Instance|BindingFlags.NonPublic)!;
            var before=(Array)buffer.GetValue(array)!;var slots=before.Cast<object>().ToArray();
            Run($"$target={name};begin;$target.push;rescue FrozenError=>e;puts e.message;end;begin;$target.unshift;rescue FrozenError=>e;puts e.message;end;begin;$target.push(9);rescue FrozenError=>e;puts e.message;end;begin;$target.unshift(9);rescue FrozenError=>e;puts e.message;end;begin;$target << 9;rescue FrozenError=>e;puts e.message;end");
            var expected=name=="$a"?"[1, nil, false, \"x\"]":name=="$empty"?"[]":"[[...]]";
            Assert.Equal(string.Concat(Enumerable.Repeat($"can't modify frozen Array: {expected}\n",5)),output.ToString());output.GetStringBuilder().Clear();
            Assert.Same(before,buffer.GetValue(array));Assert.Equal(slots,before.Cast<object>().ToArray());
        }
        Run("begin;$a.<<();rescue ArgumentError=>e;puts e.message;end;puts $a.delete(77)==nil;begin;$a.delete(1);rescue FrozenError=>e;puts e.class;end");
        Assert.Equal("wrong number of arguments (given 0, expected 1)\ntrue\nFrozenError\n",output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FrozenDiagnosticsHonorInspectExceptionsAndLiveNestedArrayMutation(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var code=runtime.PrepareBytecode(source,useJson:json);code.Execute(); }
        var globals=(IDictionary)typeof(RubyInterpreter).GetField("globals",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(runtime)!;
        void Freeze() { var a=Reference(globals["$a"]!);a.GetType().GetProperty("IsFrozen",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(a,true); }
        Run("class GrowingInspect;def inspect;$inner.push(9);'grow';end;end;$inner=[GrowingInspect.new];$a=[$inner]");Freeze();
        Run("begin;$a.push;rescue FrozenError=>e;puts e.message;end");
        Run("class ShrinkingInspect;def inspect;$inner.delete(9);'shrink';end;end;$inner=[ShrinkingInspect.new,9];$a=[$inner]");Freeze();
        Run("begin;$a.unshift;rescue FrozenError=>e;puts e.message;end");
        Run("class InspectSub < Array;def inspect;7;end;end;$sub=InspectSub");
        var seed=Reference(globals["$a"]!);var a=(RubyObject)seed.GetType().GetConstructors(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic).Single().Invoke([Reference(globals["$sub"]!),Array.CreateInstance(globals["$a"]!.GetType(),0)]);
        globals["$a"]=globals["$a"]!.GetType().GetMethod("op_Implicit",BindingFlags.Static|BindingFlags.Public)!.Invoke(null,[a]);Freeze();
        Run("begin;$a.push;rescue FrozenError=>e;puts e.message;end");
        Run("class InspectSub;def inspect;raise 'inspect exploded';end;end;begin;$a.unshift;rescue RuntimeError=>e;puts e.message;end");
        Run("class NoInspect;def to_s;raise 'to_s called';end;end;$a=[NoInspect.new]");Freeze();
        Run("begin;$a.push;rescue FrozenError=>e;puts e.class;end");
        Assert.Equal("can't modify frozen Array: [[grow, 9]]\ncan't modify frozen Array: [[shrink]]\ncan't modify frozen InspectSub: 7\ninspect exploded\nFrozenError\n",output.ToString());
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
