using System.Collections;
using System.Reflection;
using DotRuby.Interpreter;
using Xunit;

namespace DotRuby.Interpreter.Tests;

public sealed class ArraySizeQueryTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ReadsLogicalCountWithoutVisitingElements(bool json, bool optimize)
    {
        Check(Matrix, ExpectedMatrix, json, optimize, repeat: 2);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void ChecksArityAndKeepsNativeBodiesIndependent(bool json, bool optimize)
    {
        Check(Dispatch, ExpectedDispatch, json, optimize);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void PreparedCallsObserveLateOverridesAndVisibility(bool json, bool optimize)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        Run("$a=[nil,false];$b=[]");
        using var query = runtime.PrepareBytecode("puts $a.length,$a.size,$a.empty?,$b.length,$b.size,$b.empty?", useJson: json);
        using var privateQuery = runtime.PrepareBytecode("""
            begin;puts $b.length;rescue NoMethodError;puts 'private length';end
            begin;puts $b.size;rescue NoMethodError;puts 'private size';end
            begin;puts $b.empty?;rescue NoMethodError;puts 'private empty?';end
            """, useJson: json);
        query.Execute();
        Assert.Equal("2\n2\nfalse\n0\n0\ntrue\n", output.ToString());
        output.GetStringBuilder().Clear();
        privateQuery.Execute();
        Assert.Equal("0\n0\ntrue\n", output.ToString());
        output.GetStringBuilder().Clear();
        Run("class Array;def length;11;end;def size;12;end;def empty?;13;end;end");
        query.Execute();
        Assert.Equal("11\n12\n13\n11\n12\n13\n", output.ToString());
        Run("class << $a;def length;21;end;def size;22;end;def empty?;23;end;end;class Array;private :length;private :size;private :empty?;end");
        output.GetStringBuilder().Clear();
        privateQuery.Execute();
        Run("puts $a.length,$a.size,$a.empty?");
        Assert.Equal("private length\nprivate size\nprivate empty?\n21\n22\n23\n", output.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PreservesBorrowedBufferCyclesSubclassAndMetadata(bool json)
    {
        using var output = new StringWriter { NewLine = "\n" };
        var runtime = new RubyInterpreter(output);
        void Run(string source) { using var code = runtime.PrepareBytecode(source, useJson: json); code.Execute(); }
        var globals = (IDictionary)typeof(RubyInterpreter).GetField("globals", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(runtime)!;
        Run("class QueryArray < Array;end;$subclass=QueryArray;$seed=[nil,false,'element'];$element='element'");
        var seed = Reference(globals["$seed"]!);
        var arrayType = seed.GetType();
        var bufferField = arrayType.GetField("buffer", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var borrowed = (Array)bufferField.GetValue(seed)!;
        var constructor = arrayType.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).Single();
        var array = (RubyObject)constructor.Invoke([Reference(globals["$subclass"]!), borrowed]);
        globals["$a"] = globals["$seed"]!.GetType().GetMethod("op_Implicit", BindingFlags.Static | BindingFlags.Public)!.Invoke(null, [array]);
        Run("class << $a;def marker;@marker;end;def seed;@marker='metadata';end;end;$a.seed");
        var singleton = typeof(RubyObject).GetField("singletonClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(array);
        var metadata = typeof(RubyObject).GetField("instanceVariables", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(array);
        var initial = borrowed.Cast<object>().ToArray();
        Run("puts $a.length,$a.size,$a.empty?,$a.class,$a.marker");
        Assert.Equal("3\n3\nfalse\nQueryArray\nmetadata\n", output.ToString());
        Assert.Same(borrowed, bufferField.GetValue(array));
        Assert.Equal(initial, borrowed.Cast<object>().ToArray());
        Assert.Same(singleton, typeof(RubyObject).GetField("singletonClass", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(array));
        Assert.Same(metadata, typeof(RubyObject).GetField("instanceVariables", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(array));
        // Logical count can be smaller than capacity, including zero. The
        // readers must not walk stale slots or invoke element Ruby methods.
        Run("$a=[];$a << $a;$a << $element;$a << nil;$a.delete(nil)");
        array = (RubyObject)Reference(globals["$a"]!);
        var spare = (Array)bufferField.GetValue(array)!;
        Assert.True(spare.Length > (int)arrayType.GetProperty("Count")!.GetValue(array)!);
        output.GetStringBuilder().Clear();
        Run("puts $a.length,$a.size,$a.empty?;$a.delete($a);$a.delete($element);puts $a.length,$a.size,$a.empty?");
        Assert.Equal("2\n2\nfalse\n0\n0\ntrue\n", output.ToString());
        Assert.Same(spare, bufferField.GetValue(array));
        // Also preserve the exact self/element references across pure reads.
        Run("$a << $a;$a << $element");
        var elements = spare.Cast<object>().ToArray();
        Run("$a.length;$a.size;$a.empty?");
        Assert.Equal(elements, spare.Cast<object>().ToArray());
        Assert.Same(array, Reference(spare.GetValue(0)!));
        Assert.Same(Reference(globals["$element"]!), Reference(spare.GetValue(1)!));
    }

    private const string Matrix = """
        [[],[nil],[false],[""],[1,2,3],[[1,2],[]]].each do |a|
          puts a.length,a.size,a.empty?,a.length.class,a.size.class,a.empty?.class
          puts a.length { raise 'block called' },a.size { raise 'block called' },a.empty? { raise 'block called' }
        end
        a=[];a << a;puts a.length,a.size,a.empty?
        a << nil;a << false;puts a.length,a.size,a.empty?
        a.delete(nil);a.delete(false);puts a.length,a.size,a.empty?
        class QueryElement
          def ==(other);raise 'element equality';end
          def to_ary;raise 'element conversion';end
          def to_s;raise 'element string';end
          def length;raise 'element length';end
        end
        a=[QueryElement.new];puts a.length,a.size,a.empty?
        """;

    private const string Dispatch = """
        def argument(a)
          puts 'argument evaluated';a << nil;1
        end
        a=[]
        begin;a.length(argument(a));rescue ArgumentError=>e;puts e.message;end
        begin;a.size(argument(a));rescue ArgumentError=>e;puts e.message;end
        begin;a.empty?(argument(a));rescue ArgumentError=>e;puts e.message;end
        begin;a.length(1,2);rescue ArgumentError=>e;puts e.message;end
        begin;a.size(value: 1);rescue ArgumentError=>e;puts e.message;end
        begin;a.empty?(nil);rescue ArgumentError=>e;puts e.message;end
        puts a.length,a.size,a.empty?
        class << a
          def each;raise 'each called';end
          def deconstruct;raise 'deconstruct called';end
          def last;raise 'last called';end
          def count;raise 'count called';end
          def to_ary;raise 'to_ary called';end
          def to_s;raise 'to_s called';end
          def ==(other);raise 'equality called';end
          def length;99;end
        end
        puts a.size,a.empty?,a.length
        class Array;def length;88;end;end
        puts [].size,[nil].size,[].empty?,[nil].empty?
        class << a;def size;77;end;end
        puts a.length,a.size,a.empty?
        class Array;private :size;end
        begin;[].size;rescue NoMethodError;puts 'private size';end
        puts a.size
        class Array;def size;66;end;end
        puts [].length,[].size
        """;

    private const string ExpectedMatrix = "0\n0\ntrue\nInteger\nInteger\nTrueClass\n0\n0\ntrue\n1\n1\nfalse\nInteger\nInteger\nFalseClass\n1\n1\nfalse\n1\n1\nfalse\nInteger\nInteger\nFalseClass\n1\n1\nfalse\n1\n1\nfalse\nInteger\nInteger\nFalseClass\n1\n1\nfalse\n3\n3\nfalse\nInteger\nInteger\nFalseClass\n3\n3\nfalse\n2\n2\nfalse\nInteger\nInteger\nFalseClass\n2\n2\nfalse\n1\n1\nfalse\n3\n3\nfalse\n1\n1\nfalse\n1\n1\nfalse\n";
    private const string ExpectedDispatch = "argument evaluated\nwrong number of arguments (given 1, expected 0)\nargument evaluated\nwrong number of arguments (given 1, expected 0)\nargument evaluated\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 2, expected 0)\nwrong number of arguments (given 1, expected 0)\nwrong number of arguments (given 1, expected 0)\n3\n3\nfalse\n3\nfalse\n99\n0\n1\ntrue\nfalse\n99\n77\nfalse\nprivate size\n77\n88\n66\n";

    private static void Check(string source, string expected, bool json, bool optimize, int repeat = 1)
    {
        using var output = new StringWriter { NewLine = "\n" };
        using var script = new RubyInterpreter(output, optimize ? new IdentityOptimizer() : null).PrepareBytecode(source, useJson: json);
        for (var i = 0; i < repeat; i++)
        {
            output.GetStringBuilder().Clear();
            script.Execute();
            Assert.Equal(expected, output.ToString());
        }
    }

    private static object Reference(object value) => value.GetType().GetProperty("Reference")!.GetValue(value)!;
    private sealed class IdentityOptimizer : IPlanOptimizer
    {
        public int ContractVersion => IPlanOptimizer.CurrentContractVersion;
        public ExecutionPlan Optimize(ExecutionPlan plan) => plan;
    }
}
